using System.Globalization;
using System.Text.RegularExpressions;
using LifeHub.DataAccessLayer;
using LifeHub.Models.KnowledgeManagement;
using LifeHub.Models.TaskManagement;
using LifeHub.Models.ViewModels.KnowledgeManagement;
using Ganss.Xss;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace LifeHub.BusinessLogicLayer.KnowledgeManagement;

public sealed class KnowledgeService
{
    private readonly ApplicationDbContext _context;
    private readonly GoogleDriveService _drive;
    private readonly FileExtensionContentTypeProvider _contentTypes = new();
    private readonly HtmlSanitizer _htmlSanitizer = new();
    private static readonly CultureInfo Vi = new("vi-VN");

    public KnowledgeService(ApplicationDbContext context, GoogleDriveService drive)
    {
        _context = context;
        _drive = drive;
    }

    // =====================================================================
    // TIỆN ÍCH NỘI BỘ (Làm sạch HTML, dựng cây danh mục, gắn thẻ Tag)
    // =====================================================================
    private string SanitizeHtml(string? html)
        => string.IsNullOrWhiteSpace(html) ? string.Empty : _htmlSanitizer.Sanitize(html).Trim();

    private static (List<KnowledgeCategoryNode> Tree, List<KnowledgeOption> Options) BuildCategoryTree(
        List<NoteCategory> rows,
        Dictionary<int, int> ownCounts)
    {
        var map = rows.ToDictionary(
            r => r.Id,
            r => new KnowledgeCategoryNode
            {
                Id = r.Id,
                ParentId = r.ParentId,
                Name = r.Name,
                OwnCount = ownCounts.TryGetValue(r.Id, out var c) ? c : 0
            });

        var roots = new List<KnowledgeCategoryNode>();
        foreach (var node in map.Values)
        {
            if (node.ParentId.HasValue && node.ParentId.Value != node.Id && map.TryGetValue(node.ParentId.Value, out var parent))
                parent.Children.Add(node);
            else
                roots.Add(node);
        }

        int CalcTotal(KnowledgeCategoryNode n, HashSet<int> visited)
        {
            if (!visited.Add(n.Id)) return 0;
            n.TotalCount = n.OwnCount + n.Children.Sum(child => CalcTotal(child, visited));
            return n.TotalCount;
        }
        foreach (var root in roots) CalcTotal(root, new HashSet<int>());

        var options = new List<KnowledgeOption>();
        void Walk(KnowledgeCategoryNode n, string prefix, HashSet<int> visited)
        {
            if (!visited.Add(n.Id)) return;
            var label = prefix + n.Name;
            options.Add(new KnowledgeOption { Id = n.Id, Label = label });
            foreach (var child in n.Children) Walk(child, label + " / ", visited);
        }
        var optVisited = new HashSet<int>();
        foreach (var root in roots) Walk(root, string.Empty, optVisited);

        return (roots, options);
    }

    private async Task<List<KnowledgeNoteCard>> MapNoteCardsAsync(int userId)
    {
        var categories = await _context.NoteCategories.AsNoTracking()
            .Where(c => c.UserId == userId)
            .OrderBy(c => c.Name)
            .ToDictionaryAsync(c => c.Id, c => c.Name);

        var notes = await _context.Notes.AsNoTracking()
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.IsPinned)
            .ThenByDescending(n => n.UpdatedAt ?? n.CreatedAt)
            .ToListAsync();

        var noteIds = notes.Select(n => n.Id).ToList();
        var tagLookup = noteIds.Count == 0
            ? new Dictionary<int, List<string>>()
            : (await (from nt in _context.NoteTags.AsNoTracking()
                      join t in _context.Tags.AsNoTracking() on nt.TagId equals t.Id
                      where noteIds.Contains(nt.NoteId) && t.UserId == userId
                      select new { nt.NoteId, t.Name }).ToListAsync())
                .GroupBy(x => x.NoteId)
                .ToDictionary(g => g.Key, g => g.Select(x => x.Name).Distinct(StringComparer.OrdinalIgnoreCase).ToList());

