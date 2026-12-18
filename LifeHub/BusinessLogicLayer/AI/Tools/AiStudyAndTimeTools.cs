using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using LifeHub.Models.StudyManagement;
using LifeHub.Models.TimeManagement;
using Microsoft.EntityFrameworkCore;

namespace LifeHub.BusinessLogicLayer.AI;

public sealed partial class AiAssistantToolService
{
    private IEnumerable<AiToolDeclaration> GetStudyAndTimeToolDeclarations() => new AiToolDeclaration[]
    {
        new(
            "create_semester",
            "Tạo học kỳ mới trong phân hệ Học tập.",
            new
            {
                type = "object",
                properties = new
                {
                    name = new { type = "string", description = "Tên học kỳ (VD: HK1 2026-2027)." },
                    start_date = new { type = "string", description = "Ngày bắt đầu yyyy-MM-dd." },
                    end_date = new { type = "string", description = "Ngày kết thúc yyyy-MM-dd." },
                    set_current = new { type = "boolean", description = "Đặt làm học kỳ hiện tại." }
                },
                required = new[] { "name", "start_date", "end_date" }
            }),

        new(
            "create_course",
            "Tạo một môn học mới trong phân hệ Học tập.",
            new
            {
                type = "object",
                properties = new
                {
                    course_code = new { type = "string", description = "Mã môn học (VD: IT3080, CS101)." },
                    course_name = new { type = "string", description = "Tên môn học (VD: Cơ sở dữ liệu)." },
                    credits = new { type = "integer", description = "Số tín chỉ (1-10, mặc định: 3)." },
                    instructor = new { type = "string", description = "Tên giảng viên." },
                    room = new { type = "string", description = "Phòng học mặc định." },
                    target_score = new { type = "number", description = "Điểm mục tiêu hệ 10 (mặc định: 8.5)." },
                    semester_keyword = new { type = "string", description = "Tên học kỳ gắn vào (bỏ trống sẽ gắn học kỳ hiện tại nếu có)." }
                },
                required = new[] { "course_code", "course_name" }
            }),

        new(
            "create_course_schedule",
            "Thêm một buổi học hàng tuần vào Thời khóa biểu của môn học đang có.",
            new
            {
                type = "object",
                properties = new
                {
                    course_keyword = new { type = "string", description = "Mã môn hoặc tên môn học." },
                    day_of_week = new { type = "integer", description = "Thứ trong tuần: 0=Chủ nhật, 1=Thứ Hai .. 6=Thứ Bảy." },
                    start_time = new { type = "string", description = "Giờ bắt đầu HH:mm." },
                    end_time = new { type = "string", description = "Giờ kết thúc HH:mm." },
                    room_or_link = new { type = "string", description = "Phòng học hoặc link học online." }
                },
                required = new[] { "course_keyword", "day_of_week", "start_time", "end_time" }
            }),

        new(
            "create_assignment",
            "Thêm bài tập, đồ án hoặc lịch thi mới cho một môn học.",
            new
            {
                type = "object",
                properties = new
                {
                    course_keyword = new { type = "string", description = "Mã môn hoặc tên môn học." },
                    title = new { type = "string", description = "Tên bài tập hoặc kỳ thi." },
                    assignment_type = new { type = "string", @enum = new[] { "assignment", "quiz", "project", "midterm", "final" }, description = "Loại bài (mặc định: assignment)." },
                    due_datetime = new { type = "string", description = "Hạn nộp hoặc ngày thi yyyy-MM-ddTHH:mm." },
                    weight_percent = new { type = "integer", description = "Trọng số điểm (%) từ 0 đến 100 (mặc định: 10)." },
                    max_score = new { type = "number", description = "Thang điểm tối đa (mặc định: 10)." },
                    duration_minutes = new { type = "integer", description = "Thời lượng thi (phút)." },
                    location = new { type = "string", description = "Phòng thi hoặc địa điểm." }
                },
                required = new[] { "course_keyword", "title", "due_datetime" }
            }),

        new(
            "mark_assignment_submitted",
            "Đánh dấu một bài tập là đã nộp (hoặc hoàn tác về chưa nộp).",
            new
            {
                type = "object",
                properties = new
                {
                    assignment_id = new { type = "integer", description = "ID bài tập." },
                    title_keyword = new { type = "string", description = "Tên bài tập nếu chưa biết ID." },
                    is_submitted = new { type = "boolean", description = "True = đã nộp (mặc định), False = chưa nộp." }
                }
            }),

        new(
            "record_assignment_score",
            "Nhập hoặc cập nhật điểm số cho một bài tập/kỳ thi (tự đánh dấu đã nộp).",
            new
            {
                type = "object",
                properties = new
                {
                    assignment_id = new { type = "integer", description = "ID bài tập." },
                    title_keyword = new { type = "string", description = "Tên bài tập/kỳ thi nếu chưa biết ID." },
                    score = new { type = "number", description = "Điểm đạt được." }
                },
                required = new[] { "score" }
            }),

        new(
            "get_study_summary",
            "Xem tổng hợp điểm số các môn học, trọng số đã chấm, điểm mục tiêu và GPA hiện tại.",
            new
            {
                type = "object",
                properties = new
                {
                    course_keyword = new { type = "string", description = "Lọc riêng một môn (tùy chọn)." }
                }
            }),

        new(
            "create_event",
            "Tạo sự kiện / lịch trình / lịch hẹn mới trong mục Thời gian.",
            new
            {
                type = "object",
                properties = new
                {
                    title = new { type = "string", description = "Tên sự kiện/lịch trình (tối đa 200 ký tự)." },
                    start_datetime = new { type = "string", description = "Thời điểm bắt đầu yyyy-MM-ddTHH:mm (hoặc yyyy-MM-dd nếu cả ngày)." },
                    end_date = new { type = "string", description = "Ngày kết thúc yyyy-MM-dd nếu nhiều ngày." },
                    end_time = new { type = "string", description = "Giờ kết thúc HH:mm cùng ngày." },
                    is_all_day = new { type = "boolean", description = "True nếu cả ngày." },
                    event_type = new { type = "string", @enum = new[] { "meeting", "study", "work", "project", "life", "personal", "other" }, description = "Loại lịch trình." },
                    location = new { type = "string", description = "Địa điểm/link." },
                    description = new { type = "string", description = "Ghi chú bổ sung (KHÔNG ghi giờ, địa điểm hay nhắc nhở vào đây)." },
                    recurrence = new { type = "string", @enum = new[] { "none", "daily", "weekly", "monthly" }, description = "Chu kỳ lặp." },
                    reminder_minutes = new { type = "integer", description = "Số phút nhắc trước giờ bắt đầu (VD: 5, 15, 30, 60; 0 = không nhắc)." },
                    color = new { type = "string", description = "Mã màu hiển thị #RRGGBB (tùy chọn)." }
                },
                required = new[] { "title", "start_datetime" }
            }),

        new(
            "update_event",
            "Chỉnh sửa lịch trình/sự kiện hiện có (tên, ngày giờ, loại, lặp lại, nhắc nhở, màu sắc, địa điểm hoặc ghi chú).",
            new
            {
                type = "object",
                properties = new
                {
                    event_id = new { type = "integer", description = "ID sự kiện." },
                    title_keyword = new { type = "string", description = "Từ khóa tên sự kiện nếu chưa biết ID." },
                    new_title = new { type = "string", description = "Tên mới." },
                    start_datetime = new { type = "string", description = "Thời điểm bắt đầu mới yyyy-MM-ddTHH:mm." },
                    end_date = new { type = "string", description = "Ngày kết thúc mới yyyy-MM-dd." },
                    end_time = new { type = "string", description = "Giờ kết thúc mới HH:mm." },
                    is_all_day = new { type = "boolean", description = "True nếu cả ngày." },
                    event_type = new { type = "string", @enum = new[] { "meeting", "study", "work", "project", "life", "personal", "other" }, description = "Loại lịch trình mới." },
                    recurrence = new { type = "string", @enum = new[] { "none", "daily", "weekly", "monthly" }, description = "Chu kỳ lặp mới." },
                    reminder_minutes = new { type = "integer", description = "Số phút nhắc trước mới (0 = tắt nhắc nhở)." },
                    color = new { type = "string", description = "Mã màu mới #RRGGBB." },
                    location = new { type = "string", description = "Địa điểm mới." },
                    description = new { type = "string", description = "Ghi chú mới." }
                }
            })
    };

