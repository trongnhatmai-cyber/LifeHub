using System.Globalization;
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

    public KnowledgeService(ApplicationDbContext context, GoogleDriveService drive)
    {
        _context = context;
        _drive = drive;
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

    public async Task<KnowledgeOverviewPageViewModel> GetOverviewPageAsync(int userId)
    {
        var notes = await _context.Notes.AsNoTracking().Where(n => n.UserId == userId)
            .OrderByDescending(n => n.UpdatedAt ?? n.CreatedAt).ToListAsync();
        var noteCards = await ToNoteCardsAsync(userId, notes);
        var categoryRows = await LoadCategoriesAsync(userId);
        var categories = await LoadCategoryTreeAsync(userId);
        var documents = await LoadDriveDocumentsAsync(userId);
        var docCards = await ToDocumentCardsAsync(userId, documents);
        var activities = notes.Select(n => new KnowledgeActivity
            {
                Icon = n.IsPinned ? "i-check" : "i-file",
                Text = n.UpdatedAt.HasValue && n.UpdatedAt.Value > n.CreatedAt
                    ? $"Đã chỉnh sửa ghi chú “{n.Title}”" : $"Đã tạo ghi chú “{n.Title}”",
                When = n.UpdatedAt ?? n.CreatedAt
            })
            .Concat(documents.Select(d => new KnowledgeActivity
            {
                Icon = "i-folder", Text = $"Đã tải lên tài liệu “{d.FileName}”", When = d.UploadedAt
            }))
            .OrderByDescending(a => a.When).Take(8).ToList();

        return new KnowledgeOverviewPageViewModel
        {
            TotalNotes = notes.Count,
            PinnedCount = notes.Count(n => n.IsPinned),
            CategoryCount = categoryRows.Count,
            DocumentCount = documents.Count,
            PinnedNotes = noteCards.Where(n => n.IsPinned).OrderByDescending(n => n.UpdatedAt).Take(4).ToList(),
            RecentNotes = noteCards.OrderByDescending(n => n.UpdatedAt).Take(5).ToList(),
            TopCategories = categories.Where(c => !c.ParentId.HasValue).Take(8).ToList(),
            RecentDocuments = docCards.OrderByDescending(d => d.UploadedAt).Take(4).ToList(),
            Activities = activities,
            GoogleDriveConnected = await _drive.IsConnectedAsync(userId)
        };
    }

    public async Task<KnowledgeNotesPageViewModel> GetNotesPageAsync(int userId, string? q, int? categoryId, string? tag)
    {
        var rows = await _context.Notes.AsNoTracking().Where(n => n.UserId == userId)
            .OrderByDescending(n => n.UpdatedAt ?? n.CreatedAt).ToListAsync();
        var cards = await ToNoteCardsAsync(userId, rows);
        var categories = await LoadCategoriesAsync(userId);
        var options = BuildCategoryOptions(categories);
        var tagCounts = cards.SelectMany(n => n.Tags).GroupBy(t => t, StringComparer.OrdinalIgnoreCase)
            .Select(g => new KnowledgeTagCount { Name = g.Key, Count = g.Count() })
            .OrderByDescending(t => t.Count).ThenBy(t => t.Name).ToList();

        IEnumerable<KnowledgeNoteCard> filtered = cards;
        if (categoryId.HasValue)
        {
            var descendantIds = CategoryDescendants(categories, categoryId.Value);
            filtered = filtered.Where(n => n.CategoryId.HasValue && descendantIds.Contains(n.CategoryId.Value));
        }
        if (!string.IsNullOrWhiteSpace(tag))
            filtered = filtered.Where(n => n.Tags.Contains(tag.Trim(), StringComparer.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(q))
        {
            var query = q.Trim();
            filtered = filtered.Where(n => n.Title.Contains(query, StringComparison.OrdinalIgnoreCase)
                || KnowledgeFormat.HtmlToText(n.ContentHtml).Contains(query, StringComparison.OrdinalIgnoreCase));
        }

        return new KnowledgeNotesPageViewModel
        {
            Q = q, CategoryId = categoryId, Tag = tag,
            TotalCount = cards.Count, Notes = filtered.OrderByDescending(n => n.IsPinned)
                .ThenByDescending(n => n.UpdatedAt).ToList(),
            CategoryOptions = options, Tags = tagCounts
        };
    }

    public async Task<KnowledgeEditorPageViewModel?> GetEditorPageAsync(int userId, int? noteId)
    {
        var model = new KnowledgeEditorPageViewModel
        {
            CategoryOptions = BuildCategoryOptions(await LoadCategoriesAsync(userId))
        };
        if (!noteId.HasValue) return model;

        var note = await _context.Notes.AsNoTracking()
            .FirstOrDefaultAsync(n => n.Id == noteId.Value && n.UserId == userId);
        if (note == null) return null;
        var tags = await (from link in _context.NoteTags.AsNoTracking()
                          join t in _context.Tags.AsNoTracking() on link.TagId equals t.Id
                          where link.NoteId == note.Id && t.UserId == userId
                          orderby t.Name
                          select t.Name).ToListAsync();
        model.Id = note.Id;
        model.Title = note.Title;
        model.ContentHtml = _htmlSanitizer.Sanitize(note.Content ?? string.Empty);
        model.CategoryId = note.CategoryId;
        model.Tags = tags;
        model.IsPinned = note.IsPinned;
        model.UpdatedAt = note.UpdatedAt ?? note.CreatedAt;
        return model;
    }

    public async Task<KnowledgeCategoriesPageViewModel> GetCategoriesPageAsync(int userId)
    {
        var rows = await LoadCategoriesAsync(userId);
        var counts = await _context.Notes.AsNoTracking().Where(n => n.UserId == userId && n.CategoryId.HasValue)
            .GroupBy(n => n.CategoryId!.Value).Select(g => new { Id = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Id, x => x.Count);
        var tree = BuildCategoryTree(rows, counts);
        return new KnowledgeCategoriesPageViewModel
        {
            Tree = tree,
            Options = BuildCategoryOptions(rows),
            CategoryCount = rows.Count,
            TotalNotes = await _context.Notes.CountAsync(n => n.UserId == userId)
        };
    }

    public async Task<KnowledgeDocumentsPageViewModel> GetDocumentsPageAsync(int userId, string? q, string? kind)
    {
        var key = (kind ?? "all").Trim().ToLowerInvariant();
        if (key is not ("all" or "pdf" or "word" or "excel" or "ppt" or "image" or "other")) key = "all";
        var documents = await LoadDriveDocumentsAsync(userId);
        var cards = await ToDocumentCardsAsync(userId, documents);
        var counts = cards.GroupBy(d => d.Kind).ToDictionary(g => g.Key, g => g.Count());
        foreach (var kindKey in new[] { "pdf", "word", "excel", "ppt", "image", "other" })
            counts.TryAdd(kindKey, 0);
        IEnumerable<KnowledgeDocCard> filtered = cards;
        if (key != "all") filtered = filtered.Where(d => d.Kind == key);
        if (!string.IsNullOrWhiteSpace(q))
            filtered = filtered.Where(d => d.FileName.Contains(q.Trim(), StringComparison.OrdinalIgnoreCase));
        var usedMb = documents.Sum(d => d.FileSizeKb ?? 0) / 1024m;
        return new KnowledgeDocumentsPageViewModel
        {
            Q = q, Kind = key, Items = filtered.OrderByDescending(d => d.UploadedAt).ToList(),
            TotalCount = cards.Count, KindCounts = counts,
            StorageUsedText = usedMb.ToString("0.0", CultureInfo.InvariantCulture) + " MB",
            GoogleDriveConnected = await _drive.IsConnectedAsync(userId)
        };
    }

    private async Task<List<NoteCategory>> LoadCategoriesAsync(int userId) => await _context.NoteCategories
        .AsNoTracking().Where(c => c.UserId == userId).OrderBy(c => c.Name).ToListAsync();

    private async Task<List<KnowledgeCategoryNode>> LoadCategoryTreeAsync(int userId)
    {
        var categories = await LoadCategoriesAsync(userId);
        var counts = await _context.Notes.AsNoTracking().Where(n => n.UserId == userId && n.CategoryId.HasValue)
            .GroupBy(n => n.CategoryId!.Value).Select(g => new { Id = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Id, x => x.Count);
        return BuildCategoryTree(categories, counts);
    }

    private static List<KnowledgeCategoryNode> BuildCategoryTree(List<NoteCategory> categories, Dictionary<int, int> counts)
    {
        var nodes = categories.ToDictionary(c => c.Id, c => new KnowledgeCategoryNode
        {
            Id = c.Id, ParentId = c.ParentId, Name = c.Name, OwnCount = counts.GetValueOrDefault(c.Id)
        });
        var roots = new List<KnowledgeCategoryNode>();
        foreach (var node in nodes.Values)
        {
            if (node.ParentId.HasValue && nodes.TryGetValue(node.ParentId.Value, out var parent)) parent.Children.Add(node);
            else roots.Add(node);
        }
        int Count(KnowledgeCategoryNode node)
        {
            node.Children = node.Children.OrderBy(c => c.Name).ToList();
            node.TotalCount = node.OwnCount + node.Children.Sum(Count);
            return node.TotalCount;
        }
        roots = roots.OrderBy(c => c.Name).ToList();
        foreach (var root in roots) Count(root);
        return roots;
    }

    private static List<KnowledgeOption> BuildCategoryOptions(List<NoteCategory> categories)
    {
        var children = categories.GroupBy(c => c.ParentId ?? 0).ToDictionary(g => g.Key, g => g.OrderBy(c => c.Name).ToList());
        var result = new List<KnowledgeOption>();
        var visited = new HashSet<int>();
        void Walk(int? parentId, string prefix)
        {
            if (!children.TryGetValue(parentId ?? 0, out var rows)) return;
            foreach (var row in rows)
            {
                if (!visited.Add(row.Id)) continue;
                var label = prefix + row.Name;
                result.Add(new KnowledgeOption { Id = row.Id, Label = label });
                Walk(row.Id, label + " / ");
            }
        }
        Walk(null, string.Empty);
        return result;
    }

    private static HashSet<int> CategoryDescendants(List<NoteCategory> categories, int id)
    {
        var result = new HashSet<int>();
        var pending = new Stack<int>();
        pending.Push(id);
        while (pending.Count > 0)
        {
            var current = pending.Pop();
            if (!result.Add(current)) continue;
            foreach (var child in categories.Where(c => c.ParentId == current)) pending.Push(child.Id);
        }
        return result;
    }

    private async Task<List<KnowledgeNoteCard>> ToNoteCardsAsync(int userId, List<Note> notes)
    {
        if (notes.Count == 0) return new List<KnowledgeNoteCard>();
        var ids = notes.Select(n => n.Id).ToArray();
        var categoryIds = notes.Where(n => n.CategoryId.HasValue).Select(n => n.CategoryId!.Value).Distinct().ToArray();
        var categoryNames = await _context.NoteCategories.AsNoTracking()
            .Where(c => c.UserId == userId && categoryIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Name);
        var tags = await (from link in _context.NoteTags.AsNoTracking()
                          join t in _context.Tags.AsNoTracking() on link.TagId equals t.Id
                          where ids.Contains(link.NoteId) && t.UserId == userId
                          select new { link.NoteId, t.Name }).ToListAsync();
        return notes.Select(n =>
        {
            var content = _htmlSanitizer.Sanitize(n.Content ?? string.Empty);
            var text = KnowledgeFormat.HtmlToText(content);
            return new KnowledgeNoteCard
            {
                Id = n.Id, Title = n.Title, ContentHtml = content,
                Excerpt = text.Length > 160 ? text[..160].TrimEnd() + "…" : text,
                CategoryId = n.CategoryId,
                CategoryName = n.CategoryId.HasValue && categoryNames.TryGetValue(n.CategoryId.Value, out var name) ? name : "Chưa phân loại",
                Tags = tags.Where(t => t.NoteId == n.Id).Select(t => t.Name).OrderBy(t => t).ToList(),
                IsPinned = n.IsPinned, UpdatedAt = n.UpdatedAt ?? n.CreatedAt
            };
        }).ToList();
    }

    private async Task<List<Document>> LoadDriveDocumentsAsync(int userId) => await _context.Documents.AsNoTracking()
        .Where(d => d.UserId == userId && d.FilePath.StartsWith("drive:"))
        .OrderByDescending(d => d.UploadedAt).ToListAsync();

    private async Task<List<KnowledgeDocCard>> ToDocumentCardsAsync(int userId, List<Document> documents)
    {
        if (documents.Count == 0) return new List<KnowledgeDocCard>();
        var courseIds = documents.Where(d => d.CourseId.HasValue).Select(d => d.CourseId!.Value).Distinct().ToArray();
        var projectIds = documents.Where(d => d.ProjectId.HasValue).Select(d => d.ProjectId!.Value).Distinct().ToArray();
        var taskIds = documents.Where(d => d.TaskId.HasValue).Select(d => d.TaskId!.Value).Distinct().ToArray();
        var courses = await _context.Courses.AsNoTracking().Where(c => c.UserId == userId && courseIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.CourseName);
        var projects = await _context.Projects.AsNoTracking().Where(p => p.CreatedBy == userId && projectIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p.Name);
        var tasks = await _context.Tasks.AsNoTracking().Where(t => t.UserId == userId && taskIds.Contains(t.Id))
            .ToDictionaryAsync(t => t.Id, t => t.Title);
        return documents.Select(d =>
        {
            var kind = DocumentKind(d.FileType, d.FileName);
            return new KnowledgeDocCard
            {
                Id = d.Id, FileName = d.FileName, Kind = kind.Key, KindLabel = kind.Label,
                Badge = kind.Badge,
                SizeLabel = d.FileSizeKb.HasValue ? d.FileSizeKb.Value >= 1024
                    ? (d.FileSizeKb.Value / 1024m).ToString("0.0", CultureInfo.InvariantCulture) + " MB"
                    : d.FileSizeKb.Value + " KB" : "—",
                UploadedAt = d.UploadedAt,
                LinkedTo = d.CourseId.HasValue && courses.TryGetValue(d.CourseId.Value, out var course) ? "Môn học: " + course
                    : d.ProjectId.HasValue && projects.TryGetValue(d.ProjectId.Value, out var project) ? "Dự án: " + project
                    : d.TaskId.HasValue && tasks.TryGetValue(d.TaskId.Value, out var task) ? "Công việc: " + task : null
            };
        }).ToList();
    }

    private static (string Key, string Label, string Badge) DocumentKind(string? rawType, string fileName)
    {
        var ext = (Path.GetExtension(fileName).TrimStart('.').Length > 0 ? Path.GetExtension(fileName).TrimStart('.') : rawType ?? "")
            .ToLowerInvariant();
        return ext switch
        {
            "pdf" => ("pdf", "PDF", "PDF"),
            "doc" or "docx" => ("word", "Word", "DOC"),
            "xls" or "xlsx" or "csv" => ("excel", "Excel", "XLS"),
            "ppt" or "pptx" => ("ppt", "PowerPoint", "PPT"),
            "png" or "jpg" or "jpeg" or "gif" or "webp" => ("image", "Hình ảnh", "IMG"),
            _ => ("other", "Khác", ext.Length is > 0 and <= 5 ? ext.ToUpperInvariant() : "FILE")
        };
    }

    public async Task<string?> CreateNoteAsync(int userId, SaveKnowledgeNoteInput input)
    {
        input.Id = 0;
        return await SaveNoteAsync(userId, input);
    }

    public async Task<string?> SaveNoteAsync(int userId, SaveKnowledgeNoteInput input)
    {
        var title = input.Title?.Trim();
        if (string.IsNullOrWhiteSpace(title)) return "Vui lòng nhập tiêu đề ghi chú.";
        var tagNames = (input.Tags ?? string.Empty).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (tagNames.Any(t => t.Length > 50)) return "Mỗi thẻ không được dài quá 50 ký tự.";
        if (tagNames.Distinct(StringComparer.OrdinalIgnoreCase).Count() > 10) return "Mỗi ghi chú chỉ được gắn tối đa 10 thẻ.";
        if (input.CategoryId.HasValue && !await _context.NoteCategories.AnyAsync(c =>
                c.Id == input.CategoryId.Value && c.UserId == userId))
            return "Danh mục đã chọn không tồn tại hoặc không thuộc tài khoản của bạn.";

        var note = input.Id > 0
            ? await _context.Notes.FirstOrDefaultAsync(n => n.Id == input.Id && n.UserId == userId)
            : null;
        if (input.Id > 0 && note == null) return "Không tìm thấy ghi chú hoặc bạn không có quyền chỉnh sửa ghi chú này.";

        var now = DateTime.UtcNow;
        note ??= new Note { UserId = userId, CreatedAt = now };
        note.Title = title;
        note.Content = _htmlSanitizer.Sanitize(input.Content ?? string.Empty);
        note.CategoryId = input.CategoryId;
        note.IsPinned = input.IsPinned;
        note.UpdatedAt = now;
        if (note.Id == 0) _context.Notes.Add(note);
        await _context.SaveChangesAsync();
        await SaveNoteTagsAsync(userId, note.Id, input.Tags);
        return null;
    }

    private async System.Threading.Tasks.Task SaveNoteTagsAsync(int userId, int noteId, string? rawTags)
    {
        var names = (rawTags ?? string.Empty).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var oldLinks = await _context.NoteTags.Where(x => x.NoteId == noteId).ToListAsync();
        _context.NoteTags.RemoveRange(oldLinks);
        await _context.SaveChangesAsync();

        foreach (var name in names)
        {
            var tag = await _context.Tags.FirstOrDefaultAsync(t => t.UserId == userId && t.Name.ToLower() == name.ToLower());
            if (tag == null)
            {
                tag = new Tag { UserId = userId, Name = name };
                _context.Tags.Add(tag);
                await _context.SaveChangesAsync();
            }
            _context.NoteTags.Add(new NoteTag { NoteId = noteId, TagId = tag.Id });
        }
        await _context.SaveChangesAsync();
    }

    public async Task<string?> DeleteNoteAsync(int userId, int noteId)
    {
        var note = await _context.Notes.FirstOrDefaultAsync(n => n.Id == noteId && n.UserId == userId);
        if (note == null) return "Không tìm thấy ghi chú hoặc ghi chú đã được xóa.";
        var links = await _context.NoteTags.Where(x => x.NoteId == noteId).ToListAsync();
        _context.NoteTags.RemoveRange(links);
        _context.Notes.Remove(note);
        await _context.SaveChangesAsync();
        return null;
    }

    public async Task<string?> SaveCategoryAsync(int userId, SaveKnowledgeCategoryInput input)
    {
        var name = input.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name)) return "Vui lòng nhập tên danh mục.";
        if (input.ParentId.HasValue && !await _context.NoteCategories.AnyAsync(c => c.Id == input.ParentId && c.UserId == userId))
            return "Danh mục cha không tồn tại hoặc không thuộc tài khoản của bạn.";
        var category = input.Id > 0
            ? await _context.NoteCategories.FirstOrDefaultAsync(c => c.Id == input.Id && c.UserId == userId)
            : null;
        if (input.Id > 0 && category == null) return "Không tìm thấy danh mục hoặc bạn không có quyền chỉnh sửa danh mục này.";
        if (category != null)
        {
            if (input.ParentId == category.Id) return "Danh mục không thể làm danh mục cha của chính nó.";
            var descendants = CategoryDescendants(await LoadCategoriesAsync(userId), category.Id);
            if (input.ParentId.HasValue && descendants.Contains(input.ParentId.Value))
                return "Không thể chuyển danh mục vào bên trong danh mục con của chính nó.";
        }
        if (await _context.NoteCategories.AnyAsync(c => c.UserId == userId && c.ParentId == input.ParentId
            && c.Name.ToLower() == name.ToLower() && c.Id != input.Id))
            return "Đã có danh mục cùng tên ở cùng cấp.";

        category ??= new NoteCategory { UserId = userId };
        category.Name = name;
        category.ParentId = input.ParentId;
        if (category.Id == 0) _context.NoteCategories.Add(category);
        await _context.SaveChangesAsync();
        return null;
    }

    public async Task<string?> DeleteCategoryAsync(int userId, int categoryId)
    {
        var category = await _context.NoteCategories.FirstOrDefaultAsync(c => c.Id == categoryId && c.UserId == userId);
        if (category == null) return "Không tìm thấy danh mục hoặc danh mục đã được xóa.";
        var children = await _context.NoteCategories.Where(c => c.UserId == userId && c.ParentId == categoryId).ToListAsync();
        foreach (var child in children) child.ParentId = category.ParentId;
        var notes = await _context.Notes.Where(n => n.UserId == userId && n.CategoryId == categoryId).ToListAsync();
        foreach (var note in notes) note.CategoryId = null;
        _context.NoteCategories.Remove(category);
        await _context.SaveChangesAsync();
        return null;
    }

    public async Task<string?> DeleteDocumentAsync(int userId, int documentId)
    {
        var document = await _context.Documents.FirstOrDefaultAsync(d => d.Id == documentId && d.UserId == userId);
        if (document == null || !document.FilePath.StartsWith("drive:", StringComparison.Ordinal))
            return "Không tìm thấy tài liệu thuộc thư viện Google Drive của bạn.";
        try
        {
            if (!await _drive.DeleteFileAsync(userId, document.FilePath[6..]))
                return "Google Drive chưa xác nhận xóa tệp. Bản ghi trong thư viện vẫn được giữ lại.";
        }
        catch (HttpRequestException)
        {
            return "Không thể xóa tệp trên Google Drive. Hãy kiểm tra kết nối rồi thử lại.";
        }
        _context.Documents.Remove(document);
        await _context.SaveChangesAsync();
        return null;
    }

    public async Task<string?> UploadDocumentAsync(int userId, IFormFile? file, string? description)
    {
        if (!await _drive.IsConnectedAsync(userId)) return "Hãy kết nối Google Drive trước khi tải tệp lên.";
        if (file == null || file.Length == 0) return "Vui lòng chọn tệp có nội dung.";
        if (file.Length > 20 * 1024 * 1024) return "Dung lượng tệp tối đa là 20 MB.";

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        var allowedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { ".pdf", ".doc", ".docx", ".txt", ".md", ".png", ".jpg", ".jpeg", ".gif", ".zip", ".xlsx", ".pptx" };
        if (!allowedExtensions.Contains(extension)) return "Định dạng tệp này chưa được hỗ trợ.";

        var safeName = Path.GetFileName(file.FileName.Replace('\\', '/'));
        if (safeName.Length > 255) safeName = safeName[^255..];
        var mimeType = _contentTypes.TryGetContentType(safeName, out var detectedType)
            ? detectedType : "application/octet-stream";
        string? driveFileId;
        await using (var stream = file.OpenReadStream())
            driveFileId = await _drive.UploadAsync(userId, safeName, mimeType, stream);
        if (string.IsNullOrWhiteSpace(driveFileId))
            return "Không thể tải tệp lên Google Drive. Kiểm tra kết nối Drive rồi thử lại.";

        _context.Documents.Add(new Document
        {
            UserId = userId,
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
            .FirstOrDefaultAsync(d => d.Id == documentId && d.UserId == userId);
        if (document == null || !document.FilePath.StartsWith("drive:", StringComparison.Ordinal))
            return (null, null, null);
        var bytes = await _drive.DownloadAsync(userId, document.FilePath[6..]);
        return (bytes, document.FileName, document.FileType);
    }
}
