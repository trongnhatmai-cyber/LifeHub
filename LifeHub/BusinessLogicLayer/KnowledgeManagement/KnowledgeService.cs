using System.Globalization;
using LifeHub.DataAccessLayer;
using LifeHub.Models.KnowledgeManagement;
using LifeHub.Models.ViewModels.KnowledgeManagement;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace LifeHub.BusinessLogicLayer.KnowledgeManagement;

public sealed class KnowledgeService
{
    private readonly ApplicationDbContext _context;
    private readonly GoogleDriveService _drive;
    private readonly FileExtensionContentTypeProvider _contentTypes = new();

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

    public async Task<string?> CreateNoteAsync(int userId, SaveKnowledgeNoteInput input)
    {
        if (input.CategoryId.HasValue && !await _context.NoteCategories.AnyAsync(c =>
                c.Id == input.CategoryId.Value && c.UserId == userId))
            return "Danh mục đã chọn không tồn tại hoặc không thuộc tài khoản của bạn.";

        var now = DateTime.UtcNow;
        _context.Notes.Add(new Note
        {
            UserId = userId,
            CategoryId = input.CategoryId,
            Title = input.Title.Trim(),
            Content = input.Content?.Trim(),
            IsPinned = input.IsPinned,
            CreatedAt = now,
            UpdatedAt = now
        });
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