    private async Task<object> CreateSemesterAsync(int userId, JsonElement args)
    {
        var name = (GetString(args, "name") ?? string.Empty).Trim();
        if (name.Length is < 1 or > 100) return Fail("Tên học kỳ phải từ 1 đến 100 ký tự.");
        if (!TryParseDate(GetString(args, "start_date"), out var start) ||
            !TryParseDate(GetString(args, "end_date"), out var end) ||
            end < start)
        {
            return Fail("Khoảng ngày học kỳ không hợp lệ (ngày kết thúc phải >= ngày bắt đầu).");
        }

        var hasCurrent = await _context.Semesters.AnyAsync(s => s.UserId == userId && s.IsCurrent);
        var setCurrent = GetBool(args, "set_current") ?? !hasCurrent;
        if (setCurrent && hasCurrent)
        {
            var prev = await _context.Semesters.Where(s => s.UserId == userId && s.IsCurrent).ToListAsync();
            foreach (var p in prev) p.IsCurrent = false;
        }

        var sem = new Semester
        {
            UserId = userId,
            Name = name,
            StartDate = start,
            EndDate = end,
            IsCurrent = setCurrent
        };
        _context.Semesters.Add(sem);
        await _context.SaveChangesAsync();

        return Ok(new
        {
            semesterId = sem.Id,
            name = sem.Name,
            isCurrent = sem.IsCurrent,
            url = "/Study/Semesters"
        });
    }

