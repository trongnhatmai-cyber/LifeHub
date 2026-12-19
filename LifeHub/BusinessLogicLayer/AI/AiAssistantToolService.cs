using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using LifeHub.BusinessLogicLayer.FinanceManagement;
using LifeHub.BusinessLogicLayer.HabitManagement;
using LifeHub.BusinessLogicLayer.LifestyleManagement;
using LifeHub.BusinessLogicLayer.SystemManagement;
using LifeHub.DataAccessLayer;
using Microsoft.EntityFrameworkCore;

namespace LifeHub.BusinessLogicLayer.AI;

/// <summary>
/// Thực thi các công cụ (Function Calling) để Trợ lý Gemini đọc – tạo – sửa – cập nhật
/// toàn bộ các phân hệ của LifeHub cho người dùng đang đăng nhập.
/// Mỗi phân hệ được tách thành partial class trong thư mục Tools/ để dễ bảo trì.
/// </summary>
public sealed partial class AiAssistantToolService
{
    private readonly ApplicationDbContext _context;
    private readonly HabitService _habitService;
    private readonly TransactionService _transactionService;
    private readonly LifestyleService _lifestyleService;
    private readonly AchievementService _achievements;

    public AiAssistantToolService(
        ApplicationDbContext context,
        HabitService habitService,
        TransactionService transactionService,
        LifestyleService lifestyleService,
        AchievementService achievements)
    {
        _context = context;
        _habitService = habitService;
        _transactionService = transactionService;
        _lifestyleService = lifestyleService;
        _achievements = achievements;
    }

    public IReadOnlyList<AiToolDeclaration> GetToolDeclarations()
    {
        var list = new List<AiToolDeclaration>
        {
            new(
                "list_user_items",
                "Tra cứu danh sách dữ liệu hiện có của người dùng trong LifeHub (task, sự kiện, môn học, lịch học, bài tập, thói quen, mục tiêu, kết quả then chốt, ví tiền, ngân sách, tiết kiệm, dự án kèm số thành viên, kế hoạch lối sống) để lấy đúng ID hoặc tên trước khi thao tác.",
                new
                {
                    type = "object",
                    properties = new
                    {
                        scope = new
                        {
                            type = "string",
                            @enum = new[]
                            {
                                "tasks", "events", "courses", "schedules", "assignments",
                                "habits", "goals", "key_results", "wallets", "budgets",
                                "savings_goals", "projects", "lifestyle_plans"
                            },
                            description = "Loại dữ liệu cần tra cứu."
                        }
                    },
                    required = new[] { "scope" }
                })
        };

        list.AddRange(GetProjectAndTaskToolDeclarations());
        list.AddRange(GetStudyAndTimeToolDeclarations());
        list.AddRange(GetGoalHabitLifestyleToolDeclarations());
        list.AddRange(GetFinanceAndKnowledgeToolDeclarations());
        return list;
    }

