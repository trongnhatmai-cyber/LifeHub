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

        var projectIds = _context.ProjectMembers.AsNoTracking()
            .Where(pm => pm.UserId == userId).Select(pm => pm.ProjectId);
        var projects = await _context.Projects.AsNoTracking()
            .Where(p => projectIds.Contains(p.Id) && p.Name.Contains(q))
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

        var notes = await _context.Notes.AsNoTracking()
            .Where(n => n.UserId == userId && n.Title.Contains(q))
            .OrderByDescending(n => n.CreatedAt).Take(PerGroup)
            .Select(n => n.Title).ToListAsync();
        if (notes.Count > 0)
            groups.Add(new SearchResultGroup("note", "Ghi chú", "file",
                notes.Select(title => new SearchResultItem(title, "Ghi chú", "/Knowledge")).ToList()));

        var goals = await _context.Goals.AsNoTracking()
            .Where(g => g.UserId == userId && g.Title.Contains(q))
            .OrderByDescending(g => g.Id).Take(PerGroup)
            .Select(g => g.Title).ToListAsync();
        if (goals.Count > 0)
            groups.Add(new SearchResultGroup("goal", "Mục tiêu", "target",
                goals.Select(title => new SearchResultItem(title, "Mục tiêu", "/Goal/GoalList")).ToList()));

        return groups;
    }
}

public sealed record SearchResultGroup(string Key, string Label, string Icon, IReadOnlyList<SearchResultItem> Items);

public sealed record SearchResultItem(string Title, string Meta, string Url);