    private async Task<object> CreateCourseAsync(int userId, JsonElement args)
    {
        var code = (GetString(args, "course_code") ?? string.Empty).Trim().ToUpperInvariant();
        var name = (GetString(args, "course_name") ?? string.Empty).Trim();
        if (code.Length is < 1 or > 30 || name.Length is < 1 or > 200)
            return Fail("Mã môn hoặc tên môn học không hợp lệ.");

        if (await _context.Courses.AnyAsync(c => c.UserId == userId && c.CourseCode == code))
            return Fail($"Mã môn học '{code}' đã tồn tại trong danh sách của bạn.");

        var credits = Math.Clamp(GetInt(args, "credits") ?? 3, 1, 10);
        var targetScore = Math.Clamp(GetDecimal(args, "target_score") ?? 8.5m, 0m, 10m);

        int? semesterId = null;
        var semKw = GetString(args, "semester_keyword")?.Trim();
        var sems = await _context.Semesters.AsNoTracking().Where(s => s.UserId == userId).ToListAsync();
        if (!string.IsNullOrWhiteSpace(semKw))
            semesterId = sems.FirstOrDefault(s => s.Name.Contains(semKw, StringComparison.OrdinalIgnoreCase))?.Id;
        else
            semesterId = sems.FirstOrDefault(s => s.IsCurrent)?.Id;

        var course = new Course
        {
            UserId = userId,
            SemesterId = semesterId,
            CourseCode = code,
            CourseName = name,
            Credits = credits,
            InstructorName = GetString(args, "instructor")?.Trim(),
            RoomLocation = GetString(args, "room")?.Trim(),
            Color = "#2563eb",
            TargetScore = targetScore,
            Status = "active",
            CreatedAt = DateTime.Now
        };
        _context.Courses.Add(course);
        await _context.SaveChangesAsync();

        return Ok(new
        {
            courseId = course.Id,
            code = course.CourseCode,
            name = course.CourseName,
            credits,
            targetScore,
            url = "/Study/Courses"
        });
    }