    public Task<object> ExecuteToolAsync(int userId, string toolName, JsonElement args) => toolName switch
    {
        "list_user_items" => ListUserItemsAsync(userId, args),

        // Dự án & Công việc
        "get_project_details" => GetProjectDetailsAsync(userId, args),
        "create_project" => CreateProjectAsync(userId, args),
        "update_project" => UpdateProjectAsync(userId, args),
        "delete_project" => DeleteProjectAsync(userId, args),
        "create_project_milestone" => CreateProjectMilestoneAsync(userId, args),
        "update_project_milestone" => UpdateProjectMilestoneAsync(userId, args),
        "delete_project_milestone" => DeleteProjectMilestoneAsync(userId, args),
        "toggle_project_milestone" => ToggleProjectMilestoneAsync(userId, args),
        "invite_project_member" => InviteProjectMemberAsync(userId, args),
        "remove_project_member" => RemoveProjectMemberAsync(userId, args),
        "create_task" => CreateTaskAsync(userId, args),
        "update_task" => UpdateTaskAsync(userId, args),
        "delete_task" => DeleteTaskAsync(userId, args),
        "add_subtask" => AddSubtaskAsync(userId, args),
        "complete_task" => CompleteTaskAsync(userId, args),
        "add_task_comment" => AddTaskCommentAsync(userId, args),
        "create_task_category" => CreateTaskCategoryAsync(userId, args),
        "update_task_category" => UpdateTaskCategoryAsync(userId, args),
        "delete_task_category" => DeleteTaskCategoryAsync(userId, args),

        // Học tập & Thời gian
        "create_semester" => CreateSemesterAsync(userId, args),
        "update_semester" => UpdateSemesterAsync(userId, args),
        "delete_semester" => DeleteSemesterAsync(userId, args),
        "create_course" => CreateCourseAsync(userId, args),
        "update_course" => UpdateCourseAsync(userId, args),
        "delete_course" => DeleteCourseAsync(userId, args),
        "create_course_schedule" => CreateCourseScheduleAsync(userId, args),
        "update_course_schedule" => UpdateCourseScheduleAsync(userId, args),
        "delete_course_schedule" => DeleteCourseScheduleAsync(userId, args),
        "create_assignment" => CreateAssignmentAsync(userId, args),
        "update_assignment" => UpdateAssignmentAsync(userId, args),
        "delete_assignment" => DeleteAssignmentAsync(userId, args),
        "mark_assignment_submitted" => MarkAssignmentSubmittedAsync(userId, args),
        "record_assignment_score" => RecordAssignmentScoreAsync(userId, args),
        "get_study_summary" => GetStudySummaryAsync(userId, args),
        "create_event" => CreateEventAsync(userId, args),
        "update_event" => UpdateEventAsync(userId, args),
        "delete_event" => DeleteEventAsync(userId, args),
        "complete_event" => CompleteEventAsync(userId, args),

        // Mục tiêu OKR, Thói quen & Lối sống
        "create_goal" => CreateGoalAsync(userId, args),
        "update_goal" => UpdateGoalAsync(userId, args),
        "delete_goal" => DeleteGoalAsync(userId, args),
        "create_key_result" => CreateKeyResultAsync(userId, args),
        "update_key_result" => UpdateKeyResultAsync(userId, args),
        "delete_key_result" => DeleteKeyResultAsync(userId, args),
        "update_key_result_progress" => UpdateKeyResultProgressAsync(userId, args),
        "create_habit" => CreateHabitAsync(userId, args),
        "update_habit" => UpdateHabitAsync(userId, args),
        "delete_habit" => DeleteHabitAsync(userId, args),
        "checkin_habit" => CheckInHabitAsync(userId, args),
        "update_habit_status" => UpdateHabitStatusAsync(userId, args),
        "log_lifestyle" => LogLifestyleAsync(userId, args),
        "create_lifestyle_plan" => CreateLifestylePlanAsync(userId, args),
        "update_lifestyle_plan" => UpdateLifestylePlanAsync(userId, args),
        "delete_lifestyle_plan" => DeleteLifestylePlanAsync(userId, args),
        "get_lifestyle_summary" => GetLifestyleSummaryAsync(userId),

        // Tài chính & Kiến thức / Tài liệu
        "get_budget_status" => GetBudgetStatusAsync(userId, args),
        "create_budget" => CreateBudgetAsync(userId, args),
        "delete_budget" => DeleteBudgetAsync(userId, args),
        "create_savings_goal" => CreateSavingsGoalAsync(userId, args),
        "update_savings_goal" => UpdateSavingsGoalAsync(userId, args),
        "delete_savings_goal" => DeleteSavingsGoalAsync(userId, args),
        "contribute_savings_goal" => ContributeSavingsGoalAsync(userId, args),
        "create_wallet" => CreateWalletAsync(userId, args),
        "update_wallet" => UpdateWalletAsync(userId, args),
        "delete_wallet" => DeleteWalletAsync(userId, args),
        "create_transaction" => CreateTransactionAsync(userId, args),
        "update_transaction" => UpdateTransactionAsync(userId, args),
        "delete_transaction" => DeleteTransactionAsync(userId, args),
        "create_note" => CreateNoteAsync(userId, args),
        "update_note" => UpdateNoteAsync(userId, args),
        "delete_note" => DeleteNoteAsync(userId, args),
        "search_notes_and_documents" => SearchNotesAndDocumentsAsync(userId, args),

        _ => Task.FromResult(Fail($"Công cụ `{toolName}` không tồn tại hoặc không thuộc quyền sử dụng của tài khoản."))
    };