        var noteCards = notes.Select(n =>
        {
            var html = SanitizeHtml(n.Content);
            var text = KnowledgeFormat.HtmlToText(html);
            return new KnowledgeNoteCard
            {
                Id = n.Id,
                Title = n.Title,
                ContentHtml = html,
                Excerpt = text.Length > 160 ? text[..160].TrimEnd() + "…" : text,
                CategoryId = n.CategoryId,
                CategoryName = n.CategoryId.HasValue && categories.TryGetValue(n.CategoryId.Value, out var catName)
                    ? catName : "Chưa phân loại",
                Tags = tagLookup.TryGetValue(n.Id, out var tags) ? tags : new List<string>(),
                IsPinned = n.IsPinned,
                UpdatedAt = n.UpdatedAt ?? n.CreatedAt
            };
        }).ToList();
        return noteCards;
    }

    private static KnowledgeDocCard MapDocCard(
        Document d,
        IReadOnlyDictionary<int, string> courseNames,
        IReadOnlyDictionary<int, string> projectNames,
        IReadOnlyDictionary<int, string>? taskNames = null,
        bool isShared = false,
        string? sharedByName = null)
    {
        var ext = (d.FileType ?? Path.GetExtension(d.FileName).TrimStart('.')).Trim().ToUpperInvariant();
        var (kind, kindLabel, badge) = ext switch
        {
            "PDF" => ("pdf", "PDF", "PDF"),
            "DOC" or "DOCX" => ("word", "Word", ext),
            "XLS" or "XLSX" => ("excel", "Excel", ext),
            "PPT" or "PPTX" => ("ppt", "PowerPoint", ext),
            "PNG" or "JPG" or "JPEG" or "GIF" or "WEBP" => ("image", "Hình ảnh", "IMG"),
            _ => ("other", "Khác", string.IsNullOrEmpty(ext) ? "FILE" : ext)
        };

        string sizeLabel = "—";
        if (d.FileSizeKb.HasValue)
        {
            sizeLabel = d.FileSizeKb.Value >= 1024
                ? (d.FileSizeKb.Value / 1024m).ToString("0.0", Vi) + " MB"
                : d.FileSizeKb.Value + " KB";
        }

        string moduleKey = "general";
        string? linkedTo = null;
        if (d.CourseId.HasValue)
        {
            moduleKey = "study";
            linkedTo = courseNames.TryGetValue(d.CourseId.Value, out var cn) ? "Học tập: " + cn : "Học tập";
        }
        else if (d.ProjectId.HasValue)
        {
            moduleKey = "project";
            linkedTo = projectNames.TryGetValue(d.ProjectId.Value, out var pn) ? "Dự án: " + pn : "Dự án";
        }
        else if (d.TaskId.HasValue)
        {
            moduleKey = "task";
            linkedTo = taskNames != null && taskNames.TryGetValue(d.TaskId.Value, out var tn) ? "Công việc: " + tn : "Công việc";
        }

        return new KnowledgeDocCard
        {
            Id = d.Id,
            FileName = d.FileName,
            Kind = kind,
            KindLabel = kindLabel,
            Badge = badge,
            SizeLabel = sizeLabel,
            UploadedAt = d.UploadedAt,
            LinkedTo = linkedTo,
            ModuleKey = moduleKey,
            DriveUrl = d.FilePath.StartsWith("drive:", StringComparison.Ordinal)
                ? GoogleDriveService.BuildDriveViewUrl(d.FilePath[6..])
                : null,
            IsShared = isShared,
            CanDelete = !isShared,
            SharedByName = sharedByName
        };
    }

    private async Task<List<KnowledgeNoteCard>> MapSharedNoteCardsAsync(int userId)
    {
        var shares = await _context.SharedItems.AsNoTracking()
            .Where(s => s.SharedWithUserId == userId && s.ItemType == "note")
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync();
        if (shares.Count == 0) return new List<KnowledgeNoteCard>();

        var noteIds = shares.Select(s => s.ItemId).Distinct().ToArray();
        var notes = await _context.Notes.AsNoTracking()
            .Where(n => noteIds.Contains(n.Id))
            .ToDictionaryAsync(n => n.Id);
        var ownerIds = shares.Select(s => s.OwnerId).Distinct().ToArray();
        var owners = await _context.Users.AsNoTracking()
            .Where(u => ownerIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName);

        var result = new List<KnowledgeNoteCard>();
        foreach (var s in shares)
        {
            if (!notes.TryGetValue(s.ItemId, out var n)) continue;
            var html = SanitizeHtml(n.Content);
            var text = KnowledgeFormat.HtmlToText(html);
            var ownerName = owners.GetValueOrDefault(s.OwnerId, "Người dùng");
            result.Add(new KnowledgeNoteCard
            {
                Id = n.Id,
                Title = n.Title,
                ContentHtml = html,
                Excerpt = text.Length > 160 ? text[..160].TrimEnd() + "…" : text,
                CategoryId = n.CategoryId,
                CategoryName = $"Chia sẻ từ {ownerName}",
                Tags = new List<string>(),
                IsPinned = false,
                UpdatedAt = n.UpdatedAt ?? n.CreatedAt,
                IsShared = true,
                CanEdit = s.Permission == "edit",
                CanDelete = false,
                SharedByName = ownerName
            });
        }
        return result;
    }

    private async Task<List<KnowledgeDocCard>> MapSharedDocCardsAsync(int userId)
    {
        var shares = await _context.SharedItems.AsNoTracking()
            .Where(s => s.SharedWithUserId == userId && s.ItemType == "document")
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync();
        if (shares.Count == 0) return new List<KnowledgeDocCard>();

        var docIds = shares.Select(s => s.ItemId).Distinct().ToArray();
        var docs = await _context.Documents.AsNoTracking()
            .Where(d => docIds.Contains(d.Id))
            .ToDictionaryAsync(d => d.Id);
        var ownerIds = shares.Select(s => s.OwnerId).Distinct().ToArray();
        var owners = await _context.Users.AsNoTracking()
            .Where(u => ownerIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName);

        var emptyNames = new Dictionary<int, string>();
        var result = new List<KnowledgeDocCard>();
        foreach (var s in shares)
        {
            if (!docs.TryGetValue(s.ItemId, out var d)) continue;
            var ownerName = owners.GetValueOrDefault(s.OwnerId, "Người dùng");
            result.Add(MapDocCard(d, emptyNames, emptyNames, isShared: true, sharedByName: ownerName));
        }
        return result;
    }

    private async Task<List<KnowledgeDocCard>> MapDocumentCardsAsync(int userId)
    {
        var docs = await _context.Documents.AsNoTracking()
            .Where(d => d.UserId == userId)
            .OrderByDescending(d => d.UploadedAt)
            .ToListAsync();

        var courseNames = await _context.Courses.AsNoTracking()
            .Where(c => c.UserId == userId)
            .ToDictionaryAsync(c => c.Id, c => c.CourseName);
        var projectNames = await _context.Projects.AsNoTracking()
            .Where(p => p.CreatedBy == userId)
            .ToDictionaryAsync(p => p.Id, p => p.Name);
        var taskNames = await _context.Tasks.AsNoTracking()
            .Where(t => t.UserId == userId)
            .ToDictionaryAsync(t => t.Id, t => t.Title);

        return docs.Select(d => MapDocCard(d, courseNames, projectNames, taskNames)).ToList();
    }

    private async System.Threading.Tasks.Task SyncNoteTagsAsync(int userId, int noteId, string? tagsRaw)
    {
        var existingLinks = await _context.NoteTags.Where(nt => nt.NoteId == noteId).ToListAsync();
        if (existingLinks.Count > 0)
            _context.NoteTags.RemoveRange(existingLinks);

        var tagNames = (tagsRaw ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(t => t.TrimStart('#').Trim())
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Select(t => t.Length > 50 ? t[..50] : t)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (tagNames.Count == 0)
        {
            await _context.SaveChangesAsync();
            return;
        }

        var userTags = await _context.Tags.Where(t => t.UserId == userId).ToListAsync();
        var addedTagIds = new HashSet<int>();

        foreach (var name in tagNames)
        {
            var tag = userTags.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));
            if (tag == null)
            {
                tag = new LifeHub.Models.TaskManagement.Tag { UserId = userId, Name = name };
                _context.Tags.Add(tag);
                await _context.SaveChangesAsync();
                userTags.Add(tag);
            }
            if (addedTagIds.Add(tag.Id))
            {
                _context.NoteTags.Add(new NoteTag { NoteId = noteId, TagId = tag.Id });
            }
        }

        await _context.SaveChangesAsync();
    }

    // =====================================================================
    // DỮ LIỆU CHO 5 MÀN HÌNH KIẾN THỨC (GET)
    // =====================================================================
    public async Task<KnowledgeOverviewPageViewModel> GetOverviewPageAsync(int userId)
    {
        var notes = await MapNoteCardsAsync(userId);
        var docs = await MapDocumentCardsAsync(userId);
        var catRows = await _context.NoteCategories.AsNoTracking().Where(c => c.UserId == userId).OrderBy(c => c.Name).ToListAsync();
        var ownCounts = notes.Where(n => n.CategoryId.HasValue).GroupBy(n => n.CategoryId!.Value).ToDictionary(g => g.Key, g => g.Count());
        var (tree, _) = BuildCategoryTree(catRows, ownCounts);

        var activities = notes.Take(3)
            .Select(n => new KnowledgeActivity { Icon = n.IsPinned ? "i-check" : "i-file", Text = $"Đã cập nhật ghi chú “{n.Title}”", When = n.UpdatedAt })
            .Concat(docs.Take(2).Select(d => new KnowledgeActivity { Icon = "i-folder", Text = $"Đã tải lên tài liệu “{d.FileName}”", When = d.UploadedAt }))
            .OrderByDescending(a => a.When)
            .Take(5)
            .ToList();

        return new KnowledgeOverviewPageViewModel
        {
            TotalNotes = notes.Count,
            PinnedCount = notes.Count(n => n.IsPinned),
            CategoryCount = catRows.Count,
            DocumentCount = docs.Count,
            PinnedNotes = notes.Where(n => n.IsPinned).Take(4).ToList(),
            RecentNotes = notes.OrderByDescending(n => n.UpdatedAt).Take(4).ToList(),
            TopCategories = tree,
            RecentDocuments = docs.Take(4).ToList(),
            Activities = activities,
            GoogleDriveConnected = await _drive.IsConnectedAsync(userId)
        };
    }

    public async Task<KnowledgeNotesPageViewModel> GetNotesPageAsync(int userId, string? q, int? categoryId, string? tag)
    {
        var all = await MapNoteCardsAsync(userId);
        var catRows = await _context.NoteCategories.AsNoTracking().Where(c => c.UserId == userId).OrderBy(c => c.Name).ToListAsync();
        var ownCounts = all.Where(n => n.CategoryId.HasValue).GroupBy(n => n.CategoryId!.Value).ToDictionary(g => g.Key, g => g.Count());
        var (_, options) = BuildCategoryTree(catRows, ownCounts);

        IEnumerable<KnowledgeNoteCard> filtered = all;
        if (categoryId.HasValue)
        {
            var ids = new HashSet<int> { categoryId.Value };
            bool added;
            do
            {
                added = false;
                foreach (var r in catRows)
                    if (r.ParentId.HasValue && ids.Contains(r.ParentId.Value) && ids.Add(r.Id)) added = true;
            } while (added);
            filtered = filtered.Where(n => n.CategoryId.HasValue && ids.Contains(n.CategoryId.Value));
        }

        if (!string.IsNullOrWhiteSpace(tag))
            filtered = filtered.Where(n => n.Tags.Any(t => t.Equals(tag.Trim(), StringComparison.OrdinalIgnoreCase)));

        if (!string.IsNullOrWhiteSpace(q))
        {
            var key = q.Trim();
            filtered = filtered.Where(n =>
                n.Title.Contains(key, StringComparison.OrdinalIgnoreCase) ||
                KnowledgeFormat.HtmlToText(n.ContentHtml).Contains(key, StringComparison.OrdinalIgnoreCase));
        }

        var sharedAll = await MapSharedNoteCardsAsync(userId);
        IEnumerable<KnowledgeNoteCard> sharedFiltered = sharedAll;
        if (!string.IsNullOrWhiteSpace(q))
        {
            var key = q.Trim();
            sharedFiltered = sharedFiltered.Where(n =>
                n.Title.Contains(key, StringComparison.OrdinalIgnoreCase) ||
                KnowledgeFormat.HtmlToText(n.ContentHtml).Contains(key, StringComparison.OrdinalIgnoreCase));
        }

        return new KnowledgeNotesPageViewModel
        {
            Q = q,
            CategoryId = categoryId,
            Tag = tag,
            TotalCount = all.Count,
            Notes = filtered.OrderByDescending(n => n.IsPinned).ThenByDescending(n => n.UpdatedAt).ToList(),
            SharedNotes = sharedFiltered.OrderByDescending(n => n.UpdatedAt).ToList(),
            CategoryOptions = options,
            Tags = all.SelectMany(n => n.Tags)
                .GroupBy(t => t, StringComparer.OrdinalIgnoreCase)
                .Select(g => new KnowledgeTagCount { Name = g.Key, Count = g.Count() })
                .OrderByDescending(t => t.Count).ThenBy(t => t.Name).ToList()
        };
    }

    public async Task<KnowledgeEditorPageViewModel?> GetEditorPageAsync(int userId, int? id)
    {
        var catRows = await _context.NoteCategories.AsNoTracking().Where(c => c.UserId == userId).OrderBy(c => c.Name).ToListAsync();
        var (_, options) = BuildCategoryTree(catRows, new Dictionary<int, int>());
        var model = new KnowledgeEditorPageViewModel { CategoryOptions = options };

        if (id.HasValue)
        {
            var note = await _context.Notes.AsNoTracking().FirstOrDefaultAsync(n => n.Id == id.Value);
            if (note == null) return null;

            bool isOwner = note.UserId == userId;
            if (!isOwner)
            {
                var share = await _context.SharedItems.AsNoTracking()
                    .FirstOrDefaultAsync(s => s.ItemType == "note" && s.ItemId == note.Id && s.SharedWithUserId == userId);
                if (share == null) return null;

                var ownerName = await _context.Users.AsNoTracking()
                    .Where(u => u.Id == share.OwnerId)
                    .Select(u => u.FullName)
                    .FirstOrDefaultAsync() ?? "Người dùng";

                model.IsShared = true;
                model.IsReadOnly = share.Permission != "edit";
                model.SharedByName = ownerName;
                model.CategoryOptions = new List<KnowledgeOption>();
            }

            var tags = isOwner
                ? await (from nt in _context.NoteTags.AsNoTracking()
                         join t in _context.Tags.AsNoTracking() on nt.TagId equals t.Id
                         where nt.NoteId == note.Id && t.UserId == userId
                         select t.Name).ToListAsync()
                : new List<string>();

            model.Id = note.Id;
            model.Title = note.Title;
            model.ContentHtml = SanitizeHtml(note.Content);
            model.CategoryId = isOwner ? note.CategoryId : null;
            model.Tags = tags;
            model.IsPinned = note.IsPinned;
            model.UpdatedAt = note.UpdatedAt ?? note.CreatedAt;
        }

        return model;
    }

    public async Task<KnowledgeCategoriesPageViewModel> GetCategoriesPageAsync(int userId)
    {
        var catRows = await _context.NoteCategories.AsNoTracking().Where(c => c.UserId == userId).OrderBy(c => c.Name).ToListAsync();
        var ownCounts = await _context.Notes.AsNoTracking()
            .Where(n => n.UserId == userId && n.CategoryId != null)
            .GroupBy(n => n.CategoryId!.Value)
            .Select(g => new { CategoryId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.CategoryId, x => x.Count);
        var (tree, options) = BuildCategoryTree(catRows, ownCounts);

        return new KnowledgeCategoriesPageViewModel
        {
            Tree = tree,
            Options = options,
            CategoryCount = catRows.Count,
            TotalNotes = tree.Sum(n => n.TotalCount)
        };
    }

    public async Task<KnowledgeDocumentsPageViewModel> GetDocumentsPageAsync(int userId, string? q, string? kind, string? module = null)
    {
        var all = await MapDocumentCardsAsync(userId);
        var key = string.IsNullOrWhiteSpace(kind) ? "all" : kind.Trim().ToLowerInvariant();
        if (key is not ("all" or "pdf" or "word" or "excel" or "ppt" or "image" or "other")) key = "all";

        var mod = string.IsNullOrWhiteSpace(module) ? "all" : module.Trim().ToLowerInvariant();
        if (mod is not ("all" or "general" or "study" or "project" or "task")) mod = "all";

        IEnumerable<KnowledgeDocCard> filtered = all;
        if (key != "all") filtered = filtered.Where(d => d.Kind == key);
        if (mod != "all") filtered = filtered.Where(d => d.ModuleKey == mod);
        if (!string.IsNullOrWhiteSpace(q))
            filtered = filtered.Where(d => d.FileName.Contains(q.Trim(), StringComparison.OrdinalIgnoreCase));

        var totalKb = await _context.Documents.AsNoTracking()
            .Where(d => d.UserId == userId && d.FileSizeKb != null)
            .SumAsync(d => d.FileSizeKb ?? 0);

        var sharedAll = await MapSharedDocCardsAsync(userId);
        IEnumerable<KnowledgeDocCard> sharedFiltered = sharedAll;
        if (key != "all") sharedFiltered = sharedFiltered.Where(d => d.Kind == key);
        if (mod != "all") sharedFiltered = sharedFiltered.Where(d => d.ModuleKey == mod);
        if (!string.IsNullOrWhiteSpace(q))
            sharedFiltered = sharedFiltered.Where(d => d.FileName.Contains(q.Trim(), StringComparison.OrdinalIgnoreCase));

        return new KnowledgeDocumentsPageViewModel
        {
            Q = q,
            Kind = key,
            Module = mod,
            TotalCount = all.Count,
            Items = filtered.OrderByDescending(d => d.UploadedAt).ToList(),
            SharedItems = sharedFiltered.OrderByDescending(d => d.UploadedAt).ToList(),
            KindCounts = all.GroupBy(d => d.Kind).ToDictionary(g => g.Key, g => g.Count()),
            ModuleCounts = all.GroupBy(d => d.ModuleKey).ToDictionary(g => g.Key, g => g.Count()),
            StorageUsedText = (totalKb / 1024m).ToString("0.0", Vi) + " MB",
            GoogleDriveConnected = await _drive.IsConnectedAsync(userId)
        };
    }

    public async Task<KnowledgeViewModel> GetOverviewAsync(int userId, SaveKnowledgeNoteInput? noteInput = null)
    {
        var folders = await _context.NoteCategories.AsNoTracking().Where(c => c.UserId == userId)
            .Select(c => new KnowledgeCategoryItem
            {
                Id = c.Id,
                Name = c.Name,
                NoteCount = _context.Notes.Count(n => n.UserId == userId && n.CategoryId == c.Id)
            }).ToListAsync();

        var notes = await _context.Notes.AsNoTracking().Where(n => n.UserId == userId)
            .OrderByDescending(n => n.UpdatedAt ?? n.CreatedAt)
            .Select(n => new KnowledgeNoteItem
            {
                Id = n.Id,
                Title = n.Title,
                Summary = n.Content ?? "",
                IsPinned = n.IsPinned,
                UpdatedAt = n.UpdatedAt ?? n.CreatedAt,
                CategoryName = _context.NoteCategories
                    .Where(c => c.Id == n.CategoryId && c.UserId == userId)
                    .Select(c => c.Name).FirstOrDefault() ?? "Chưa phân loại"
            }).ToListAsync();

        var documents = await _context.Documents.AsNoTracking().Where(d => d.UserId == userId)
            .OrderByDescending(d => d.UploadedAt)
            .Select(d => new KnowledgeDocumentItem
            {
                Id = d.Id,
                FileName = d.FileName,
                FileType = d.FileType ?? "",
                UploadedAt = d.UploadedAt,
                FileSize = d.FileSizeKb.HasValue
                    ? (d.FileSizeKb.Value / 1024m).ToString("0.0", CultureInfo.InvariantCulture) + " MB"
                    : "—",
                ContextName = d.CourseId.HasValue ? "Khóa học"
                    : d.ProjectId.HasValue ? "Dự án" : "Tài liệu cá nhân"
            }).ToListAsync();

        return new KnowledgeViewModel
        {
            Folders = folders,
            Notes = notes,
            Documents = documents,
            TotalNotesCount = notes.Count,
            PinnedNotesCount = notes.Count(n => n.IsPinned),
            TotalDocumentsCount = documents.Count,
            GoogleDriveConnected = await _drive.IsConnectedAsync(userId),
            NoteInput = noteInput ?? new SaveKnowledgeNoteInput(),
            StorageUsedText = documents.Sum(d =>
                d.FileSize == "—" ? 0m
                : decimal.TryParse(d.FileSize.Replace(" MB", ""), CultureInfo.InvariantCulture, out var size) ? size : 0m)
                .ToString("0.0", CultureInfo.InvariantCulture) + " MB"
        };
    }

    // =====================================================================
    // THAO TÁC GHI CHÚ (TẠO, CẬP NHẬT, XÓA)
    // =====================================================================
    public async Task<string?> CreateNoteAsync(int userId, SaveKnowledgeNoteInput input, string? tagsRaw = null)
    {
        var title = input.Title?.Trim();
        if (string.IsNullOrWhiteSpace(title))
            return "Vui lòng nhập tiêu đề ghi chú.";

        var effectiveTags = tagsRaw ?? input.Tags;
        if (input.CategoryId.HasValue && !await _context.NoteCategories.AnyAsync(c =>
                c.Id == input.CategoryId.Value && c.UserId == userId))
            return "Danh mục đã chọn không tồn tại hoặc không thuộc tài khoản của bạn.";

        var now = DateTime.UtcNow;
        var note = new Note
        {
            UserId = userId,
            CategoryId = input.CategoryId,
            Title = title,
            Content = SanitizeHtml(input.Content),
            IsPinned = input.IsPinned,
            CreatedAt = now,
            UpdatedAt = now
        };
        _context.Notes.Add(note);
        await _context.SaveChangesAsync();
        await SyncNoteTagsAsync(userId, note.Id, effectiveTags);
        return null;
    }

    public async Task<string?> SaveNoteAsync(int userId, SaveKnowledgeNoteInput input, string? tagsRaw = null)
    {
        var title = input.Title?.Trim();
        if (string.IsNullOrWhiteSpace(title))
            return "Vui lòng nhập tiêu đề ghi chú.";

        var note = await _context.Notes.FirstOrDefaultAsync(n => n.Id == input.Id);
        if (note == null) return "Không tìm thấy ghi chú cần cập nhật.";

        bool isOwner = note.UserId == userId;
        if (!isOwner)
        {
            var share = await _context.SharedItems.AsNoTracking()
                .FirstOrDefaultAsync(s => s.ItemType == "note" && s.ItemId == note.Id && s.SharedWithUserId == userId);
            if (share == null || share.Permission != "edit")
                return "Bạn chỉ có quyền xem ghi chú được chia sẻ này.";

            note.Title = title;
            note.Content = SanitizeHtml(input.Content);
            note.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            return null;
        }

        if (input.CategoryId.HasValue && !await _context.NoteCategories.AnyAsync(c =>
                c.Id == input.CategoryId.Value && c.UserId == userId))
            return "Danh mục đã chọn không tồn tại hoặc không thuộc tài khoản của bạn.";

        note.Title = title;
        note.Content = SanitizeHtml(input.Content);
        note.CategoryId = input.CategoryId;
        note.IsPinned = input.IsPinned;
        note.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();
        await SyncNoteTagsAsync(userId, note.Id, tagsRaw ?? input.Tags);
        return null;
    }

    public async Task<string?> DeleteNoteAsync(int userId, int noteId)
    {
        var note = await _context.Notes.FirstOrDefaultAsync(n => n.Id == noteId && n.UserId == userId);
        if (note == null) return "Không tìm thấy ghi chú cần xóa.";

        var tags = await _context.NoteTags.Where(nt => nt.NoteId == noteId).ToListAsync();
        if (tags.Count > 0) _context.NoteTags.RemoveRange(tags);

        var shares = await _context.SharedItems.Where(s => s.ItemType == "note" && s.ItemId == noteId).ToListAsync();
        if (shares.Count > 0) _context.SharedItems.RemoveRange(shares);

        _context.Notes.Remove(note);
        await _context.SaveChangesAsync();
        return null;
    }

    // =====================================================================
    // THAO TÁC DANH MỤC GHI CHÚ (TẠO, CẬP NHẬT, XÓA)
    // =====================================================================
    public async Task<string?> SaveCategoryAsync(int userId, int? id, string? name, int? parentId)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmed))
            return "Vui lòng nhập tên danh mục.";
        if (trimmed.Length > 100)
            return "Tên danh mục không được vượt quá 100 ký tự.";

        var categories = await _context.NoteCategories.Where(c => c.UserId == userId).ToListAsync();

        if (parentId.HasValue && !categories.Any(c => c.Id == parentId.Value))
            return "Danh mục cha không hợp lệ.";

        bool duplicate = categories.Any(c =>
            (!id.HasValue || c.Id != id.Value) &&
            c.ParentId == parentId &&
            string.Equals(c.Name, trimmed, StringComparison.OrdinalIgnoreCase));
        if (duplicate)
            return "Tên danh mục đã tồn tại trong cùng cấp.";

        if (!id.HasValue || id.Value <= 0)
        {
            _context.NoteCategories.Add(new NoteCategory
            {
                UserId = userId,
                Name = trimmed,
                ParentId = parentId
            });
            await _context.SaveChangesAsync();
            return null;
        }

        var target = categories.FirstOrDefault(c => c.Id == id.Value);
        if (target == null) return "Không tìm thấy danh mục cần sửa.";
        if (parentId == target.Id) return "Danh mục không thể là danh mục cha của chính nó.";

        // Kiểm tra vòng lặp danh mục cha-con
        int? cursor = parentId;
        var guard = new HashSet<int>();
        while (cursor.HasValue && guard.Add(cursor.Value))
        {
            if (cursor.Value == target.Id)
                return "Không thể chọn danh mục con làm danh mục cha (tạo vòng lặp).";
            cursor = categories.FirstOrDefault(c => c.Id == cursor.Value)?.ParentId;
        }

        target.Name = trimmed;
        target.ParentId = parentId;
        await _context.SaveChangesAsync();
        return null;
    }

    public async Task<string?> DeleteCategoryAsync(int userId, int categoryId)
    {
        var category = await _context.NoteCategories.FirstOrDefaultAsync(c => c.Id == categoryId && c.UserId == userId);
        if (category == null) return "Không tìm thấy danh mục cần xóa.";

        // Đẩy các danh mục con lên cấp cha của danh mục bị xóa để tránh vướng khóa ngoại
        var children = await _context.NoteCategories.Where(c => c.UserId == userId && c.ParentId == categoryId).ToListAsync();
        foreach (var child in children)
            child.ParentId = category.ParentId;

        var notes = await _context.Notes.Where(n => n.UserId == userId && n.CategoryId == categoryId).ToListAsync();
        foreach (var note in notes)
            note.CategoryId = null;

        _context.NoteCategories.Remove(category);
        await _context.SaveChangesAsync();
        return null;
    }

    // =====================================================================
    // THAO TÁC TÀI LIỆU (TẢI LÊN, TẢI XUỐNG, XÓA)
    // =====================================================================
    public async Task<string?> UploadDocumentAsync(int userId, IFormFile? file, string? description, int? courseId = null, int? projectId = null)
    {
        if (!await _drive.IsConnectedAsync(userId)) return "Hãy kết nối Google Drive trước khi tải tệp lên.";
        if (file == null || file.Length == 0) return "Vui lòng chọn tệp có nội dung.";
        if (file.Length > 100L * 1024 * 1024) return "Mỗi lần tải lên tối đa 100 MB (lưu trữ trực tiếp trên Google Drive của bạn).";

        if (courseId.HasValue && !await _context.Courses.AsNoTracking().AnyAsync(c => c.Id == courseId.Value && c.UserId == userId))
            return "Môn học được chọn không tồn tại hoặc không thuộc tài khoản của bạn.";

        if (projectId.HasValue && !await _context.Projects.AsNoTracking().AnyAsync(p =>
                p.Id == projectId.Value && (p.CreatedBy == userId || _context.ProjectMembers.Any(m => m.ProjectId == p.Id && m.UserId == userId))))
            return "Dự án được chọn không hợp lệ.";

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        var allowedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { ".pdf", ".doc", ".docx", ".ppt", ".pptx", ".xls", ".xlsx", ".txt", ".md", ".png", ".jpg", ".jpeg", ".gif", ".webp", ".mp4", ".zip" };
        if (!allowedExtensions.Contains(extension)) return "Định dạng tệp này chưa được hỗ trợ.";

        var safeName = Path.GetFileName(file.FileName.Replace('\\', '/'));
        if (safeName.Length > 255) safeName = safeName[^255..];
        var mimeType = _contentTypes.TryGetContentType(safeName, out var detectedType)
            ? detectedType : "application/octet-stream";
        var folderName = courseId.HasValue ? "Học tập" : "Kiến thức & Tài liệu";
        string? driveFileId;
        await using (var stream = file.OpenReadStream())
            driveFileId = await _drive.UploadAsync(userId, safeName, mimeType, stream, folderName);
        if (string.IsNullOrWhiteSpace(driveFileId))
            return "Không thể tải tệp lên Google Drive. Kiểm tra kết nối Drive rồi thử lại.";

        _context.Documents.Add(new Document
        {
            UserId = userId,
            CourseId = courseId,
            ProjectId = projectId,
            FileName = safeName,
            FilePath = "drive:" + driveFileId,
            FileType = extension.TrimStart('.').ToUpperInvariant(),
            FileSizeKb = (int)Math.Ceiling(file.Length / 1024d),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            UploadedAt = DateTime.UtcNow
        });
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            try { await _drive.DeleteFileAsync(userId, driveFileId); }
            catch (HttpRequestException) { }
            return "Tệp đã lên Drive nhưng chưa lưu được vào thư viện SQL. Vui lòng thử lại.";
        }
        return null;
    }

    public async Task<(byte[]? Content, string? FileName, string? FileType)> DownloadDocumentAsync(int userId, int documentId)
    {
        var document = await _context.Documents.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == documentId);
        if (document == null || !document.FilePath.StartsWith("drive:", StringComparison.Ordinal))
            return (null, null, null);

        if (document.UserId != userId)
        {
            var hasShare = await _context.SharedItems.AsNoTracking()
                .AnyAsync(s => s.ItemType == "document" && s.ItemId == documentId && s.SharedWithUserId == userId);
            if (!hasShare)
                return (null, null, null);
        }

        var downloaded = await _drive.DownloadWithMetadataAsync(document.UserId, document.FilePath[6..]);
        if (downloaded == null) return (null, null, null);
        var downloadName = document.FileName;
        if (string.IsNullOrEmpty(Path.GetExtension(downloadName)) && !string.IsNullOrEmpty(downloaded.Value.Name))
        {
            var metaExt = Path.GetExtension(downloaded.Value.Name);
            if (!string.IsNullOrEmpty(metaExt)) downloadName += metaExt;
        }
        return (downloaded.Value.Content, downloadName, document.FileType);
    }

    public async Task<string?> DeleteDocumentAsync(int userId, int documentId)
    {
        var document = await _context.Documents.FirstOrDefaultAsync(d => d.Id == documentId && d.UserId == userId);
        if (document == null) return "Không tìm thấy tài liệu cần xóa.";

        if (document.FilePath.StartsWith("drive:", StringComparison.Ordinal))
        {
            try { await _drive.DeleteFileAsync(userId, document.FilePath[6..]); }
            catch (HttpRequestException) { /* Vẫn cho xóa bản ghi thư viện nếu Drive tạm thời không phản hồi */ }
            catch (InvalidOperationException) { }
        }

        var shares = await _context.SharedItems.Where(s => s.ItemType == "document" && s.ItemId == documentId).ToListAsync();
        if (shares.Count > 0) _context.SharedItems.RemoveRange(shares);

        _context.Documents.Remove(document);
        await _context.SaveChangesAsync();
        return null;
    }
}