    private async Task<object> CreateCourseScheduleAsync(int userId, JsonElement args)
    {
        var courseId = await FindCourseIdAsync(userId, GetString(args, "course_keyword"));
        if (!courseId.HasValue)
            return Fail("Không tìm thấy môn học phù hợp. Bạn có thể bảo mình tạo môn học trước rồi thêm lịch học.");

        var day = GetInt(args, "day_of_week");
        if (!day.HasValue || day.Value < 0 || day.Value > 6)
            return Fail("Thứ trong tuần phải từ 0 (Chủ nhật) đến 6 (Thứ Bảy).");

        if (!TryParseTime(GetString(args, "start_time"), out var startT) ||
            !TryParseTime(GetString(args, "end_time"), out var endT) ||
            endT <= startT)
        {
            return Fail("Giờ học không hợp lệ (giờ kết thúc phải sau giờ bắt đầu).");
        }

        var startSpan = startT.ToTimeSpan();
        var endSpan = endT.ToTimeSpan();
        var hasConflict = await _context.CourseSchedules.AnyAsync(s =>
            s.DayOfWeek == day.Value &&
            s.StartTime < endSpan &&
            startSpan < s.EndTime &&
            _context.Courses.Any(c => c.Id == s.CourseId && c.UserId == userId));
        if (hasConflict)
            return Fail("Buổi học bị trùng giờ với một môn khác trong thời khóa biểu.");

        var room = GetString(args, "room_or_link")?.Trim();
        if (room?.Length > 150) room = room[..150];

        var slot = new CourseSchedule
        {
            CourseId = courseId.Value,
            DayOfWeek = day.Value,
            StartTime = startSpan,
            EndTime = endSpan,
            RoomOrLink = string.IsNullOrWhiteSpace(room) ? null : room
        };
        _context.CourseSchedules.Add(slot);
        await _context.SaveChangesAsync();

        return Ok(new
        {
            scheduleId = slot.Id,
            dayOfWeek = day.Value,
            start = startT.ToString("HH:mm"),
            end = endT.ToString("HH:mm"),
            room = slot.RoomOrLink,
            url = "/Study/Schedule"
        });
    }

    private async Task<object> CreateAssignmentAsync(int userId, JsonElement args)
    {
        var courseId = await FindCourseIdAsync(userId, GetString(args, "course_keyword"));
        if (!courseId.HasValue)
            return Fail("Không tìm thấy môn học phù hợp trong mục Học tập.");

        var title = (GetString(args, "title") ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(title) || title.Length > 200)
            return Fail("Tên bài tập/kỳ thi phải từ 1 đến 200 ký tự.");

        if (!TryParseDateTime(GetString(args, "due_datetime"), out var dueDate))
            return Fail("Hạn nộp hoặc ngày thi không hợp lệ (cần yyyy-MM-ddTHH:mm).");

        var kind = (GetString(args, "assignment_type") ?? "assignment").Trim().ToLowerInvariant();
        if (kind is not ("assignment" or "quiz" or "project" or "midterm" or "final")) kind = "assignment";

        var weight = GetInt(args, "weight_percent") ?? 10;
        if (weight < 0 || weight > 100)
            return Fail("Trọng số điểm phải nằm trong khoảng 0 đến 100%.");

        var currentWeight = await _context.Assignments
            .Where(a => a.CourseId == courseId.Value)
            .SumAsync(a => (int?)a.WeightPercent) ?? 0;
        if (currentWeight + weight > 100)
            return Fail($"Tổng trọng số của môn này hiện là {currentWeight}%, thêm {weight}% sẽ vượt giới hạn 100%.");

        var maxScore = GetDecimal(args, "max_score") ?? 10m;
        if (maxScore <= 0) maxScore = 10m;

        var assignment = new Assignment
        {
            CourseId = courseId.Value,
            Title = title,
            AssignmentType = kind,
            DueDate = dueDate,
            WeightPercent = weight,
            MaxScore = maxScore,
            DurationMinutes = GetInt(args, "duration_minutes"),
            Location = GetString(args, "location")?.Trim()
        };
        _context.Assignments.Add(assignment);
        await _context.SaveChangesAsync();

        return Ok(new
        {
            assignmentId = assignment.Id,
            title = assignment.Title,
            type = assignment.AssignmentType,
            dueDate = assignment.DueDate.ToString("dd/MM/yyyy HH:mm"),
            url = "/Study/Assignments"
        });
    }

    private async Task<Assignment?> ResolveAssignmentAsync(int userId, JsonElement args)
    {
        var id = GetInt(args, "assignment_id");
        if (id.HasValue && id.Value > 0)
        {
            return await _context.Assignments.FirstOrDefaultAsync(a =>
                a.Id == id.Value && _context.Courses.Any(c => c.Id == a.CourseId && c.UserId == userId));
        }
        var kw = GetString(args, "title_keyword")?.Trim();
        if (string.IsNullOrWhiteSpace(kw)) return null;
        var list = await _context.Assignments
            .Where(a => _context.Courses.Any(c => c.Id == a.CourseId && c.UserId == userId))
            .OrderByDescending(a => a.Id)
            .ToListAsync();
        return list.FirstOrDefault(a => a.Title.Contains(kw, StringComparison.OrdinalIgnoreCase));
    }