    private async Task<object> ListUserItemsAsync(int userId, JsonElement args)
    {
        var scope = (GetString(args, "scope") ?? "").Trim().ToLowerInvariant();
        switch (scope)
        {
            case "tasks":
                return Ok(new
                {
                    items = await _context.Tasks.AsNoTracking()
                        .Where(t => (t.UserId == userId || t.AssignedTo == userId) && t.Status != "done" && t.Status != "completed")
                        .OrderBy(t => t.Deadline ?? DateTime.MaxValue)
                        .Take(25)
                        .Select(t => new
                        {
                            t.Id,
                            t.Title,
                            t.Priority,
                            t.Status,
                            t.ProjectId,
                            t.ParentTaskId,
                            Deadline = t.Deadline == null ? null : t.Deadline.Value.ToString("yyyy-MM-dd HH:mm")
                        })
                        .ToListAsync()
                });

            case "events":
                return Ok(new
                {
                    items = await _context.Events.AsNoTracking()
                        .Where(e => e.UserId == userId && e.StartTime >= DateTime.Today)
                        .OrderBy(e => e.StartTime)
                        .Take(25)
                        .Select(e => new { e.Id, e.Title, e.EventType, Start = e.StartTime.ToString("yyyy-MM-dd HH:mm"), e.Location })
                        .ToListAsync()
                });

            case "courses":
                return Ok(new
                {
                    items = await _context.Courses.AsNoTracking()
                        .Where(c => c.UserId == userId)
                        .OrderBy(c => c.CourseCode)
                        .Select(c => new { c.Id, c.CourseCode, c.CourseName, c.Credits, c.TargetScore, c.Status })
                        .ToListAsync()
                });

            case "schedules":
                return Ok(new
                {
                    items = await _context.CourseSchedules.AsNoTracking()
                        .Where(s => _context.Courses.Any(c => c.Id == s.CourseId && c.UserId == userId))
                        .OrderBy(s => s.DayOfWeek).ThenBy(s => s.StartTime)
                        .Select(s => new { s.Id, s.CourseId, s.DayOfWeek, Start = s.StartTime.ToString(@"hh\:mm"), End = s.EndTime.ToString(@"hh\:mm"), s.RoomOrLink })
                        .ToListAsync()
                });

            case "assignments":
                return Ok(new
                {
                    items = await (from a in _context.Assignments.AsNoTracking()
                                   join c in _context.Courses.AsNoTracking() on a.CourseId equals c.Id
                                   where c.UserId == userId
                                   orderby a.DueDate
                                   select new
                                   {
                                       a.Id,
                                       a.Title,
                                       Course = c.CourseCode + " - " + c.CourseName,
                                       a.AssignmentType,
                                       DueDate = a.DueDate.ToString("yyyy-MM-dd HH:mm"),
                                       a.WeightPercent,
                                       a.IsSubmitted,
                                       a.Score,
                                       a.MaxScore
                                   })
                        .Take(25)
                        .ToListAsync()
                });

            case "habits":
                return Ok(new
                {
                    items = await _context.Habits.AsNoTracking()
                        .Where(h => h.UserId == userId)
                        .OrderByDescending(h => h.Active).ThenBy(h => h.Title)
                        .Select(h => new { h.Id, h.Title, h.Frequency, h.TargetPerPeriod, h.CurrentStreak, h.Active })
                        .ToListAsync()
                });

            case "goals":
                return Ok(new
                {
                    items = await _context.Goals.AsNoTracking()
                        .Where(g => g.UserId == userId)
                        .OrderBy(g => g.IsCompleted).ThenBy(g => g.TargetDate ?? DateOnly.MaxValue)
                        .Select(g => new
                        {
                            g.Id,
                            g.Title,
                            g.Category,
                            g.GoalType,
                            g.Status,
                            g.ProgressPercent,
                            g.IsCompleted,
                            TargetDate = g.TargetDate == null ? null : g.TargetDate.Value.ToString("yyyy-MM-dd")
                        })
                        .ToListAsync()
                });

            case "key_results":
                return Ok(new
                {
                    items = await (from kr in _context.KeyResults.AsNoTracking()
                                   join g in _context.Goals.AsNoTracking() on kr.GoalId equals g.Id
                                   where g.UserId == userId
                                   select new
                                   {
                                       kr.Id,
                                       kr.GoalId,
                                       GoalTitle = g.Title,
                                       kr.Title,
                                       CurrentValue = kr.CurrentValue ?? 0m,
                                       kr.TargetValue,
                                       kr.Unit,
                                       kr.IsCompleted
                                   })
                        .Take(30)
                        .ToListAsync()
                });

            case "wallets":
                return Ok(new
                {
                    items = await _context.Wallets.AsNoTracking()
                        .Where(w => w.UserId == userId && w.IsActive)
                        .Select(w => new { w.Id, w.Name, w.InitialBalance })
                        .ToListAsync()
                });

            case "budgets":
                var now = DateTime.Today;
                return Ok(new
                {
                    items = await (from b in _context.Budgets.AsNoTracking()
                                   join c in _context.Categories.AsNoTracking() on b.CategoryId equals c.Id
                                   where b.UserId == userId && b.Month == now.Month && b.Year == now.Year
                                   select new { b.Id, Category = c.Name, b.LimitAmount, b.Month, b.Year, b.AlertThresholdPercent })
                        .ToListAsync()
                });

            case "savings_goals":
                return Ok(new
                {
                    items = await _context.SavingsGoals.AsNoTracking()
                        .Where(s => s.UserId == userId)
                        .OrderBy(s => s.IsAchieved).ThenBy(s => s.Deadline ?? DateOnly.MaxValue)
                        .Select(s => new
                        {
                            s.Id,
                            s.Title,
                            CurrentAmount = s.CurrentAmount ?? 0m,
                            s.TargetAmount,
                            s.IsAchieved,
                            Deadline = s.Deadline == null ? null : s.Deadline.Value.ToString("yyyy-MM-dd")
                        })
                        .ToListAsync()
                });

            case "projects":
                var myProjects = await _context.Projects.AsNoTracking()
                    .Where(p => p.CreatedBy == userId || _context.ProjectMembers.Any(pm => pm.ProjectId == p.Id && pm.UserId == userId))
                    .OrderByDescending(p => p.UpdatedAt ?? p.CreatedAt)
                    .ToListAsync();
                var projIds = myProjects.Select(p => p.Id).ToArray();
                var memberLookup = projIds.Length == 0
                    ? new Dictionary<int, HashSet<int>>()
                    : (await _context.ProjectMembers.AsNoTracking()
                        .Where(m => projIds.Contains(m.ProjectId))
                        .Select(m => new { m.ProjectId, m.UserId })
                        .ToListAsync())
                        .GroupBy(x => x.ProjectId)
                        .ToDictionary(g => g.Key, g => g.Select(x => x.UserId).ToHashSet());
                var milestoneCounts = projIds.Length == 0
                    ? new Dictionary<int, int>()
                    : await _context.ProjectMilestones.AsNoTracking()
                        .Where(m => projIds.Contains(m.ProjectId))
                        .GroupBy(m => m.ProjectId)
                        .ToDictionaryAsync(g => g.Key, g => g.Count());

                return Ok(new
                {
                    items = myProjects.Select(p =>
                    {
                        var ids = memberLookup.TryGetValue(p.Id, out var set) ? new HashSet<int>(set) : new HashSet<int>();
                        ids.Add(p.CreatedBy);
                        return new
                        {
                            p.Id,
                            p.Name,
                            p.Status,
                            p.ProgressPercent,
                            MemberCount = ids.Count,
                            MilestoneCount = milestoneCounts.GetValueOrDefault(p.Id, 0),
                            DueDate = p.DueDate?.ToString("yyyy-MM-dd")
                        };
                    }).ToList()
                });

            case "lifestyle_plans":
                return Ok(new
                {
                    items = await _context.LifestylePlans.AsNoTracking()
                        .Where(lp => lp.UserId == userId)
                        .OrderByDescending(lp => lp.IsActive).ThenByDescending(lp => lp.Id)
                        .Select(lp => new
                        {
                            lp.Id,
                            lp.Name,
                            lp.Frequency,
                            lp.IsActive,
                            StartDate = lp.StartDate.ToString("yyyy-MM-dd"),
                            EndDate = lp.EndDate == null ? null : lp.EndDate.Value.ToString("yyyy-MM-dd")
                        })
                        .ToListAsync()
                });

            default:
                return Fail("Phạm vi tra cứu không hợp lệ.");
        }
    }

