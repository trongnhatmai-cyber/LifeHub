using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
using LifeHub.Models.ProjectManagement;
using LifeHub.Models.SystemManagement;
using LifeHub.Models.TaskManagement;
using Microsoft.EntityFrameworkCore;
using TaskEntity = LifeHub.Models.TaskManagement.Task;

namespace LifeHub.BusinessLogicLayer.AI;

public sealed partial class AiAssistantToolService
{
    private IEnumerable<AiToolDeclaration> GetProjectAndTaskToolDeclarations() => new AiToolDeclaration[]
    {
        new(
            "get_project_details",
            "Đọc thông tin chi tiết của một dự án (số lượng thành viên, danh sách thành viên & vai trò, lời mời đang chờ, các cột mốc milestone, danh sách task và tiến độ).",
            new
            {
                type = "object",
                properties = new
                {
                    project_id = new { type = "integer", description = "ID dự án (nếu biết)." },
                    project_keyword = new { type = "string", description = "Tên hoặc từ khóa dự án cần xem chi tiết." }
                }
            }),

        new(
            "create_project",
            "Tạo một dự án (Project) mới trong phân hệ Dự án.",
            new
            {
                type = "object",
                properties = new
                {
                    name = new { type = "string", description = "Tên dự án (tối đa 100 ký tự)." },
                    description = new { type = "string", description = "Mô tả ngắn mục tiêu dự án (tối đa 1000 ký tự)." },
                    start_date = new { type = "string", description = "Ngày bắt đầu yyyy-MM-dd (mặc định hôm nay)." },
                    due_date = new { type = "string", description = "Hạn chót yyyy-MM-dd (mặc định +14 ngày nếu chưa nêu rõ)." },
                    status = new { type = "string", @enum = new[] { "planning", "running" }, description = "Trạng thái: planning (Lên kế hoạch) hoặc running (Đang chạy)." }
                },
                required = new[] { "name" }
            }),

        new(
            "update_project",
            "Cập nhật thông tin hoặc trạng thái dự án (chỉ Manager/chủ dự án thực hiện được).",
            new
            {
                type = "object",
                properties = new
                {
                    project_id = new { type = "integer", description = "ID dự án." },
                    project_keyword = new { type = "string", description = "Tên dự án nếu chưa biết ID." },
                    name = new { type = "string", description = "Tên dự án mới." },
                    description = new { type = "string", description = "Mô tả mới." },
                    start_date = new { type = "string", description = "Ngày bắt đầu yyyy-MM-dd." },
                    due_date = new { type = "string", description = "Hạn chót yyyy-MM-dd." },
                    status = new { type = "string", @enum = new[] { "planning", "running", "paused", "completed" }, description = "Trạng thái mới." }
                }
            }),

        new(
            "create_project_milestone",
            "Thêm một cột mốc (Milestone) vào dự án (chỉ Manager/chủ dự án).",
            new
            {
                type = "object",
                properties = new
                {
                    project_id = new { type = "integer", description = "ID dự án." },
                    project_keyword = new { type = "string", description = "Tên dự án nếu chưa biết ID." },
                    title = new { type = "string", description = "Tên cột mốc (tối đa 150 ký tự)." },
                    due_date = new { type = "string", description = "Hạn cột mốc yyyy-MM-dd." }
                },
                required = new[] { "title", "due_date" }
            }),

        new(
            "toggle_project_milestone",
            "Đánh dấu hoàn thành hoặc mở lại một cột mốc (Milestone) của dự án (chỉ Manager/chủ dự án).",
            new
            {
                type = "object",
                properties = new
                {
                    project_id = new { type = "integer", description = "ID dự án." },
                    project_keyword = new { type = "string", description = "Tên dự án." },
                    milestone_id = new { type = "integer", description = "ID cột mốc." },
                    title_keyword = new { type = "string", description = "Từ khóa tên cột mốc nếu chưa biết ID." }
                }
            }),

        new(
            "invite_project_member",
            "Gửi lời mời tham gia dự án qua email với vai trò Member, Viewer hoặc Manager (chỉ Manager/chủ dự án).",
            new
            {
                type = "object",
                properties = new
                {
                    project_id = new { type = "integer", description = "ID dự án." },
                    project_keyword = new { type = "string", description = "Tên dự án." },
                    email = new { type = "string", description = "Email người được mời." },
                    role = new { type = "string", @enum = new[] { "Member", "Viewer", "Manager" }, description = "Vai trò trong dự án (mặc định Member)." }
                },
                required = new[] { "email" }
            }),

        new(
            "create_task",
            "Tạo công việc (Task) mới trong LifeHub (có thể gắn vào dự án, môn học, hoặc giao cho thành viên dự án).",
            new
            {
                type = "object",
                properties = new
                {
                    title = new { type = "string", description = "Tiêu đề ngắn gọn của công việc (tối đa 200 ký tự)." },
                    description = new { type = "string", description = "Mô tả chi tiết nếu có." },
                    priority = new { type = "string", @enum = new[] { "urgent", "high", "medium", "low" }, description = "Mức độ ưu tiên (mặc định: medium)." },
                    status = new { type = "string", @enum = new[] { "todo", "in_progress", "review", "done" }, description = "Trạng thái (mặc định: todo)." },
                    deadline = new { type = "string", description = "Hạn hoàn thành yyyy-MM-dd hoặc yyyy-MM-ddTHH:mm." },
                    estimated_minutes = new { type = "integer", description = "Thời lượng ước tính (phút)." },
                    course_keyword = new { type = "string", description = "Tên/mã môn học liên kết." },
                    project_keyword = new { type = "string", description = "Tên dự án liên kết." },
                    category_keyword = new { type = "string", description = "Tên danh mục công việc." },
                    assignee_keyword = new { type = "string", description = "Tên hoặc email thành viên được giao (khi gắn dự án)." }
                },
                required = new[] { "title" }
            }),

        new(
            "update_task",
            "Chỉnh sửa hoặc cập nhật trạng thái/deadline/độ ưu tiên/người phụ trách của một Task hiện có.",
            new
            {
                type = "object",
                properties = new
                {
                    task_id = new { type = "integer", description = "ID của task." },
                    title_keyword = new { type = "string", description = "Từ khóa tìm task nếu chưa biết ID." },
                    new_title = new { type = "string", description = "Tiêu đề mới (nếu đổi)." },
                    description = new { type = "string", description = "Mô tả mới." },
                    priority = new { type = "string", @enum = new[] { "urgent", "high", "medium", "low" }, description = "Ưu tiên mới." },
                    status = new { type = "string", @enum = new[] { "todo", "in_progress", "review", "done" }, description = "Trạng thái mới." },
                    deadline = new { type = "string", description = "Hạn mới yyyy-MM-dd hoặc yyyy-MM-ddTHH:mm." },
                    estimated_minutes = new { type = "integer", description = "Thời lượng ước tính mới (phút)." },
                    category_keyword = new { type = "string", description = "Tên danh mục công việc mới." },
                    assignee_keyword = new { type = "string", description = "Tên/email thành viên phụ trách mới (trong dự án)." }
                }
            }),

        new(
            "add_subtask",
            "Thêm việc con (Subtask) cho một công việc (Task) đã có.",
            new
            {
                type = "object",
                properties = new
                {
                    parent_task_id = new { type = "integer", description = "ID task cha." },
                    parent_title_keyword = new { type = "string", description = "Từ khóa tên task cha nếu chưa biết ID." },
                    title = new { type = "string", description = "Tên việc con (tối đa 200 ký tự)." }
                },
                required = new[] { "title" }
            }),

        new(
            "complete_task",
            "Đánh dấu một công việc (Task) là đã hoàn thành (done).",
            new
            {
                type = "object",
                properties = new
                {
                    task_id = new { type = "integer", description = "ID của task." },
                    title_keyword = new { type = "string", description = "Từ khóa tiêu đề task nếu chưa biết ID." }
                }
            }),

        new(
            "add_task_comment",
            "Thêm ghi chú/bình luận vào một Task.",
            new
            {
                type = "object",
                properties = new
                {
                    task_id = new { type = "integer", description = "ID task." },
                    title_keyword = new { type = "string", description = "Từ khóa tên task." },
                    content = new { type = "string", description = "Nội dung bình luận." }
                },
                required = new[] { "content" }
            }),

        new(
            "delete_task",
            "Xóa một công việc (Task) và các việc con/bình luận liên quan.",
            new
            {
                type = "object",
                properties = new
                {
                    task_id = new { type = "integer", description = "ID của task." },
                    title_keyword = new { type = "string", description = "Từ khóa tên task nếu chưa biết ID." }
                }
            }),

        new(
            "create_task_category",
            "Tạo danh mục công việc (TaskCategory) mới.",
            new
            {
                type = "object",
                properties = new
                {
                    name = new { type = "string", description = "Tên danh mục (tối đa 50 ký tự)." },
                    color = new { type = "string", description = "Mã màu #RRGGBB (mặc định #8B9CF6)." },
                    description = new { type = "string", description = "Mô tả ngắn." }
                },
                required = new[] { "name" }
            }),

        new(
            "update_task_category",
            "Sửa tên, màu sắc hoặc mô tả của danh mục công việc.",
            new
            {
                type = "object",
                properties = new
                {
                    category_id = new { type = "integer", description = "ID danh mục." },
                    name_keyword = new { type = "string", description = "Tên danh mục hiện tại." },
                    new_name = new { type = "string", description = "Tên mới." },
                    color = new { type = "string", description = "Mã màu mới #RRGGBB." },
                    description = new { type = "string", description = "Mô tả mới." }
                }
            }),

        new(
            "delete_task_category",
            "Xóa một danh mục công việc (các task thuộc danh mục sẽ chuyển về chưa phân loại).",
            new
            {
                type = "object",
                properties = new
                {
                    category_id = new { type = "integer", description = "ID danh mục." },
                    name_keyword = new { type = "string", description = "Tên danh mục." }
                }
            }),

        new(
            "delete_project",
            "Xóa một dự án (chỉ người tạo dự án thực hiện được).",
            new
            {
                type = "object",
                properties = new
                {
                    project_id = new { type = "integer", description = "ID dự án." },
                    project_keyword = new { type = "string", description = "Tên dự án." }
                }
            }),

        new(
            "update_project_milestone",
            "Sửa tên hoặc hạn chót của một cột mốc (Milestone) trong dự án.",
            new
            {
                type = "object",
                properties = new
                {
                    project_id = new { type = "integer", description = "ID dự án." },
                    project_keyword = new { type = "string", description = "Tên dự án." },
                    milestone_id = new { type = "integer", description = "ID cột mốc." },
                    title_keyword = new { type = "string", description = "Từ khóa tên cột mốc." },
                    new_title = new { type = "string", description = "Tên cột mốc mới." },
                    due_date = new { type = "string", description = "Hạn mới yyyy-MM-dd." }
                }
            }),

        new(
            "delete_project_milestone",
            "Xóa một cột mốc (Milestone) khỏi dự án.",
            new
            {
                type = "object",
                properties = new
                {
                    project_id = new { type = "integer", description = "ID dự án." },
                    project_keyword = new { type = "string", description = "Tên dự án." },
                    milestone_id = new { type = "integer", description = "ID cột mốc." },
                    title_keyword = new { type = "string", description = "Từ khóa tên cột mốc." }
                }
            }),

        new(
            "remove_project_member",
            "Xóa một thành viên khỏi dự án (chỉ Manager/chủ dự án thực hiện được).",
            new
            {
                type = "object",
                properties = new
                {
                    project_id = new { type = "integer", description = "ID dự án." },
                    project_keyword = new { type = "string", description = "Tên dự án." },
                    member_keyword = new { type = "string", description = "Tên hoặc email thành viên cần xóa." }
                },
                required = new[] { "member_keyword" }
            })
    };