    private async Task<object> MarkAssignmentSubmittedAsync(int userId, JsonElement args)
    {
        var assignment = await ResolveAssignmentAsync(userId, args);
        if (assignment == null) return Fail("Không tìm thấy bài tập cần cập nhật trạng thái nộp.");

        assignment.IsSubmitted = GetBool(args, "is_submitted") ?? true;
        await _context.SaveChangesAsync();

        return Ok(new
        {
            assignmentId = assignment.Id,
            title = assignment.Title,
            isSubmitted = assignment.IsSubmitted,
            url = "/Study/Assignments"
        });
    }

    private async Task<object> RecordAssignmentScoreAsync(int userId, JsonElement args)
    {
        var assignment = await ResolveAssignmentAsync(userId, args);
        if (assignment == null) return Fail("Không tìm thấy bài tập/kỳ thi cần nhập điểm.");

        var score = GetDecimal(args, "score");
        var max = assignment.MaxScore ?? 10m;
        if (!score.HasValue || score.Value < 0 || score.Value > max)
            return Fail($"Điểm số vượt quá thang điểm của bài này (0 đến {max:0.#}).");

        assignment.Score = score.Value;
        assignment.IsSubmitted = true;
        await _context.SaveChangesAsync();

        return Ok(new
        {
            assignmentId = assignment.Id,
            title = assignment.Title,
            score = assignment.Score,
            maxScore = max,
            url = "/Study/Grades"
        });
    }

