using LifeHub.DataAccessLayer;
using Microsoft.EntityFrameworkCore;

namespace LifeHub.BusinessLogicLayer.SystemManagement;

public sealed class SearchService
{
    private const int PerGroup = 5;
    private readonly ApplicationDbContext _context;

    public SearchService(ApplicationDbContext context) => _context = context;

    public async Task<IReadOnlyList<SearchResultGroup>> SearchAsync(int userId, string? query)
    {
        var q = (query ?? string.Empty).Trim();
        if (q.Length < 2 || q.Length > 80)
            return Array.Empty<SearchResultGroup>();

        var groups = new List<SearchResultGroup>();

        var tasks = await _context.Tasks.AsNoTracking()
            .Where(t => (t.UserId == userId || t.AssignedTo == userId) && t.Title.Contains(q))
            .OrderByDescending(t => t.CreatedAt).Take(PerGroup)
            .Select(t => new { t.Title, t.Status }).ToListAsync();
        if (tasks.Count > 0)
            groups.Add(new SearchResultGroup("task", "Công việc", "briefcase",
                tasks.Select(t => new SearchResultItem(t.Title, t.Status, "/Task/Task")).ToList()));

        var memberProjectIds = _context.ProjectMembers.AsNoTracking()
            .Where(pm => pm.UserId == userId).Select(pm => pm.ProjectId);
        var projects = await _context.Projects.AsNoTracking()
            .Where(p => (p.CreatedBy == userId || memberProjectIds.Contains(p.Id)) && p.Name.Contains(q))
            .OrderByDescending(p => p.CreatedAt).Take(PerGroup)
            .Select(p => new { p.Id, p.Name }).ToListAsync();
        if (projects.Count > 0)
            groups.Add(new SearchResultGroup("project", "Dự án", "users",
                projects.Select(p => new SearchResultItem(p.Name, "LIFE-" + p.Id, "/Project/Details/" + p.Id)).ToList()));

        var courses = await _context.Courses.AsNoTracking()
            .Where(c => c.UserId == userId && (c.CourseName.Contains(q) || c.CourseCode.Contains(q)))
            .OrderBy(c => c.CourseName).Take(PerGroup)
            .Select(c => new { c.CourseName, c.CourseCode }).ToListAsync();
        if (courses.Count > 0)
            groups.Add(new SearchResultGroup("course", "Môn học", "book",
                courses.Select(c => new SearchResultItem(c.CourseName, c.CourseCode, "/Study/Courses")).ToList()));

        var userCourseIds = _context.Courses.AsNoTracking()
            .Where(c => c.UserId == userId).Select(c => c.Id);
        var assignments = await _context.Assignments.AsNoTracking()
            .Where(a => userCourseIds.Contains(a.CourseId) && a.Title.Contains(q))
            .OrderBy(a => a.DueDate).Take(PerGroup)
            .Select(a => new { a.Title, a.DueDate }).ToListAsync();
        if (assignments.Count > 0)
            groups.Add(new SearchResultGroup("assignment", "Bài tập & Kỳ thi", "check-square",
                assignments.Select(a => new SearchResultItem(a.Title, a.DueDate.ToString("dd/MM"), "/Study/Assignments?q=" + Uri.EscapeDataString(a.Title))).ToList()));

        var sharedNoteIds = _context.SharedItems.AsNoTracking()
            .Where(s => s.SharedWithUserId == userId && s.ItemType == "note").Select(s => s.ItemId);
        var notes = await _context.Notes.AsNoTracking()
            .Where(n => (n.UserId == userId || sharedNoteIds.Contains(n.Id)) && n.Title.Contains(q))
            .OrderByDescending(n => n.UpdatedAt ?? n.CreatedAt).Take(PerGroup)
            .Select(n => new { n.Title, IsShared = n.UserId != userId }).ToListAsync();
        if (notes.Count > 0)
            groups.Add(new SearchResultGroup("note", "Ghi chú", "file",
                notes.Select(n => new SearchResultItem(n.Title, n.IsShared ? "Được chia sẻ" : "Ghi chú", "/Knowledge/Notes?q=" + Uri.EscapeDataString(n.Title))).ToList()));

        var sharedDocIds = _context.SharedItems.AsNoTracking()
            .Where(s => s.SharedWithUserId == userId && s.ItemType == "document").Select(s => s.ItemId);
        var documents = await _context.Documents.AsNoTracking()
            .Where(d => (d.UserId == userId || sharedDocIds.Contains(d.Id)) && d.FileName.Contains(q))
            .OrderByDescending(d => d.UploadedAt).Take(PerGroup)
            .Select(d => new { d.FileName, d.FileType, IsShared = d.UserId != userId }).ToListAsync();
        if (documents.Count > 0)
            groups.Add(new SearchResultGroup("document", "Tài liệu", "folder",
                documents.Select(d => new SearchResultItem(d.FileName, d.IsShared ? "Được chia sẻ" : (d.FileType ?? "Tài liệu"), "/Knowledge/Documents?q=" + Uri.EscapeDataString(d.FileName))).ToList()));

        var events = await _context.Events.AsNoTracking()
            .Where(e => e.UserId == userId && e.Title.Contains(q))
            .OrderByDescending(e => e.StartTime).Take(PerGroup)
            .Select(e => new { e.Title, e.StartTime }).ToListAsync();
        if (events.Count > 0)
            groups.Add(new SearchResultGroup("event", "Sự kiện", "calendar",
                events.Select(e => new SearchResultItem(e.Title, e.StartTime.ToString("dd/MM HH:mm"), "/Time/Events?q=" + Uri.EscapeDataString(e.Title))).ToList()));

        var goals = await _context.Goals.AsNoTracking()
            .Where(g => g.UserId == userId && g.Title.Contains(q))
            .OrderByDescending(g => g.Id).Take(PerGroup)
            .Select(g => new { g.Id, g.Title, g.ProgressPercent }).ToListAsync();
        if (goals.Count > 0)
            groups.Add(new SearchResultGroup("goal", "Mục tiêu", "target",
                goals.Select(g => new SearchResultItem(g.Title, g.ProgressPercent + "%", "/Goal/KeyResult?goalId=" + g.Id)).ToList()));

        var habits = await _context.Habits.AsNoTracking()
            .Where(h => h.UserId == userId && h.Title.Contains(q))
            .OrderByDescending(h => h.CurrentStreak).Take(PerGroup)
            .Select(h => new { h.Title, h.CurrentStreak }).ToListAsync();
        if (habits.Count > 0)
            groups.Add(new SearchResultGroup("habit", "Thói quen", "flame",
                habits.Select(h => new SearchResultItem(h.Title, $"Chuỗi {h.CurrentStreak}", "/Habit/HabitList?q=" + Uri.EscapeDataString(h.Title))).ToList()));

        var transactions = await _context.Transactions.AsNoTracking()
            .Where(t => t.UserId == userId && t.Note != null && t.Note.Contains(q))
            .OrderByDescending(t => t.TransactionDate).ThenByDescending(t => t.Id).Take(PerGroup)
            .Select(t => new { t.Note, t.Amount, t.TransactionDate }).ToListAsync();
        if (transactions.Count > 0)
            groups.Add(new SearchResultGroup("transaction", "Giao dịch", "wallet",
                transactions.Select(t => new SearchResultItem(t.Note!, $"{t.Amount:N0} ₫ · {t.TransactionDate:dd/MM}", "/Transaction?Q=" + Uri.EscapeDataString(t.Note!))).ToList()));

        return groups;
    }
}

public sealed record SearchResultGroup(string Key, string Label, string Icon, IReadOnlyList<SearchResultItem> Items);

public sealed record SearchResultItem(string Title, string Meta, string Url);