    private async Task<Project?> ResolveProjectAsync(int userId, JsonElement args)
    {
        var pid = GetInt(args, "project_id");
        if (pid.HasValue && pid.Value > 0)
        {
            return await _context.Projects.FirstOrDefaultAsync(p =>
                p.Id == pid.Value &&
                (p.CreatedBy == userId || _context.ProjectMembers.Any(m => m.ProjectId == p.Id && m.UserId == userId)));
        }

        var foundId = await FindVisibleProjectIdAsync(userId, GetString(args, "project_keyword"));
        return foundId.HasValue ? await _context.Projects.FirstOrDefaultAsync(p => p.Id == foundId.Value) : null;
    }

    private async Task<object> GetProjectDetailsAsync(int userId, JsonElement args)
    {
        var project = await ResolveProjectAsync(userId, args);
        if (project == null)
            return Fail("Không tìm thấy dự án thuộc tài khoản của bạn. Hãy nêu rõ tên hoặc ID dự án.");

        var memberRows = await _context.ProjectMembers.AsNoTracking().Where(m => m.ProjectId == project.Id).ToListAsync();
        var roles = await _context.ProjectRoles.AsNoTracking().ToDictionaryAsync(r => r.Id, r => r.Name);
        var pendingInvites = await _context.ProjectInvitations.AsNoTracking()
            .Where(i => i.ProjectId == project.Id && i.Status == "pending" && (!i.ExpiresAt.HasValue || i.ExpiresAt > DateTime.Now))
            .ToListAsync();

        var userIds = memberRows.Select(m => m.UserId).Append(project.CreatedBy).Distinct().ToArray();
        var users = await _context.Users.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => new { u.FullName, u.Email });