    private async Task<object> GetStudySummaryAsync(int userId, JsonElement args)
    {
        var courseKw = GetString(args, "course_keyword")?.Trim();
        var courses = await _context.Courses.AsNoTracking().Where(c => c.UserId == userId).ToListAsync();
        if (!string.IsNullOrWhiteSpace(courseKw))
        {
            courses = courses.Where(c =>
                c.CourseCode.Contains(courseKw, StringComparison.OrdinalIgnoreCase) ||
                c.CourseName.Contains(courseKw, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        var ids = courses.Select(c => c.Id).ToArray();
        var assignments = ids.Length == 0
            ? new List<Assignment>()
            : await _context.Assignments.AsNoTracking().Where(a => ids.Contains(a.CourseId)).ToListAsync();

        var rows = courses.Select(c =>
        {
            var graded = assignments.Where(a => a.CourseId == c.Id && a.Score.HasValue).ToList();
            var gradedWeight = graded.Sum(a => a.WeightPercent);
            var remainingWeight = Math.Max(0, 100 - gradedWeight);
            decimal? currentAvg10 = gradedWeight > 0
                ? Math.Round(graded.Sum(a => (a.Score!.Value / (a.MaxScore ?? 10m) * 10m) * a.WeightPercent) / gradedWeight, 2)
                : c.FinalScore;
            return new
            {
                c.CourseCode,
                c.CourseName,
                c.Credits,
                c.Status,
                c.TargetScore,
                GradedWeightPercent = gradedWeight,
                RemainingWeightPercent = remainingWeight,
                CurrentScore10 = currentAvg10,
                PendingAssignments = assignments.Count(a => a.CourseId == c.Id && !a.IsSubmitted)
            };
        }).ToList();

        return Ok(new { courses = rows, url = "/Study/Grades" });
    }

    private async Task<object> CreateEventAsync(int userId, JsonElement args)
    {
        var title = (GetString(args, "title") ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(title) || title.Length > 200)
            return Fail("Tên lịch trình/sự kiện phải từ 1 đến 200 ký tự.");

        if (!TryParseDateTime(GetString(args, "start_datetime"), out var startDt))
            return Fail("Thời điểm bắt đầu sự kiện không hợp lệ (cần yyyy-MM-ddTHH:mm hoặc yyyy-MM-dd).");

        var endDate = DateOnly.FromDateTime(startDt);
        var endDateRaw = GetString(args, "end_date");
        if (!string.IsNullOrWhiteSpace(endDateRaw))
        {
            if (!TryParseDate(endDateRaw, out var parsedEnd) || parsedEnd < endDate)
                return Fail("Ngày kết thúc không hợp lệ hoặc nhỏ hơn ngày bắt đầu.");
            endDate = parsedEnd;
        }

        var isAllDay = GetBool(args, "is_all_day") ?? false;
        var endTimeStr = GetString(args, "end_time")?.Trim();
        var rawType = (GetString(args, "event_type") ?? "personal").Trim().ToLowerInvariant();
        var eventType = rawType is "meeting" or "study" or "work" or "project" or "life" or "personal" or "other"
            ? rawType : "personal";

        var rec = (GetString(args, "recurrence") ?? "none").Trim().ToLowerInvariant();
        string? recurrence = rec is "daily" or "weekly" or "monthly" ? rec : null;

        var location = GetString(args, "location")?.Trim();
        if (location?.Length > 150) location = location[..150];

        var desc = GetString(args, "description")?.Trim();
        if (!isAllDay && !string.IsNullOrWhiteSpace(endTimeStr) && TryParseTime(endTimeStr, out var endT))
        {
            var spanLabel = $"Khung giờ: {startDt:HH:mm} - {endT:HH\\:mm}";
            desc = string.IsNullOrWhiteSpace(desc) ? spanLabel : $"{spanLabel}. {desc}";
        }

        var remMinutes = Math.Clamp(GetInt(args, "reminder_minutes") ?? 0, 0, 10080);
        var rawColor = GetString(args, "color")?.Trim();
        var safeColor = rawColor is { Length: 7 } c && c[0] == '#' && c.Skip(1).All(Uri.IsHexDigit)
            ? c : "#0d9488";

        var ev = new Event
        {
            UserId = userId,
            Title = title,
            EventType = eventType,
            Color = safeColor,
            StartTime = isAllDay ? startDt.Date : startDt,
            EndTime = endDate,
            IsAllDay = isAllDay,
            RecurrenceRule = recurrence,
            Location = string.IsNullOrWhiteSpace(location) ? null : location,
            Description = string.IsNullOrWhiteSpace(desc) ? null : desc,
            CreatedAt = DateTime.Now
        };

        _context.Events.Add(ev);
        await _context.SaveChangesAsync();

        if (remMinutes > 0)
        {
            await UpsertEventReminderAsync(userId, ev, remMinutes);
            await _context.SaveChangesAsync();
        }

        return Ok(new
        {
            eventId = ev.Id,
            title = ev.Title,
            eventType = ev.EventType,
            start = ev.StartTime.ToString("dd/MM/yyyy HH:mm"),
            recurrence = ev.RecurrenceRule ?? "none",
            reminderMinutes = remMinutes,
            remindAt = remMinutes > 0 ? ev.StartTime.AddMinutes(-remMinutes).ToString("dd/MM/yyyy HH:mm") : null,
            location = ev.Location,
            url = "/Time/Events"
        });
    }

    private async Task<object> UpdateEventAsync(int userId, JsonElement args)
    {
        var evId = GetInt(args, "event_id");
        var kw = GetString(args, "title_keyword")?.Trim();
        Event? ev = null;
        if (evId.HasValue && evId.Value > 0)
            ev = await _context.Events.FirstOrDefaultAsync(e => e.Id == evId.Value && e.UserId == userId);
        else if (!string.IsNullOrWhiteSpace(kw))
        {
            var list = await _context.Events.Where(e => e.UserId == userId).OrderByDescending(e => e.StartTime).ToListAsync();
            ev = list.FirstOrDefault(e => e.Title.Contains(kw, StringComparison.OrdinalIgnoreCase));
        }

        if (ev == null) return Fail("Không tìm thấy sự kiện phù hợp để chỉnh sửa.");

        var newTitle = GetString(args, "new_title")?.Trim();
        if (newTitle != null)
        {
            if (newTitle.Length is < 1 or > 200) return Fail("Tên sự kiện phải từ 1 đến 200 ký tự.");
            ev.Title = newTitle;
        }

        var startRaw = GetString(args, "start_datetime");
        var startChanged = false;
        if (!string.IsNullOrWhiteSpace(startRaw))
        {
            if (!TryParseDateTime(startRaw, out var startDt))
                return Fail("Thời điểm bắt đầu mới không hợp lệ.");
            ev.StartTime = startDt;
            if (ev.EndTime < DateOnly.FromDateTime(startDt))
                ev.EndTime = DateOnly.FromDateTime(startDt);
            startChanged = true;
        }

        var endDateRaw = GetString(args, "end_date");
        if (!string.IsNullOrWhiteSpace(endDateRaw))
        {
            if (!TryParseDate(endDateRaw, out var parsedEnd) || parsedEnd < DateOnly.FromDateTime(ev.StartTime))
                return Fail("Ngày kết thúc mới không hợp lệ.");
            ev.EndTime = parsedEnd;
        }

        var isAllDay = GetBool(args, "is_all_day");
        if (isAllDay.HasValue) ev.IsAllDay = isAllDay.Value;

        var rawType = GetString(args, "event_type")?.Trim().ToLowerInvariant();
        if (rawType is "meeting" or "study" or "work" or "project" or "life" or "personal" or "other")
            ev.EventType = rawType;

        var rec = GetString(args, "recurrence")?.Trim().ToLowerInvariant();
        if (rec != null)
            ev.RecurrenceRule = rec is "daily" or "weekly" or "monthly" ? rec : null;

        var rawColor = GetString(args, "color")?.Trim();
        if (rawColor is { Length: 7 } c && c[0] == '#' && c.Skip(1).All(Uri.IsHexDigit))
            ev.Color = c;

        var location = GetString(args, "location")?.Trim();
        if (location != null) ev.Location = location.Length == 0 ? null : (location.Length > 150 ? location[..150] : location);

        var desc = GetString(args, "description")?.Trim();
        var endTimeStr = GetString(args, "end_time")?.Trim();
        if (desc != null)
        {
            if (!ev.IsAllDay && !string.IsNullOrWhiteSpace(endTimeStr) && TryParseTime(endTimeStr, out var endT))
            {
                var spanLabel = $"Khung giờ: {ev.StartTime:HH:mm} - {endT:HH\\:mm}";
                desc = desc.Length == 0 ? spanLabel : $"{spanLabel}. {desc}";
            }
            ev.Description = desc.Length == 0 ? null : desc;
        }

        var remMinutes = GetInt(args, "reminder_minutes");
        if (remMinutes.HasValue)
        {
            await UpsertEventReminderAsync(userId, ev, Math.Clamp(remMinutes.Value, 0, 10080));
        }
        else if (startChanged)
        {
            var existingRem = await _context.Reminders
                .FirstOrDefaultAsync(r => r.UserId == userId && r.RefType == "event" && r.RefId == ev.Id && r.OffsetMinutes.HasValue);
            if (existingRem != null && existingRem.OffsetMinutes!.Value > 0)
            {
                existingRem.RemindAt = ev.StartTime.AddMinutes(-existingRem.OffsetMinutes.Value);
                existingRem.IsSent = false;
                existingRem.SentAt = null;
            }
        }

        await _context.SaveChangesAsync();

        var activeRem = await _context.Reminders.AsNoTracking()
            .FirstOrDefaultAsync(r => r.UserId == userId && r.RefType == "event" && r.RefId == ev.Id && r.OffsetMinutes.HasValue);

        return Ok(new
        {
            eventId = ev.Id,
            title = ev.Title,
            eventType = ev.EventType,
            start = ev.StartTime.ToString("dd/MM/yyyy HH:mm"),
            reminderMinutes = activeRem?.OffsetMinutes ?? 0,
            remindAt = activeRem != null ? activeRem.RemindAt.ToString("dd/MM/yyyy HH:mm") : null,
            location = ev.Location,
            url = "/Time/Events"
        });
    }

    private async Task UpsertEventReminderAsync(int userId, Event ev, int offsetMinutes)
    {
        var existing = await _context.Reminders
            .Where(r => r.UserId == userId && r.RefType == "event" && r.RefId == ev.Id)
            .ToListAsync();

        if (offsetMinutes <= 0)
        {
            if (existing.Count > 0) _context.Reminders.RemoveRange(existing);
            return;
        }

        var remindAt = ev.StartTime.AddMinutes(-offsetMinutes);
        if (existing.Count > 0)
        {
            var first = existing[0];
            first.OffsetMinutes = offsetMinutes;
            first.RemindAt = remindAt;
            first.IsSent = false;
            first.SentAt = null;
            if (existing.Count > 1) _context.Reminders.RemoveRange(existing.Skip(1));
        }
        else
        {
            _context.Reminders.Add(new LifeHub.Models.SystemManagement.Reminder
            {
                UserId = userId,
                RefType = "event",
                RefId = ev.Id,
                OffsetMinutes = offsetMinutes,
                RemindAt = remindAt,
                IsSent = false,
                CreatedAt = DateTime.Now
            });
        }
    }
}