    // ==================== Shared Lookups & Parsing Helpers ====================

    private async Task<int?> FindCourseIdAsync(int userId, string? keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword)) return null;
        var k = keyword.Trim();
        var courses = await _context.Courses.AsNoTracking().Where(c => c.UserId == userId).ToListAsync();
        return courses.FirstOrDefault(c =>
            c.CourseCode.Equals(k, StringComparison.OrdinalIgnoreCase) ||
            c.CourseCode.Contains(k, StringComparison.OrdinalIgnoreCase) ||
            c.CourseName.Contains(k, StringComparison.OrdinalIgnoreCase))?.Id;
    }

    private async Task<int?> FindVisibleProjectIdAsync(int userId, string? keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword)) return null;
        var k = keyword.Trim();
        var projects = await _context.Projects.AsNoTracking()
            .Where(p => p.CreatedBy == userId || _context.ProjectMembers.Any(pm => pm.ProjectId == p.Id && pm.UserId == userId))
            .ToListAsync();
        return projects.FirstOrDefault(p => p.Name.Equals(k, StringComparison.OrdinalIgnoreCase))?.Id
            ?? projects.FirstOrDefault(p => p.Name.Contains(k, StringComparison.OrdinalIgnoreCase))?.Id;
    }

    private async Task<bool> IsProjectManagerAsync(int projectId, int userId)
    {
        if (await _context.Projects.AsNoTracking().AnyAsync(p => p.Id == projectId && p.CreatedBy == userId))
            return true;
        return await (from m in _context.ProjectMembers.AsNoTracking()
                      join r in _context.ProjectRoles.AsNoTracking() on m.ProjectRoleId equals r.Id
                      where m.ProjectId == projectId && m.UserId == userId
                      select r.Name).AnyAsync(n => n.ToLower() == "manager");
    }

    private async Task<bool> CanEditProjectAsync(int projectId, int userId)
    {
        if (await IsProjectManagerAsync(projectId, userId)) return true;
        return await (from m in _context.ProjectMembers.AsNoTracking()
                      join r in _context.ProjectRoles.AsNoTracking() on m.ProjectRoleId equals r.Id
                      where m.ProjectId == projectId && m.UserId == userId
                      select r.Name).AnyAsync(n => n.ToLower() == "member");
    }

    private async Task<int?> FindTaskCategoryIdAsync(int userId, string? keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword)) return null;
        var k = keyword.Trim();
        var categories = await _context.TaskCategories.AsNoTracking().Where(c => c.UserId == userId).ToListAsync();
        return categories.FirstOrDefault(c => c.Name.Contains(k, StringComparison.OrdinalIgnoreCase))?.Id;
    }

    private static object Ok(object data) => new { success = true, data };
    private static object Fail(string error) => new { success = false, error };

    private static string? GetString(JsonElement args, string prop)
        => args.ValueKind == JsonValueKind.Object && args.TryGetProperty(prop, out var el) && el.ValueKind == JsonValueKind.String
            ? el.GetString()
            : null;

    private static int? GetInt(JsonElement args, string prop)
    {
        if (args.ValueKind != JsonValueKind.Object || !args.TryGetProperty(prop, out var el)) return null;
        if (el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out var i)) return i;
        if (el.ValueKind == JsonValueKind.Number && el.TryGetDouble(out var d)) return (int)Math.Round(d);
        if (el.ValueKind == JsonValueKind.String && int.TryParse(el.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var s)) return s;
        return null;
    }

    private static decimal? GetDecimal(JsonElement args, string prop)
    {
        if (args.ValueKind != JsonValueKind.Object || !args.TryGetProperty(prop, out var el)) return null;
        if (el.ValueKind == JsonValueKind.Number && el.TryGetDecimal(out var d)) return d;
        if (el.ValueKind == JsonValueKind.String && decimal.TryParse(el.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var s)) return s;
        return null;
    }

    private static bool? GetBool(JsonElement args, string prop)
    {
        if (args.ValueKind != JsonValueKind.Object || !args.TryGetProperty(prop, out var el)) return null;
        if (el.ValueKind == JsonValueKind.True) return true;
        if (el.ValueKind == JsonValueKind.False) return false;
        return null;
    }

    private static bool TryParseDateTime(string? raw, out DateTime result)
    {
        result = default;
        if (string.IsNullOrWhiteSpace(raw)) return false;
        var s = raw.Trim();
        string[] formats =
        {
            "yyyy-MM-ddTHH:mm", "yyyy-MM-ddTHH:mm:ss", "yyyy-MM-dd HH:mm", "yyyy-MM-dd HH:mm:ss",
            "yyyy-MM-dd", "dd/MM/yyyy HH:mm", "dd/MM/yyyy"
        };
        return DateTime.TryParseExact(s, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out result)
            || DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out result);
    }

    private static bool TryParseDate(string? raw, out DateOnly result)
    {
        result = default;
        if (string.IsNullOrWhiteSpace(raw)) return false;
        var s = raw.Trim();
        string[] formats = { "yyyy-MM-dd", "dd/MM/yyyy" };
        return DateOnly.TryParseExact(s, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out result)
            || DateOnly.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out result);
    }

    private static bool TryParseTime(string? raw, out TimeOnly result)
    {
        result = default;
        if (string.IsNullOrWhiteSpace(raw)) return false;
        var s = raw.Trim();
        string[] formats = { "HH:mm", "H:mm", "HH:mm:ss" };
        return TimeOnly.TryParseExact(s, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out result);
    }
}