        var tasks = await _context.Tasks.AsNoTracking()
            .Where(t => t.ProjectId == project.Id && !t.ParentTaskId.HasValue)
            .OrderBy(t => t.Deadline ?? DateTime.MaxValue)
            .ToListAsync();

        var milestones = await _context.ProjectMilestones.AsNoTracking()
            .Where(m => m.ProjectId == project.Id)
            .OrderBy(m => m.DueDate)
            .ToListAsync();

        var members = memberRows.Select(m => new
        {
            UserId = m.UserId,
            Name = users.TryGetValue(m.UserId, out var u) ? u.FullName : "Thành viên",
            Email = users.TryGetValue(m.UserId, out var u2) ? u2.Email : "",
            Role = m.UserId == project.CreatedBy ? "Manager" : roles.GetValueOrDefault(m.ProjectRoleId, "Member"),
            OpenTasks = tasks.Count(t => t.AssignedTo == m.UserId && t.Status != "done")
        }).ToList();

        if (members.All(m => m.UserId != project.CreatedBy))
        {
            members.Insert(0, new
            {
                UserId = project.CreatedBy,
                Name = users.TryGetValue(project.CreatedBy, out var u) ? u.FullName : "Trưởng nhóm",
                Email = users.TryGetValue(project.CreatedBy, out var u2) ? u2.Email : "",
                Role = "Manager",
                OpenTasks = tasks.Count(t => t.AssignedTo == project.CreatedBy && t.Status != "done")
            });
        }

        return Ok(new
        {
            project.Id,
            project.Name,
            project.Description,
            project.Status,
            StartDate = project.StartDate.ToString("dd/MM/yyyy"),
            DueDate = project.DueDate?.ToString("dd/MM/yyyy"),
            ProgressPercent = ComputeProjectProgress(
                tasks.Count, tasks.Count(t => t.Status == "done"),
                milestones.Count, milestones.Count(m => m.IsCompleted),
                project.Status),
            MemberCount = members.Count,
            Members = members,
            PendingInvitationsCount = pendingInvites.Count,
            PendingInvites = pendingInvites.Select(i => new { i.InvitedEmail, Role = roles.GetValueOrDefault(i.ProjectRoleId, "Member") }).ToList(),
            Milestones = milestones.Select(m => new { m.Id, m.Title, DueDate = m.DueDate?.ToString("dd/MM/yyyy"), m.IsCompleted }).ToList(),
            TaskSummary = new
            {
                Total = tasks.Count,
                Todo = tasks.Count(t => t.Status == "todo"),
                InProgress = tasks.Count(t => t.Status == "in_progress"),
                Review = tasks.Count(t => t.Status == "review"),
                Done = tasks.Count(t => t.Status == "done"),
                Overdue = tasks.Count(t => t.Status != "done" && t.Deadline.HasValue && t.Deadline.Value < DateTime.Now)
            },
            OpenTasks = tasks.Where(t => t.Status != "done").Take(15).Select(t => new
            {
                t.Id,
                t.Title,
                t.Status,
                t.Priority,
                Assignee = t.AssignedTo.HasValue && users.TryGetValue(t.AssignedTo.Value, out var au) ? au.FullName : "Chưa giao",
                Deadline = t.Deadline?.ToString("dd/MM/yyyy HH:mm")
            }).ToList(),
            url = $"/Project/Details/{project.Id}"
        });
    }

    private async Task<object> CreateProjectAsync(int userId, JsonElement args)
    {
        var name = (GetString(args, "name") ?? string.Empty).Trim();
        if (name.Length is < 1 or > 100)
            return Fail("Tên dự án phải từ 1 đến 100 ký tự.");

        var desc = GetString(args, "description")?.Trim();
        if (desc?.Length > 1000) desc = desc[..1000];

        var start = DateOnly.FromDateTime(DateTime.Today);
        var startRaw = GetString(args, "start_date");
        if (!string.IsNullOrWhiteSpace(startRaw))
        {
            if (!TryParseDate(startRaw, out start))
                return Fail("Ngày bắt đầu dự án không hợp lệ (cần yyyy-MM-dd).");
        }

        var due = start.AddDays(14);
        var dueRaw = GetString(args, "due_date");
        if (!string.IsNullOrWhiteSpace(dueRaw))
        {
            if (!TryParseDate(dueRaw, out due))
                return Fail("Hạn chót dự án không hợp lệ (cần yyyy-MM-dd).");
        }
        if (due < start)
            return Fail("Hạn chót dự án không được nhỏ hơn ngày bắt đầu.");

        var status = (GetString(args, "status") ?? "planning").Trim().ToLowerInvariant();
        if (status is not ("planning" or "running")) status = "planning";

        var project = new Project
        {
            CreatedBy = userId,
            Name = name,
            Description = string.IsNullOrWhiteSpace(desc) ? null : desc,
            StartDate = start,
            DueDate = due,
            Status = status,
            CreatedAt = DateTime.Now
        };
        _context.Projects.Add(project);
        await _context.SaveChangesAsync();

        _context.ProjectActivities.Add(new ProjectActivity
        {
            ProjectId = project.Id,
            UserId = userId,
            Action = "project_created",
            Detail = "Đã tạo dự án qua Trợ lý AI.",
            CreatedAt = DateTime.Now
        });
        await _context.SaveChangesAsync();

        return Ok(new
        {
            projectId = project.Id,
            name = project.Name,
            status = project.Status,
            startDate = project.StartDate.ToString("dd/MM/yyyy"),
            dueDate = project.DueDate?.ToString("dd/MM/yyyy"),
            memberCount = 1,
            url = $"/Project/Details/{project.Id}"
        });
    }

    private async Task<object> UpdateProjectAsync(int userId, JsonElement args)
    {
        var project = await ResolveProjectAsync(userId, args);
        if (project == null)
            return Fail("Không tìm thấy dự án cần cập nhật.");
        if (!await IsProjectManagerAsync(project.Id, userId))
            return Fail("Bạn không có quyền Manager để chỉnh sửa thông tin dự án này.");

        var newName = GetString(args, "name")?.Trim();
        if (newName != null)
        {
            if (newName.Length is < 1 or > 100) return Fail("Tên dự án phải từ 1 đến 100 ký tự.");
            project.Name = newName;
        }

        var desc = GetString(args, "description")?.Trim();
        if (desc != null)
            project.Description = desc.Length > 1000 ? desc[..1000] : (desc.Length == 0 ? null : desc);

        if (!string.IsNullOrWhiteSpace(GetString(args, "start_date")))
        {
            if (!TryParseDate(GetString(args, "start_date"), out var sd)) return Fail("Ngày bắt đầu không hợp lệ.");
            project.StartDate = sd;
        }
        if (!string.IsNullOrWhiteSpace(GetString(args, "due_date")))
        {
            if (!TryParseDate(GetString(args, "due_date"), out var dd)) return Fail("Hạn chót không hợp lệ.");
            project.DueDate = dd;
        }
        if (project.DueDate.HasValue && project.DueDate.Value < project.StartDate)
            return Fail("Hạn chót không được trước ngày bắt đầu.");

        var status = GetString(args, "status")?.Trim().ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (status is not ("planning" or "running" or "paused" or "completed"))
                return Fail("Trạng thái dự án chỉ nhận: planning, running, paused hoặc completed.");
            project.Status = status;
        }

        project.UpdatedAt = DateTime.Now;
        _context.ProjectActivities.Add(new ProjectActivity
        {
            ProjectId = project.Id,
            UserId = userId,
            Action = "project_updated",
            Detail = $"Đã cập nhật thông tin dự án \"{project.Name}\".",
            CreatedAt = DateTime.Now
        });
        await _context.SaveChangesAsync();

        return Ok(new
        {
            projectId = project.Id,
            name = project.Name,
            status = project.Status,
            dueDate = project.DueDate?.ToString("dd/MM/yyyy"),
            url = $"/Project/Details/{project.Id}"
        });
    }

    private async Task<object> CreateProjectMilestoneAsync(int userId, JsonElement args)
    {
        var project = await ResolveProjectAsync(userId, args);
        if (project == null) return Fail("Không tìm thấy dự án.");
        if (!await IsProjectManagerAsync(project.Id, userId))
            return Fail("Chỉ Manager/chủ dự án mới có thể thêm cột mốc.");

        var title = (GetString(args, "title") ?? string.Empty).Trim();
        if (title.Length is < 1 or > 150)
            return Fail("Tên cột mốc phải từ 1 đến 150 ký tự.");
        if (!TryParseDate(GetString(args, "due_date"), out var due))
            return Fail("Hạn cột mốc không hợp lệ (cần yyyy-MM-dd).");

        var milestone = new ProjectMilestone
        {
            ProjectId = project.Id,
            Title = title,
            DueDate = due
        };
        _context.ProjectMilestones.Add(milestone);
        _context.ProjectActivities.Add(new ProjectActivity
        {
            ProjectId = project.Id,
            UserId = userId,
            Action = "milestone_added",
            Detail = $"Đã thêm cột mốc: {title}",
            CreatedAt = DateTime.Now
        });
        await _context.SaveChangesAsync();
        await SyncProjectProgressAsync(project.Id);

        return Ok(new
        {
            milestoneId = milestone.Id,
            projectId = project.Id,
            projectName = project.Name,
            title = milestone.Title,
            dueDate = due.ToString("dd/MM/yyyy"),
            url = $"/Project/Details/{project.Id}"
        });
    }

    private async Task<object> ToggleProjectMilestoneAsync(int userId, JsonElement args)
    {
        var project = await ResolveProjectAsync(userId, args);
        if (project == null) return Fail("Không tìm thấy dự án.");
        if (!await IsProjectManagerAsync(project.Id, userId))
            return Fail("Chỉ Manager/chủ dự án mới có thể cập nhật cột mốc.");

        var mId = GetInt(args, "milestone_id");
        var kw = GetString(args, "title_keyword")?.Trim();

        ProjectMilestone? milestone = null;
        if (mId.HasValue && mId.Value > 0)
        {
            milestone = await _context.ProjectMilestones.FirstOrDefaultAsync(m => m.Id == mId.Value && m.ProjectId == project.Id);
        }
        else if (!string.IsNullOrWhiteSpace(kw))
        {
            var list = await _context.ProjectMilestones.Where(m => m.ProjectId == project.Id).ToListAsync();
            milestone = list.FirstOrDefault(m => m.Title.Contains(kw, StringComparison.OrdinalIgnoreCase));
        }
        if (milestone == null) return Fail("Không tìm thấy cột mốc phù hợp trong dự án.");

        milestone.IsCompleted = !milestone.IsCompleted;
        _context.ProjectActivities.Add(new ProjectActivity
        {
            ProjectId = project.Id,
            UserId = userId,
            Action = "milestone_status",
            Detail = $"Đã {(milestone.IsCompleted ? "hoàn thành" : "mở lại")} cột mốc: {milestone.Title}",
            CreatedAt = DateTime.Now
        });
        await _context.SaveChangesAsync();
        await SyncProjectProgressAsync(project.Id);

        return Ok(new
        {
            milestoneId = milestone.Id,
            title = milestone.Title,
            isCompleted = milestone.IsCompleted,
            url = $"/Project/Details/{project.Id}"
        });
    }

    private async Task<object> InviteProjectMemberAsync(int userId, JsonElement args)
    {
        var project = await ResolveProjectAsync(userId, args);
        if (project == null) return Fail("Không tìm thấy dự án.");
        if (!await IsProjectManagerAsync(project.Id, userId))
            return Fail("Chỉ Manager/chủ dự án mới có quyền mời thành viên.");

        var email = (GetString(args, "email") ?? string.Empty).Trim().ToLowerInvariant();
        if (email.Length > 254 || !new EmailAddressAttribute().IsValid(email))
            return Fail("Địa chỉ email người được mời không hợp lệ.");

        var rawRole = (GetString(args, "role") ?? "Member").Trim();
        var role = rawRole.Equals("Manager", StringComparison.OrdinalIgnoreCase) ? "Manager"
            : rawRole.Equals("Viewer", StringComparison.OrdinalIgnoreCase) ? "Viewer"
            : "Member";

        var target = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Email == email);
        if (target?.Id == userId || target?.Id == project.CreatedBy)
            return Fail("Không thể mời chính bạn hoặc chủ dự án.");
        if (target != null && await _context.ProjectMembers.AnyAsync(m => m.ProjectId == project.Id && m.UserId == target.Id))
            return Fail("Người này đã là thành viên của dự án.");
        if (await _context.ProjectInvitations.AnyAsync(i =>
                i.ProjectId == project.Id && i.InvitedEmail == email && i.Status == "pending" &&
                (!i.ExpiresAt.HasValue || i.ExpiresAt > DateTime.Now)))
        {
            return Fail("Đã có lời mời đang chờ cho email này.");
        }

        var roleRow = await _context.ProjectRoles.FirstOrDefaultAsync(r => r.Name.ToLower() == role.ToLower());
        if (roleRow == null)
        {
            roleRow = new ProjectRole
            {
                Name = role,
                Description = role switch { "Manager" => "Quản lý toàn bộ dự án.", "Viewer" => "Chỉ xem nội dung dự án.", _ => "Tạo và cập nhật nhiệm vụ." },
                IsDefault = role == "Member",
                CreatedAt = DateTime.Now
            };
            _context.ProjectRoles.Add(roleRow);
            await _context.SaveChangesAsync();
        }

        var invitation = new ProjectInvitation
        {
            ProjectId = project.Id,
            InvitedBy = userId,
            InvitedUserId = target?.Id,
            InvitedEmail = email,
            ProjectRoleId = roleRow.Id,
            Token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),
            Status = "pending",
            CreatedAt = DateTime.Now,
            ExpiresAt = DateTime.Now.AddDays(7)
        };
        _context.ProjectInvitations.Add(invitation);
        _context.ProjectActivities.Add(new ProjectActivity
        {
            ProjectId = project.Id,
            UserId = userId,
            Action = "member_invited",
            Detail = $"Đã mời {email}.",
            CreatedAt = DateTime.Now
        });
        await _context.SaveChangesAsync();

        if (target != null)
        {
            var inviterName = await _context.Users.AsNoTracking()
                .Where(u => u.Id == userId).Select(u => u.FullName).FirstOrDefaultAsync() ?? "Một thành viên";
            _context.Notifications.Add(new Notification
            {
                UserId = target.Id,
                Title = "Lời mời tham gia dự án",
                Message = $"{inviterName} đã mời bạn tham gia dự án “{project.Name}” với vai trò {role}.",
                LinkUrl = $"/Project/Details/{project.Id}",
                NotificationType = "project_invitation",
                RefType = "project_invitation",
                RefId = invitation.Id,
                CreatedAt = DateTime.Now
            });
            await _context.SaveChangesAsync();
        }

        return Ok(new
        {
            invitationId = invitation.Id,
            projectId = project.Id,
            invitedEmail = email,
            role,
            url = $"/Project/Details/{project.Id}"
        });
    }

    private async Task<object> CreateTaskAsync(int userId, JsonElement args)
    {
        var title = (GetString(args, "title") ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(title) || title.Length > 200)
            return Fail("Tên công việc phải từ 1 đến 200 ký tự.");

        var priority = (GetString(args, "priority") ?? "medium").Trim().ToLowerInvariant();
        if (priority is not ("urgent" or "high" or "medium" or "low")) priority = "medium";

        var status = (GetString(args, "status") ?? "todo").Trim().ToLowerInvariant();
        if (status is not ("todo" or "in_progress" or "review" or "done")) status = "todo";

        DateTime? deadline = null;
        var deadlineRaw = GetString(args, "deadline");
        if (!string.IsNullOrWhiteSpace(deadlineRaw))
        {
            if (!TryParseDateTime(deadlineRaw, out var parsed))
                return Fail($"Định dạng hạn chót '{deadlineRaw}' không hợp lệ (cần yyyy-MM-dd hoặc yyyy-MM-ddTHH:mm).");
            deadline = parsed;
        }

        var est = GetInt(args, "estimated_minutes");
        if (est.HasValue && est.Value <= 0) est = null;

        int? courseId = await FindCourseIdAsync(userId, GetString(args, "course_keyword"));
        int? projectId = await FindVisibleProjectIdAsync(userId, GetString(args, "project_keyword"));
        if (projectId.HasValue && !await CanEditProjectAsync(projectId.Value, userId))
            return Fail("Bạn chỉ có quyền Viewer trong dự án này nên không thể tạo nhiệm vụ.");

        int? assigneeId = await ResolveAssigneeAsync(projectId, userId, GetString(args, "assignee_keyword"));
        int? categoryId = await FindTaskCategoryIdAsync(userId, GetString(args, "category_keyword"));

        var desc = GetString(args, "description")?.Trim();
        if (desc?.Length > 2000) desc = desc[..2000];

        var task = new TaskEntity
        {
            UserId = userId,
            AssignedTo = assigneeId,
            Title = title,
            Description = string.IsNullOrWhiteSpace(desc) ? null : desc,
            Priority = priority,
            Status = status,
            Deadline = deadline,
            EstimatedMinutes = est,
            CourseId = courseId,
            ProjectId = projectId,
            CategoryId = categoryId,
            CompletedAt = status == "done" ? DateTime.Now : null,
            CreatedAt = DateTime.Now
        };

        _context.Tasks.Add(task);
        await _context.SaveChangesAsync();
        if (projectId.HasValue) await SyncProjectProgressAsync(projectId.Value);

        return Ok(new
        {
            taskId = task.Id,
            title = task.Title,
            priority = task.Priority,
            status = task.Status,
            projectId = task.ProjectId,
            deadline = task.Deadline?.ToString("dd/MM/yyyy HH:mm"),
            url = projectId.HasValue ? $"/Project/Details/{projectId.Value}" : "/Task"
        });
    }

    private async Task<object> UpdateTaskAsync(int userId, JsonElement args)
    {
        var task = await ResolveTaskAsync(userId, args);
        if (task == null) return Fail("Không tìm thấy công việc phù hợp để chỉnh sửa.");
        if (task.ProjectId.HasValue && !await CanEditProjectAsync(task.ProjectId.Value, userId))
            return Fail("Bạn không có quyền chỉnh sửa công việc thuộc dự án này.");

        var newTitle = GetString(args, "new_title")?.Trim();
        if (newTitle != null)
        {
            if (newTitle.Length is < 1 or > 200) return Fail("Tiêu đề công việc phải từ 1 đến 200 ký tự.");
            task.Title = newTitle;
        }

        var desc = GetString(args, "description")?.Trim();
        if (desc != null)
            task.Description = desc.Length > 2000 ? desc[..2000] : (desc.Length == 0 ? null : desc);

        var priority = GetString(args, "priority")?.Trim().ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(priority))
        {
            if (priority is not ("urgent" or "high" or "medium" or "low")) return Fail("Độ ưu tiên không hợp lệ.");
            task.Priority = priority;
        }

        var status = GetString(args, "status")?.Trim().ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (status is not ("todo" or "in_progress" or "review" or "done")) return Fail("Trạng thái task không hợp lệ.");
            task.Status = status;
            task.CompletedAt = status == "done" ? task.CompletedAt ?? DateTime.Now : null;
        }

        var deadlineRaw = GetString(args, "deadline");
        if (!string.IsNullOrWhiteSpace(deadlineRaw))
        {
            if (!TryParseDateTime(deadlineRaw, out var parsed))
                return Fail("Định dạng hạn chót không hợp lệ.");
            task.Deadline = parsed;
        }

        var estMins = GetInt(args, "estimated_minutes");
        if (estMins.HasValue && estMins.Value > 0)
            task.EstimatedMinutes = Math.Clamp(estMins.Value, 1, 10000);

        var catKw = GetString(args, "category_keyword")?.Trim();
        if (!string.IsNullOrWhiteSpace(catKw))
        {
            var cats = await _context.TaskCategories.AsNoTracking()
                .Where(c => c.UserId == userId)
                .ToListAsync();
            var matchedCat = cats.FirstOrDefault(c => c.Name.Contains(catKw, StringComparison.OrdinalIgnoreCase));
            if (matchedCat != null) task.CategoryId = matchedCat.Id;
        }

        var assigneeKw = GetString(args, "assignee_keyword");
        if (!string.IsNullOrWhiteSpace(assigneeKw) && task.ProjectId.HasValue)
        {
            var resolved = await ResolveAssigneeAsync(task.ProjectId, userId, assigneeKw);
            if (!resolved.HasValue) return Fail($"Không tìm thấy thành viên '{assigneeKw}' có quyền nhận việc trong dự án.");
            task.AssignedTo = resolved;
        }

        task.UpdatedAt = DateTime.Now;
        await _context.SaveChangesAsync();
        if (task.ProjectId.HasValue) await SyncProjectProgressAsync(task.ProjectId.Value);
        if (task.Status == "done") await _achievements.EvaluateAsync(userId);

        return Ok(new
        {
            taskId = task.Id,
            title = task.Title,
            status = task.Status,
            priority = task.Priority,
            deadline = task.Deadline?.ToString("dd/MM/yyyy HH:mm"),
            url = task.ProjectId.HasValue ? $"/Project/Details/{task.ProjectId.Value}" : "/Task"
        });
    }

    private async Task<object> AddSubtaskAsync(int userId, JsonElement args)
    {
        var parentId = GetInt(args, "parent_task_id");
        var parentKw = GetString(args, "parent_title_keyword")?.Trim();
        TaskEntity? parent = null;
        if (parentId.HasValue && parentId.Value > 0)
            parent = await FindAccessibleTaskByIdAsync(userId, parentId.Value);
        else if (!string.IsNullOrWhiteSpace(parentKw))
            parent = await FindAccessibleTaskByKeywordAsync(userId, parentKw);

        if (parent == null) return Fail("Không tìm thấy công việc cha để thêm việc con.");
        if (parent.ProjectId.HasValue && !await CanEditProjectAsync(parent.ProjectId.Value, userId))
            return Fail("Bạn không có quyền thêm việc con trong dự án này.");

        var title = (GetString(args, "title") ?? string.Empty).Trim();
        if (title.Length is < 1 or > 200) return Fail("Tên việc con phải từ 1 đến 200 ký tự.");

        var sub = new TaskEntity
        {
            UserId = userId,
            ProjectId = parent.ProjectId,
            ParentTaskId = parent.Id,
            CourseId = parent.CourseId,
            Title = title,
            Priority = parent.Priority,
            Status = "todo",
            CreatedAt = DateTime.Now
        };
        _context.Tasks.Add(sub);
        await _context.SaveChangesAsync();

        return Ok(new
        {
            subtaskId = sub.Id,
            parentTaskId = parent.Id,
            parentTitle = parent.Title,
            title = sub.Title,
            url = parent.ProjectId.HasValue ? $"/Project/Details/{parent.ProjectId.Value}" : "/Task"
        });
    }

    private async Task<object> CompleteTaskAsync(int userId, JsonElement args)
    {
        var task = await ResolveTaskAsync(userId, args);
        if (task == null) return Fail("Không tìm thấy công việc phù hợp để đánh dấu hoàn thành.");
        if (task.ProjectId.HasValue && !await CanEditProjectAsync(task.ProjectId.Value, userId))
            return Fail("Bạn không có quyền cập nhật nhiệm vụ trong dự án này.");

        task.Status = "done";
        task.CompletedAt ??= DateTime.Now;
        task.UpdatedAt = DateTime.Now;
        await _context.SaveChangesAsync();
        if (task.ProjectId.HasValue) await SyncProjectProgressAsync(task.ProjectId.Value);
        await _achievements.EvaluateAsync(userId);

        return Ok(new
        {
            taskId = task.Id,
            title = task.Title,
            status = task.Status,
            url = task.ProjectId.HasValue ? $"/Project/Details/{task.ProjectId.Value}" : "/Task"
        });
    }

    private async Task<object> AddTaskCommentAsync(int userId, JsonElement args)
    {
        var task = await ResolveTaskAsync(userId, args);
        if (task == null) return Fail("Không tìm thấy công việc để thêm bình luận.");
        var content = (GetString(args, "content") ?? string.Empty).Trim();
        if (content.Length is < 1 or > 1000) return Fail("Nội dung bình luận phải từ 1 đến 1000 ký tự.");

        var comment = new TaskComment
        {
            TaskId = task.Id,
            UserId = userId,
            Content = content,
            CreatedAt = DateTime.Now
        };
        _context.TaskComments.Add(comment);
        await _context.SaveChangesAsync();

        return Ok(new
        {
            commentId = comment.Id,
            taskId = task.Id,
            taskTitle = task.Title,
            url = task.ProjectId.HasValue ? $"/Project/Details/{task.ProjectId.Value}" : "/Task"
        });
    }

    private async Task<TaskEntity?> ResolveTaskAsync(int userId, JsonElement args)
    {
        var taskId = GetInt(args, "task_id");
        if (taskId.HasValue && taskId.Value > 0)
            return await FindAccessibleTaskByIdAsync(userId, taskId.Value);
        var keyword = GetString(args, "title_keyword")?.Trim();
        return string.IsNullOrWhiteSpace(keyword) ? null : await FindAccessibleTaskByKeywordAsync(userId, keyword);
    }

    private async Task<TaskEntity?> FindAccessibleTaskByIdAsync(int userId, int taskId)
    {
        return await _context.Tasks.FirstOrDefaultAsync(t =>
            t.Id == taskId &&
            (t.UserId == userId || t.AssignedTo == userId ||
             (t.ProjectId.HasValue && (_context.Projects.Any(p => p.Id == t.ProjectId && p.CreatedBy == userId) ||
                                       _context.ProjectMembers.Any(m => m.ProjectId == t.ProjectId && m.UserId == userId)))));
    }

    private async Task<TaskEntity?> FindAccessibleTaskByKeywordAsync(int userId, string keyword)
    {
        var list = await _context.Tasks
            .Where(t => t.UserId == userId || t.AssignedTo == userId ||
                        (t.ProjectId.HasValue && (_context.Projects.Any(p => p.Id == t.ProjectId && p.CreatedBy == userId) ||
                                                  _context.ProjectMembers.Any(m => m.ProjectId == t.ProjectId && m.UserId == userId))))
            .OrderBy(t => t.Status == "done")
            .ThenByDescending(t => t.Id)
            .ToListAsync();
        return list.FirstOrDefault(t => t.Title.Contains(keyword, StringComparison.OrdinalIgnoreCase));
    }

    private async Task<int?> ResolveAssigneeAsync(int? projectId, int actorId, string? keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword) || !projectId.HasValue) return null;
        if (!await IsProjectManagerAsync(projectId.Value, actorId)) return null;

        var k = keyword.Trim();
        var project = await _context.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == projectId.Value);
        var candidateIds = await (from m in _context.ProjectMembers.AsNoTracking()
                                  join r in _context.ProjectRoles.AsNoTracking() on m.ProjectRoleId equals r.Id
                                  where m.ProjectId == projectId.Value && (r.Name.ToLower() == "manager" || r.Name.ToLower() == "member")
                                  select m.UserId).ToListAsync();
        if (project != null) candidateIds.Add(project.CreatedBy);

        var users = await _context.Users.AsNoTracking()
            .Where(u => candidateIds.Contains(u.Id))
            .ToListAsync();
        return users.FirstOrDefault(u =>
            u.Email.Equals(k, StringComparison.OrdinalIgnoreCase) ||
            u.FullName.Contains(k, StringComparison.OrdinalIgnoreCase))?.Id;
    }

    private async System.Threading.Tasks.Task SyncProjectProgressAsync(int projectId)
    {
        var project = await _context.Projects.FirstOrDefaultAsync(p => p.Id == projectId);
        if (project == null) return;
        var topTasks = await _context.Tasks.AsNoTracking()
            .Where(t => t.ProjectId == projectId && !t.ParentTaskId.HasValue)
            .Select(t => t.Status).ToListAsync();
        var milestones = await _context.ProjectMilestones.AsNoTracking()
            .Where(m => m.ProjectId == projectId)
            .Select(m => m.IsCompleted).ToListAsync();
        project.ProgressPercent = ComputeProjectProgress(
            topTasks.Count, topTasks.Count(s => s == "done"),
            milestones.Count, milestones.Count(x => x),
            project.Status);
        project.UpdatedAt = DateTime.Now;
        await _context.SaveChangesAsync();
    }

    private static int ComputeProjectProgress(int totalTasks, int doneTasks, int totalMilestones, int doneMilestones, string? status)
    {
        if (totalTasks > 0 && totalMilestones > 0)
            return (int)Math.Round(((doneTasks * 100.0 / totalTasks) + (doneMilestones * 100.0 / totalMilestones)) / 2.0);
        if (totalTasks > 0) return (int)Math.Round(doneTasks * 100.0 / totalTasks);
        if (totalMilestones > 0) return (int)Math.Round(doneMilestones * 100.0 / totalMilestones);
        return string.Equals(status, "completed", StringComparison.OrdinalIgnoreCase) ? 100 : 0;
    }

    private async Task<object> DeleteTaskAsync(int userId, JsonElement args)
    {
        var task = await ResolveTaskAsync(userId, args);
        if (task == null) return Fail("Không tìm thấy công việc cần xóa.");
        if (task.ProjectId.HasValue && !await CanEditProjectAsync(task.ProjectId.Value, userId))
            return Fail("Bạn không có quyền xóa công việc thuộc dự án này.");

        var subtasks = await _context.Tasks.Where(t => t.ParentTaskId == task.Id).ToListAsync();
        var allIds = subtasks.Select(s => s.Id).Append(task.Id).ToList();
        var comments = await _context.TaskComments.Where(c => allIds.Contains(c.TaskId)).ToListAsync();
        if (comments.Count > 0) _context.TaskComments.RemoveRange(comments);
        if (subtasks.Count > 0) _context.Tasks.RemoveRange(subtasks);
        _context.Tasks.Remove(task);
        await _context.SaveChangesAsync();
        if (task.ProjectId.HasValue) await SyncProjectProgressAsync(task.ProjectId.Value);

        return Ok(new { deleted = true, taskId = task.Id, title = task.Title, url = "/Task" });
    }

    private async Task<object> CreateTaskCategoryAsync(int userId, JsonElement args)
    {
        var name = (GetString(args, "name") ?? string.Empty).Trim();
        if (name.Length is < 1 or > 50) return Fail("Tên danh mục phải từ 1 đến 50 ký tự.");
        var rawColor = GetString(args, "color")?.Trim();
        var color = rawColor is { Length: 7 } c && c[0] == '#' && c.Skip(1).All(Uri.IsHexDigit) ? c : "#8B9CF6";
        var desc = GetString(args, "description")?.Trim();

        var cat = new TaskCategory
        {
            UserId = userId,
            Name = name,
            Color = color,
            Description = string.IsNullOrWhiteSpace(desc) ? null : desc
        };
        _context.TaskCategories.Add(cat);
        await _context.SaveChangesAsync();
        return Ok(new { categoryId = cat.Id, name = cat.Name, color = cat.Color, url = "/Task/Category" });
    }

    private async Task<TaskCategory?> ResolveTaskCategoryAsync(int userId, JsonElement args)
    {
        var cid = GetInt(args, "category_id");
        if (cid.HasValue && cid.Value > 0)
            return await _context.TaskCategories.FirstOrDefaultAsync(c => c.Id == cid.Value && c.UserId == userId);

        var kw = GetString(args, "name_keyword")?.Trim();
        if (string.IsNullOrWhiteSpace(kw)) return null;
        var list = await _context.TaskCategories.Where(c => c.UserId == userId).ToListAsync();
        return list.FirstOrDefault(c => c.Name.Contains(kw, StringComparison.OrdinalIgnoreCase));
    }

    private async Task<object> UpdateTaskCategoryAsync(int userId, JsonElement args)
    {
        var cat = await ResolveTaskCategoryAsync(userId, args);
        if (cat == null) return Fail("Không tìm thấy danh mục công việc.");
        var newName = GetString(args, "new_name")?.Trim();
        if (newName != null)
        {
            if (newName.Length is < 1 or > 50) return Fail("Tên danh mục phải từ 1 đến 50 ký tự.");
            cat.Name = newName;
        }
        var rawColor = GetString(args, "color")?.Trim();
        if (rawColor is { Length: 7 } c && c[0] == '#' && c.Skip(1).All(Uri.IsHexDigit)) cat.Color = c;
        var desc = GetString(args, "description")?.Trim();
        if (desc != null) cat.Description = desc.Length == 0 ? null : desc;

        await _context.SaveChangesAsync();
        return Ok(new { categoryId = cat.Id, name = cat.Name, color = cat.Color, url = "/Task/Category" });
    }

    private async Task<object> DeleteTaskCategoryAsync(int userId, JsonElement args)
    {
        var cat = await ResolveTaskCategoryAsync(userId, args);
        if (cat == null) return Fail("Không tìm thấy danh mục công việc.");

        var tasks = await _context.Tasks.Where(t => t.CategoryId == cat.Id && t.UserId == userId).ToListAsync();
        foreach (var t in tasks) t.CategoryId = null;
        _context.TaskCategories.Remove(cat);
        await _context.SaveChangesAsync();
        return Ok(new { deleted = true, categoryId = cat.Id, name = cat.Name, url = "/Task/Category" });
    }

    private async Task<object> DeleteProjectAsync(int userId, JsonElement args)
    {
        var project = await ResolveProjectAsync(userId, args);
        if (project == null) return Fail("Không tìm thấy dự án.");
        if (project.CreatedBy != userId) return Fail("Chỉ người tạo dự án mới có quyền xóa dự án.");

        var tasks = await _context.Tasks.Where(t => t.ProjectId == project.Id).ToListAsync();
        var taskIds = tasks.Select(t => t.Id).ToList();
        var comments = await _context.TaskComments.Where(c => taskIds.Contains(c.TaskId)).ToListAsync();
        var milestones = await _context.ProjectMilestones.Where(m => m.ProjectId == project.Id).ToListAsync();
        var members = await _context.ProjectMembers.Where(m => m.ProjectId == project.Id).ToListAsync();
        var invites = await _context.ProjectInvitations.Where(i => i.ProjectId == project.Id).ToListAsync();

        if (comments.Count > 0) _context.TaskComments.RemoveRange(comments);
        if (tasks.Count > 0) _context.Tasks.RemoveRange(tasks);
        if (milestones.Count > 0) _context.ProjectMilestones.RemoveRange(milestones);
        if (members.Count > 0) _context.ProjectMembers.RemoveRange(members);
        if (invites.Count > 0) _context.ProjectInvitations.RemoveRange(invites);
        _context.Projects.Remove(project);
        await _context.SaveChangesAsync();
        return Ok(new { deleted = true, projectId = project.Id, name = project.Name, url = "/Project" });
    }

    private async Task<object> UpdateProjectMilestoneAsync(int userId, JsonElement args)
    {
        var project = await ResolveProjectAsync(userId, args);
        if (project == null) return Fail("Không tìm thấy dự án.");
        if (!await IsProjectManagerAsync(project.Id, userId)) return Fail("Chỉ Manager hoặc chủ dự án mới sửa được cột mốc.");

        var mid = GetInt(args, "milestone_id");
        var kw = GetString(args, "title_keyword")?.Trim();
        var list = await _context.ProjectMilestones.Where(m => m.ProjectId == project.Id).ToListAsync();
        var ms = mid.HasValue && mid.Value > 0
            ? list.FirstOrDefault(m => m.Id == mid.Value)
            : !string.IsNullOrWhiteSpace(kw) ? list.FirstOrDefault(m => m.Title.Contains(kw, StringComparison.OrdinalIgnoreCase)) : null;
        if (ms == null) return Fail("Không tìm thấy cột mốc cần sửa.");

        var newTitle = GetString(args, "new_title")?.Trim();
        if (newTitle != null)
        {
            if (newTitle.Length is < 1 or > 150) return Fail("Tên cột mốc phải từ 1 đến 150 ký tự.");
            ms.Title = newTitle;
        }
        var dueRaw = GetString(args, "due_date");
        if (!string.IsNullOrWhiteSpace(dueRaw))
        {
            if (!TryParseDate(dueRaw, out var d)) return Fail("Ngày hạn cột mốc không hợp lệ.");
            ms.DueDate = d;
        }
        await _context.SaveChangesAsync();
        return Ok(new { milestoneId = ms.Id, title = ms.Title, dueDate = ms.DueDate?.ToString("dd/MM/yyyy"), url = $"/Project/Details/{project.Id}" });
    }

    private async Task<object> DeleteProjectMilestoneAsync(int userId, JsonElement args)
    {
        var project = await ResolveProjectAsync(userId, args);
        if (project == null) return Fail("Không tìm thấy dự án.");
        if (!await IsProjectManagerAsync(project.Id, userId)) return Fail("Chỉ Manager hoặc chủ dự án mới xóa được cột mốc.");

        var mid = GetInt(args, "milestone_id");
        var kw = GetString(args, "title_keyword")?.Trim();
        var list = await _context.ProjectMilestones.Where(m => m.ProjectId == project.Id).ToListAsync();
        var ms = mid.HasValue && mid.Value > 0
            ? list.FirstOrDefault(m => m.Id == mid.Value)
            : !string.IsNullOrWhiteSpace(kw) ? list.FirstOrDefault(m => m.Title.Contains(kw, StringComparison.OrdinalIgnoreCase)) : null;
        if (ms == null) return Fail("Không tìm thấy cột mốc cần xóa.");

        _context.ProjectMilestones.Remove(ms);
        await _context.SaveChangesAsync();
        await SyncProjectProgressAsync(project.Id);
        return Ok(new { deleted = true, milestoneId = ms.Id, title = ms.Title, url = $"/Project/Details/{project.Id}" });
    }

    private async Task<object> RemoveProjectMemberAsync(int userId, JsonElement args)
    {
        var project = await ResolveProjectAsync(userId, args);
        if (project == null) return Fail("Không tìm thấy dự án.");
        if (!await IsProjectManagerAsync(project.Id, userId)) return Fail("Chỉ Manager hoặc chủ dự án mới xóa được thành viên.");

        var kw = (GetString(args, "member_keyword") ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(kw)) return Fail("Vui lòng nêu tên hoặc email thành viên cần xóa.");

        var members = await _context.ProjectMembers.Where(m => m.ProjectId == project.Id).ToListAsync();
        var uids = members.Select(m => m.UserId).ToList();
        var users = await _context.Users.AsNoTracking().Where(u => uids.Contains(u.Id)).ToListAsync();
        var targetUser = users.FirstOrDefault(u => u.Email.Equals(kw, StringComparison.OrdinalIgnoreCase)
            || u.FullName.Contains(kw, StringComparison.OrdinalIgnoreCase));
        if (targetUser == null) return Fail($"Không tìm thấy thành viên '{kw}' trong dự án.");
        if (targetUser.Id == project.CreatedBy) return Fail("Không thể xóa người tạo dự án.");

        var mem = members.First(m => m.UserId == targetUser.Id);
        _context.ProjectMembers.Remove(mem);
        await _context.SaveChangesAsync();
        return Ok(new { removed = true, memberName = targetUser.FullName, project = project.Name, url = $"/Project/Details/{project.Id}" });
    }
}
