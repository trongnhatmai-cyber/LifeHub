using System.Globalization;
using LifeHub.BusinessLogicLayer.SystemManagement;
using LifeHub.DataAccessLayer;
using LifeHub.Extensions;
using LifeHub.Models.TimeManagement;
using LifeHub.Models.ViewModels.TimeManagement;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LifeHub.Controllers
{
    /// <summary>
    /// Quản lý thời gian: Tổng quan, Lịch cá nhân, Sự kiện, Pomodoro.
    /// Giai đoạn này chỉ ĐỌC dữ liệu và dựng ViewModel; các form tạo/sửa/xóa sự kiện là mô phỏng
    /// cho đến khi Back-end đổi Entity Event (giờ kết thúc, nhắc nhở, lặp lại, trạng thái hủy).
    /// </summary>
    [Authorize]
    public class TimeController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly AchievementService _achievements;

        public TimeController(ApplicationDbContext context, AchievementService achievements)
        {
            _context = context;
            _achievements = achievements;
        }

        // Nhóm nguồn: khóa, nhãn, màu nhận diện, nơi chỉnh sửa
        private static readonly Dictionary<string, (string Label, string Color, string Origin, string? Controller, string? Action)> Sources = new()
        {
            ["study"] = ("Học tập", "#2563eb", "Học tập", "Study", "Schedule"),
            ["task"] = ("Công việc", "#ea580c", "Công việc", "Task", "Index"),
            ["project"] = ("Dự án", "#16a34a", "Dự án", "Project", "Index"),
            ["life"] = ("Sinh hoạt", "#059669", "Sinh hoạt", "Lifestyle", "Index"),
            ["personal"] = ("Cá nhân", "#7c3aed", "Quản lý thời gian", null, null)
        };
        private static readonly string[] Dow = { "CN", "T2", "T3", "T4", "T5", "T6", "T7" };
        private static readonly string[] DayNames = { "Chủ nhật", "Thứ hai", "Thứ ba", "Thứ tư", "Thứ năm", "Thứ sáu", "Thứ bảy" };

        private static string Iso(DateTime d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        private static string DateLabel(DateTime d) => $"{DayNames[(int)d.DayOfWeek]}, {d:dd/MM/yyyy}";
        private static DateTime WeekStart(DateTime d) => d.Date.AddDays(-(((int)d.DayOfWeek + 6) % 7));
        private static DateTime ParseDate(string? s) =>
            DateTime.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d.Date : DateTime.Today;

        private static string Minutes(int m)
        {
            if (m <= 0) return "0p";
            var h = m / 60; var r = m % 60;
            return h == 0 ? $"{r}p" : r == 0 ? $"{h}h" : $"{h}h {r:00}p";
        }

        private void Page(string title, string active) { ViewData["Title"] = title; ViewData["ActivePage"] = active; }

        // ================================================================== GET

        // GET /Time?date=yyyy-MM-dd
        public async Task<IActionResult> Index(string? date)
        {
            Page("Quản lý thời gian", "TimeOverview");
            var uid = User.GetUserId();
            var day = ParseDate(date);
            var ws = WeekStart(day);
            var week = await LoadEventsAsync(uid, ws, ws.AddDays(7));
            var dayEvents = week.Where(e => e.Start.Date == day).OrderBy(e => e.Start).ToList();

            var focus = await _context.PomodoroSessions.AsNoTracking()
                .Where(p => p.UserId == uid && p.IsCompleted && p.CompletedAt != null && p.CompletedAt >= day && p.CompletedAt < day.AddDays(1))
                .Select(p => p.DurationMinutes).ToListAsync();

            // Phân bổ thời gian theo nhóm trong tuần chứa ngày đang xem
            var groups = new[] { ("study", "Học tập"), ("task", "Công việc"), ("project", "Dự án"), ("life", "Sinh hoạt cá nhân"), ("personal", "Khác") };
            var totalMin = week.Sum(e => e.DurationMinutes);
            var slices = new List<TimeSlice>();
            double offset = 0;
            foreach (var (key, label) in groups)
            {
                var min = week.Where(e => e.Source == key).Sum(e => e.DurationMinutes);
                if (min <= 0) continue;
                var pct = totalMin == 0 ? 0 : min * 100.0 / totalMin;
                slices.Add(new TimeSlice { Label = label, Color = Sources[key].Color, Minutes = min, Percent = (int)Math.Round(pct), Offset = offset, MinutesText = Minutes(min), });
                offset += pct;
            }

            var weekDone = week.Count(e => e.Status == "done");
            return View(new TimeOverviewViewModel
            {
                DateIso = Iso(day),
                DateLabel = DateLabel(day),
                TodayIso = Iso(DateTime.Today),
                TodayEvents = dayEvents,
                PlannedText = Minutes(dayEvents.Sum(e => e.DurationMinutes)),
                DoneCount = dayEvents.Count(e => e.Status == "done"),
                TotalCount = dayEvents.Count,
                FocusText = Minutes(focus.Sum()),
                FocusSessions = focus.Count,
                Allocation = slices,
                AllocationTotalText = Minutes(totalMin),
                WeekLabel = $"{ws:dd/MM} – {ws.AddDays(6):dd/MM/yyyy}",
                WeekPlannedText = Minutes(totalMin),
                WeekDone = weekDone,
                WeekRemaining = week.Count - weekDone,
                WeekPercent = week.Count == 0 ? 0 : weekDone * 100 / week.Count
            });
        }

        // GET /Time/Calendar?view=day|week|month&date=yyyy-MM-dd
        public async Task<IActionResult> Calendar(string? view, string? date)
        {
            Page("Lịch cá nhân", "TimeCalendar");
            var uid = User.GetUserId();
            view = view is "day" or "month" ? view : "week";
            var focus = ParseDate(date);
            var today = DateTime.Today;
            var vm = new TimeCalendarViewModel { View = view, DateIso = Iso(focus), TodayIso = Iso(today) };

            DateTime rangeFrom, rangeTo;
            if (view == "day")
            {
                rangeFrom = focus; rangeTo = focus.AddDays(1);
                vm.RangeLabel = DateLabel(focus);
                vm.PrevIso = Iso(focus.AddDays(-1)); vm.NextIso = Iso(focus.AddDays(1));
            }
            else if (view == "week")
            {
                rangeFrom = WeekStart(focus); rangeTo = rangeFrom.AddDays(7);
                vm.RangeLabel = rangeFrom.Month == rangeTo.AddDays(-1).Month
                    ? $"{rangeFrom.Day} – {rangeTo.AddDays(-1).Day} tháng {rangeFrom.Month}, {rangeFrom.Year}"
                    : $"{rangeFrom.Day}/{rangeFrom.Month} – {rangeTo.AddDays(-1).Day}/{rangeTo.AddDays(-1).Month}, {rangeTo.AddDays(-1).Year}";
                vm.PrevIso = Iso(focus.AddDays(-7)); vm.NextIso = Iso(focus.AddDays(7));
            }
            else
            {
                var first = new DateTime(focus.Year, focus.Month, 1);
                rangeFrom = WeekStart(first); rangeTo = WeekStart(first.AddMonths(1).AddDays(-1)).AddDays(7);
                vm.RangeLabel = $"Tháng {focus.Month}, {focus.Year}";
                vm.PrevIso = Iso(first.AddMonths(-1)); vm.NextIso = Iso(first.AddMonths(1));
            }

            var events = await LoadEventsAsync(uid, rangeFrom, rangeTo);
            vm.EventCount = events.Count;
            for (var d = rangeFrom; d < rangeTo; d = d.AddDays(1))
            {
                var list = events.Where(e => e.Start.Date == d).OrderBy(e => e.Start).ToList();
                var cell = new CalendarDay
                {
                    Iso = Iso(d), Dow = Dow[(int)d.DayOfWeek], Day = d.Day, IsToday = d == today,
                    InMonth = view != "month" || d.Month == focus.Month,
                    AllDay = list.Where(e => e.IsAllDay).ToList(),
                    Events = list.Where(e => !e.IsAllDay).ToList()
                };
                if (view != "month") Layout(cell.Events, vm.StartHour, vm.EndHour);
                vm.Days.Add(cell);
            }
            return View(vm);
        }

        // GET /Time/Events?status=&range=&type=&source=&q=
        public async Task<IActionResult> Events(string? status, string? range, string? type, string? source, string? q)
        {
            Page("Sự kiện", "TimeEvents");
            var uid = User.GetUserId();
            var all = await LoadEventsAsync(uid, null, null);
            var today = DateTime.Today;

            status = status is "upcoming" or "ongoing" or "done" or "cancelled" ? status : "all";
            range = range is "today" or "week" or "month" ? range : "all";
            source = source != null && Sources.ContainsKey(source) ? source : "all";
            type = string.IsNullOrWhiteSpace(type) ? "all" : type;

            IEnumerable<TimeEventItem> query = all;
            if (status != "all") query = query.Where(e => e.Status == status);
            if (range == "today") query = query.Where(e => e.Start.Date == today);
            if (range == "week") query = query.Where(e => e.Start.Date >= WeekStart(today) && e.Start.Date < WeekStart(today).AddDays(7));
            if (range == "month") query = query.Where(e => e.Start.Year == today.Year && e.Start.Month == today.Month);
            if (type != "all") query = query.Where(e => e.TypeLabel == type);
            if (source != "all") query = query.Where(e => e.Source == source);
            if (!string.IsNullOrWhiteSpace(q))
                query = query.Where(e => e.Title.Contains(q.Trim(), StringComparison.OrdinalIgnoreCase) || e.Location.Contains(q.Trim(), StringComparison.OrdinalIgnoreCase));

            return View(new TimeEventsViewModel
            {
                Status = status, Range = range, Type = type, Source = source, Q = q,
                Total = all.Count,
                Upcoming = all.Count(e => e.Status == "upcoming"),
                Done = all.Count(e => e.Status == "done"),
                Cancelled = all.Count(e => e.Status == "cancelled"),
                Items = query.OrderByDescending(e => e.Start).Take(300).ToList()
            });
        }

        // GET /Time/Pomodoro
        public async Task<IActionResult> Pomodoro()
        {
            Page("Pomodoro", "TimePomodoro");
            var uid = User.GetUserId();
            var today = DateTime.Today;
            var ws = WeekStart(today);

            var done = await _context.PomodoroSessions.AsNoTracking()
                .Where(p => p.UserId == uid && p.IsCompleted && p.CompletedAt != null)
                .OrderByDescending(p => p.CompletedAt).Take(200).ToListAsync();
            var tasks = await _context.Tasks.AsNoTracking()
                .Where(t => t.UserId == uid && t.Status != "done" && t.Status != "completed")
                .OrderBy(t => t.Deadline == null).ThenBy(t => t.Deadline).Take(40)
                .Select(t => new { t.Id, t.Title }).ToListAsync();
            var courses = await _context.Courses.AsNoTracking().Where(c => c.UserId == uid).OrderBy(c => c.CourseName)
                .Select(c => new { c.Id, c.CourseName }).ToListAsync();
            var goals = await _context.Goals.AsNoTracking().Where(g => g.UserId == uid && !g.IsCompleted).OrderBy(g => g.Title)
                .Select(g => new { g.Id, g.Title }).ToListAsync();
            var allTasksForLookup = await _context.Tasks.AsNoTracking().Where(t => t.UserId == uid || t.AssignedTo == uid)
                .Select(t => new { t.Id, t.Title }).ToDictionaryAsync(t => t.Id, t => t.Title);
            var allGoalsForLookup = await _context.Goals.AsNoTracking().Where(g => g.UserId == uid)
                .Select(g => new { g.Id, g.Title }).ToDictionaryAsync(g => g.Id, g => g.Title);
            var pomoGoalsRaw = await _context.PomodoroGoals.AsNoTracking()
                .Where(g => g.UserId == uid)
                .OrderBy(g => g.IsCompleted)
                .ThenByDescending(g => g.CompletedSessions)
                .ThenByDescending(g => g.CreatedAt)
                .ToListAsync();

            var courseNames = courses.ToDictionary(c => c.Id, c => c.CourseName);

            var targets = new List<PomodoroTarget> { new() { Value = "", Label = "Tập trung tự do (không gắn công việc)" } };
            targets.AddRange(pomoGoalsRaw.Where(g => !g.IsCompleted).Select(g => new PomodoroTarget { Value = "pomogoal:" + g.Id, Label = "Mục tiêu Pomodoro: " + g.Title }));
            targets.AddRange(tasks.Select(t => new PomodoroTarget { Value = "task:" + t.Id, Label = "Công việc: " + t.Title }));
            targets.AddRange(courses.Select(c => new PomodoroTarget { Value = "course:" + c.Id, Label = "Môn học: " + c.CourseName }));

            string NameOf(PomodoroSession p) =>
                p.TaskId.HasValue ? (allTasksForLookup.TryGetValue(p.TaskId.Value, out var tn) ? "Công việc: " + tn : "Công việc")
                : p.CourseId.HasValue ? (courseNames.TryGetValue(p.CourseId.Value, out var cn) ? "Môn học: " + cn : "Môn học")
                : "Tập trung tự do";

            var todayList = done.Where(p => p.CompletedAt!.Value.Date == today).ToList();
            var weekList = done.Where(p => p.CompletedAt!.Value.Date >= ws).ToList();
            var totalMins = done.Sum(p => p.DurationMinutes);
            var avgMins = done.Count > 0 ? (int)Math.Round(totalMins / (double)done.Count) : 0;

            // Tính chuỗi ngày tập trung liên tiếp tính đến hôm nay (hoặc hôm qua nếu hôm nay chưa có)
            var activeDates = done.Select(p => p.CompletedAt!.Value.Date).ToHashSet();
            var streak = 0;
            var cursor = activeDates.Contains(today) ? today : today.AddDays(-1);
            while (activeDates.Contains(cursor))
            {
                streak++;
                cursor = cursor.AddDays(-1);
            }

            // Thống kê 7 ngày gần nhất
            var dayBuckets = Enumerable.Range(0, 7).Select(i => today.AddDays(i - 6)).ToList();
            var maxDayMins = Math.Max(1, dayBuckets.Max(d => done.Where(p => p.CompletedAt!.Value.Date == d).Sum(p => p.DurationMinutes)));
            var dailyStats = dayBuckets.Select(d =>
            {
                var items = done.Where(p => p.CompletedAt!.Value.Date == d).ToList();
                var mins = items.Sum(p => p.DurationMinutes);
                return new PomodoroDayStat
                {
                    Label = d == today ? "Hôm nay" : d.ToString("dd/MM", CultureInfo.InvariantCulture),
                    Minutes = mins,
                    Sessions = items.Count,
                    HeightPercent = mins == 0 ? 4 : Math.Max(10, (int)Math.Round(mins * 100.0 / maxDayMins)),
                    IsToday = d == today
                };
            }).ToList();

            // Phân bổ theo mục tiêu tập trung (Top 5)
            var allTargetGroups = done
                .GroupBy(p => NameOf(p))
                .Select(g => new { Name = g.Key, Sessions = g.Count(), Minutes = g.Sum(x => x.DurationMinutes) })
                .OrderByDescending(g => g.Minutes)
                .ToList();
            var topTargets = allTargetGroups.Take(5).Select(g => new PomodoroTargetStat
            {
                Name = g.Name,
                Sessions = g.Sessions,
                Minutes = g.Minutes,
                Percent = totalMins > 0 ? (int)Math.Round(g.Minutes * 100.0 / totalMins) : 0
            }).ToList();
            var focusedLinked = done.Where(p => p.TaskId.HasValue || p.CourseId.HasValue).ToList();

            var pomoGoalRows = pomoGoalsRaw.Select(g => new PomodoroGoalRow
            {
                Id = g.Id,
                Title = g.Title,
                TaskId = g.TaskId,
                TaskName = g.TaskId.HasValue && allTasksForLookup.TryGetValue(g.TaskId.Value, out var tName) ? tName : "",
                GoalId = g.GoalId,
                GoalName = g.GoalId.HasValue && allGoalsForLookup.TryGetValue(g.GoalId.Value, out var gName) ? gName : "",
                CourseId = g.CourseId,
                CourseName = g.CourseId.HasValue && courseNames.TryGetValue(g.CourseId.Value, out var cName) ? cName : "",
                TargetMinutes = g.TargetMinutes,
                TargetSessions = g.TargetSessions,
                CompletedSessions = g.CompletedSessions,
                Notes = g.Notes ?? "",
                IsCompleted = g.IsCompleted,
                CreatedAt = g.CreatedAt
            }).ToList();

            return View(new TimePomodoroViewModel
            {
                Targets = targets,
                PomodoroGoals = pomoGoalRows,
                TaskOptions = tasks.Select(t => new PomodoroOptionItem { Id = t.Id, Label = t.Title }).ToList(),
                GoalOptions = goals.Select(g => new PomodoroOptionItem { Id = g.Id, Label = g.Title }).ToList(),
                CourseOptions = courses.Select(c => new PomodoroOptionItem { Id = c.Id, Label = c.CourseName }).ToList(),
                History = done.Take(30).Select(p => new PomodoroSessionHistory
                {
                    Id = p.Id, TaskOrCourseName = NameOf(p), DurationMinutes = p.DurationMinutes,
                    CompletedLabel = p.CompletedAt!.Value.ToString("dd/MM HH:mm", CultureInfo.InvariantCulture)
                }).ToList(),
                DailyStats = dailyStats,
                TopTargets = topTargets,
                TodaySessions = todayList.Count, TodayText = Minutes(todayList.Sum(p => p.DurationMinutes)),
                WeekSessions = weekList.Count, WeekText = Minutes(weekList.Sum(p => p.DurationMinutes)),
                TotalSessions = done.Count,
                TotalMinutesText = Minutes(totalMins),
                AvgMinutesPerSession = avgMins,
                FocusStreakDays = streak,
                TrackedTargetsCount = allTargetGroups.Count,
                FocusedTargetSessions = focusedLinked.Count,
                FocusedTargetText = Minutes(focusedLinked.Sum(p => p.DurationMinutes))
            });
        }

        // POST /Time/SavePomodoro - Lưu phiên Pomodoro vừa hoàn thành vào CSDL
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> SavePomodoro([FromForm] string? target, [FromForm] int durationMinutes)
        {
            if (durationMinutes < 1 || durationMinutes > 180)
                return BadRequest(new { ok = false, message = "Thời lượng phiên không hợp lệ." });

            var uid = User.GetUserId();
            int? taskId = null;
            int? courseId = null;
            PomodoroGoal? pomoGoal = null;

            if (!string.IsNullOrWhiteSpace(target))
            {
                if (target.StartsWith("pomogoal:", StringComparison.OrdinalIgnoreCase) &&
                    int.TryParse(target.AsSpan(9), out var pgid))
                {
                    pomoGoal = await _context.PomodoroGoals.FirstOrDefaultAsync(g => g.Id == pgid && g.UserId == uid);
                    if (pomoGoal != null)
                    {
                        taskId = pomoGoal.TaskId;
                        courseId = pomoGoal.CourseId;
                    }
                }
                else if (target.StartsWith("task:", StringComparison.OrdinalIgnoreCase) &&
                    int.TryParse(target.AsSpan(5), out var tid))
                {
                    var ownsTask = await _context.Tasks.AsNoTracking().AnyAsync(t => t.Id == tid && t.UserId == uid);
                    if (ownsTask) taskId = tid;
                }
                else if (target.StartsWith("course:", StringComparison.OrdinalIgnoreCase) &&
                    int.TryParse(target.AsSpan(7), out var cid))
                {
                    var ownsCourse = await _context.Courses.AsNoTracking().AnyAsync(c => c.Id == cid && c.UserId == uid);
                    if (ownsCourse) courseId = cid;
                }
            }

            var now = DateTime.Now;
            var session = new PomodoroSession
            {
                UserId = uid,
                TaskId = taskId,
                CourseId = courseId,
                DurationMinutes = durationMinutes,
                StartedAt = now.AddMinutes(-durationMinutes),
                CompletedAt = now,
                IsCompleted = true
            };

            _context.PomodoroSessions.Add(session);
            if (pomoGoal != null)
            {
                pomoGoal.CompletedSessions += 1;
                if (pomoGoal.CompletedSessions >= pomoGoal.TargetSessions)
                    pomoGoal.IsCompleted = true;
                pomoGoal.UpdatedAt = now;
            }
            await _context.SaveChangesAsync();
            await _achievements.EvaluateAsync(uid);

            return Json(new
            {
                ok = true,
                id = session.Id,
                durationMinutes = session.DurationMinutes,
                completedLabel = now.ToString("dd/MM HH:mm", CultureInfo.InvariantCulture)
            });
        }

        // POST /Time/SavePomodoroGoal - Tạo hoặc cập nhật mục tiêu/preset Pomodoro
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> SavePomodoroGoal(
            int? id,
            string? title,
            int? taskId,
            int? goalId,
            int? courseId,
            int targetMinutes = 25,
            int targetSessions = 4,
            string? notes = null)
        {
            var uid = User.GetUserId();
            var trimmed = title?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(trimmed) || trimmed.Length > 150)
            {
                TempData["ErrorMessage"] = "Vui lòng nhập tên mục tiêu Pomodoro (tối đa 150 ký tự).";
                return RedirectToAction(nameof(Pomodoro));
            }
            if (targetMinutes < 1 || targetMinutes > 180 || targetSessions < 1 || targetSessions > 50)
            {
                TempData["ErrorMessage"] = "Thời lượng (1–180 phút) hoặc số phiên mục tiêu (1–50) không hợp lệ.";
                return RedirectToAction(nameof(Pomodoro));
            }

            if (taskId.HasValue && !await _context.Tasks.AsNoTracking().AnyAsync(t => t.Id == taskId.Value && (t.UserId == uid || t.AssignedTo == uid)))
                taskId = null;
            if (goalId.HasValue && !await _context.Goals.AsNoTracking().AnyAsync(g => g.Id == goalId.Value && g.UserId == uid))
                goalId = null;
            if (courseId.HasValue && !await _context.Courses.AsNoTracking().AnyAsync(c => c.Id == courseId.Value && c.UserId == uid))
                courseId = null;

            var cleanNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
            if (cleanNotes != null && cleanNotes.Length > 500) cleanNotes = cleanNotes[..500];

            if (!id.HasValue || id.Value <= 0)
            {
                _context.PomodoroGoals.Add(new PomodoroGoal
                {
                    UserId = uid,
                    Title = trimmed,
                    TaskId = taskId,
                    GoalId = goalId,
                    CourseId = courseId,
                    TargetMinutes = targetMinutes,
                    TargetSessions = targetSessions,
                    CompletedSessions = 0,
                    Notes = cleanNotes,
                    IsCompleted = false,
                    CreatedAt = DateTime.Now
                });
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = $"Đã thêm mục tiêu Pomodoro \"{trimmed}\".";
                return RedirectToAction(nameof(Pomodoro));
            }

            var existing = await _context.PomodoroGoals.FirstOrDefaultAsync(g => g.Id == id.Value && g.UserId == uid);
            if (existing == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy mục tiêu Pomodoro cần sửa.";
                return RedirectToAction(nameof(Pomodoro));
            }

            existing.Title = trimmed;
            existing.TaskId = taskId;
            existing.GoalId = goalId;
            existing.CourseId = courseId;
            existing.TargetMinutes = targetMinutes;
            existing.TargetSessions = targetSessions;
            existing.Notes = cleanNotes;
            existing.UpdatedAt = DateTime.Now;
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Đã cập nhật mục tiêu Pomodoro \"{trimmed}\".";
            return RedirectToAction(nameof(Pomodoro));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> TogglePomodoroGoal(int id)
        {
            var uid = User.GetUserId();
            var pg = await _context.PomodoroGoals.FirstOrDefaultAsync(g => g.Id == id && g.UserId == uid);
            if (pg == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy mục tiêu Pomodoro.";
                return RedirectToAction(nameof(Pomodoro));
            }
            pg.IsCompleted = !pg.IsCompleted;
            pg.UpdatedAt = DateTime.Now;
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = pg.IsCompleted ? $"Đã hoàn thành \"{pg.Title}\"." : $"Đã mở lại \"{pg.Title}\".";
            return RedirectToAction(nameof(Pomodoro));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> DeletePomodoroGoal(int id)
        {
            var uid = User.GetUserId();
            var pg = await _context.PomodoroGoals.FirstOrDefaultAsync(g => g.Id == id && g.UserId == uid);
            if (pg == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy mục tiêu Pomodoro.";
                return RedirectToAction(nameof(Pomodoro));
            }
            _context.PomodoroGoals.Remove(pg);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Đã xóa mục tiêu Pomodoro.";
            return RedirectToAction(nameof(Pomodoro));
        }

        // ================================================================== POST: Tạo / Sửa / Hoàn thành / Xóa sự kiện cá nhân
        private IActionResult BackToCaller(string fallbackAction)
        {
            var referer = Request.Headers.Referer.ToString();
            if (Uri.TryCreate(referer, UriKind.Absolute, out var uri) && string.Equals(uri.Host, Request.Host.Host, StringComparison.OrdinalIgnoreCase))
                return LocalRedirect(uri.PathAndQuery);
            return RedirectToAction(fallbackAction);
        }

        private static string NormalizeEventTypeKey(string? raw) => (raw ?? "").Trim().ToLowerInvariant() switch
        {
            "họp" or "meeting" => "meeting",
            "học tập" or "study" => "study",
            "công việc" or "work" => "work",
            "dự án" or "project" => "project",
            "sinh hoạt" or "life" => "life",
            "khác" or "other" => "other",
            _ => "personal"
        };

        private static string DisplayEventType(string? raw, string fallback) => (raw ?? "").Trim().ToLowerInvariant() switch
        {
            "meeting" or "họp" or "h?p" => "Họp",
            "study" or "học tập" or "h?c t?p" => "Học tập",
            "work" or "công việc" or "công vi?c" => "Công việc",
            "project" or "dự án" or "d? án" => "Dự án",
            "life" or "sinh hoạt" or "sinh ho?t" => "Sinh hoạt",
            "personal" or "cá nhân" => "Cá nhân",
            "other" or "khác" => "Khác",
            "lớp học" or "l?p h?c" => "Lớp học",
            "kỳ thi" or "k? thi" => "Kỳ thi",
            "hạn nộp" or "h?n n?p" => "Hạn nộp",
            "hạn công việc" or "h?n công vi?c" => "Hạn công việc",
            "cột mốc dự án" or "c?t m?c d? án" => "Cột mốc dự án",
            "sức khỏe" or "s?c kh?e" => "Sức khỏe",
            "sự kiện" or "s? ki?n" => "Sự kiện",
            "du lịch" or "du l?ch" => "Du lịch",
            "giải trí" or "gi?i trí" => "Giải trí",
            "" => fallback,
            _ => raw!.Trim()
        };

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveEvent(
            int? id,
            string? title,
            string? eventType,
            string? color,
            DateOnly? startDate,
            TimeOnly? startTime,
            TimeOnly? endTime,
            string? recurrence,
            string? reminder,
            string? location,
            string? description)
        {
            var uid = User.GetUserId();
            var trimmedTitle = title?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(trimmedTitle) || trimmedTitle.Length > 200)
            {
                TempData["ErrorMessage"] = "Tên sự kiện phải từ 1 đến 200 ký tự.";
                return BackToCaller(nameof(Events));
            }
            if (!startDate.HasValue || !startTime.HasValue || !endTime.HasValue || endTime.Value <= startTime.Value)
            {
                TempData["ErrorMessage"] = "Vui lòng chọn ngày, giờ bắt đầu và giờ kết thúc sau giờ bắt đầu.";
                return BackToCaller(nameof(Events));
            }

            var safeColor = color is { Length: 7 } c && c[0] == '#' && c.Skip(1).All(Uri.IsHexDigit) ? c : "#0d9488";
            var rec = string.IsNullOrWhiteSpace(recurrence) || recurrence == "none" ? null : recurrence.Trim().ToLowerInvariant();
            if (rec != null && rec.Length > 100) rec = rec[..100];
            var loc = string.IsNullOrWhiteSpace(location) ? null : location.Trim();
            if (loc != null && loc.Length > 150) loc = loc[..150];
            var desc = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
            var typeKey = NormalizeEventTypeKey(eventType);

            var remMinutes = int.TryParse(reminder?.Trim(), out var parsedRem) && parsedRem > 0
                ? Math.Clamp(parsedRem, 1, 10080)
                : 0;

            if (!id.HasValue || id.Value <= 0)
            {
                var newEv = new Event
                {
                    UserId = uid,
                    Title = trimmedTitle,
                    EventType = typeKey,
                    Color = safeColor,
                    StartTime = startDate.Value.ToDateTime(startTime.Value),
                    EndTime = startDate.Value,
                    IsAllDay = false,
                    RecurrenceRule = rec,
                    Location = loc,
                    Description = desc,
                    CreatedAt = DateTime.Now
                };
                _context.Events.Add(newEv);
                await _context.SaveChangesAsync();
                if (remMinutes > 0)
                {
                    await UpsertEventReminderAsync(uid, newEv, remMinutes);
                    await _context.SaveChangesAsync();
                }
                TempData["SuccessMessage"] = $"Đã tạo sự kiện \"{trimmedTitle}\".";
                return BackToCaller(nameof(Events));
            }

            var ev = await _context.Events.FirstOrDefaultAsync(e => e.Id == id.Value && e.UserId == uid);
            if (ev == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy sự kiện cần chỉnh sửa.";
                return BackToCaller(nameof(Events));
            }

            ev.Title = trimmedTitle;
            ev.EventType = typeKey;
            ev.Color = safeColor;
            ev.StartTime = startDate.Value.ToDateTime(startTime.Value);
            ev.EndTime = startDate.Value;
            ev.IsAllDay = false;
            ev.RecurrenceRule = rec;
            ev.Location = loc;
            ev.Description = desc;
            await UpsertEventReminderAsync(uid, ev, remMinutes);

            // Đồng bộ ngược lại phân hệ nguồn nếu sự kiện được liên kết từ Học tập / Công việc / Dự án
            if (!string.IsNullOrWhiteSpace(ev.SourceType) && ev.SourceId.HasValue)
            {
                var src = ev.SourceType.Trim().ToLowerInvariant();
                var srcId = ev.SourceId.Value;
                if (src == "course_schedule")
                {
                    var slot = await _context.CourseSchedules.FirstOrDefaultAsync(s => s.Id == srcId && _context.Courses.Any(c => c.Id == s.CourseId && c.UserId == uid));
                    if (slot != null)
                    {
                        slot.StartTime = startTime.Value.ToTimeSpan();
                        slot.EndTime = endTime.Value.ToTimeSpan();
                        slot.RoomOrLink = loc;
                    }
                }
                else if (src == "assignment")
                {
                    var asg = await _context.Assignments.FirstOrDefaultAsync(a => a.Id == srcId && _context.Courses.Any(c => c.Id == a.CourseId && c.UserId == uid));
                    if (asg != null)
                    {
                        asg.Title = trimmedTitle.Replace("Thi: ", "").Replace("Hạn nộp: ", "").Trim();
                        asg.DueDate = ev.StartTime;
                        asg.Location = loc;
                    }
                }
                else if (src == "task")
                {
                    var task = await _context.Tasks.FirstOrDefaultAsync(t => t.Id == srcId && (t.UserId == uid || t.AssignedTo == uid));
                    if (task != null)
                    {
                        task.Title = trimmedTitle.StartsWith("Hạn: ") ? trimmedTitle[5..].Trim() : trimmedTitle;
                        task.Deadline = ev.StartTime;
                        if (desc != null) task.Description = desc;
                        task.UpdatedAt = DateTime.Now;
                    }
                }
                else if (src == "project_milestone")
                {
                    var ms = await _context.ProjectMilestones.FirstOrDefaultAsync(m => m.Id == srcId);
                    if (ms != null)
                    {
                        ms.Title = trimmedTitle.StartsWith("Cột mốc: ") ? trimmedTitle[9..].Trim() : trimmedTitle;
                        ms.DueDate = startDate.Value;
                    }
                }
            }

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Đã cập nhật sự kiện \"{trimmedTitle}\".";
            return BackToCaller(nameof(Events));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteEvent(int id)
        {
            var uid = User.GetUserId();
            var ev = await _context.Events.FirstOrDefaultAsync(e => e.Id == id && e.UserId == uid);
            if (ev == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy sự kiện cần xóa.";
                return BackToCaller(nameof(Events));
            }
            if (string.Equals(ev.SourceType, "course_schedule", StringComparison.OrdinalIgnoreCase) && ev.SourceId.HasValue)
            {
                var slot = await _context.CourseSchedules.FirstOrDefaultAsync(s => s.Id == ev.SourceId.Value && _context.Courses.Any(c => c.Id == s.CourseId && c.UserId == uid));
                if (slot != null) _context.CourseSchedules.Remove(slot);
            }
            var evReminders = await _context.Reminders.Where(r => r.UserId == uid && r.RefType == "event" && r.RefId == ev.Id).ToListAsync();
            if (evReminders.Count > 0) _context.Reminders.RemoveRange(evReminders);
            _context.Events.Remove(ev);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Đã xóa sự kiện.";
            return BackToCaller(nameof(Events));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> CompleteEvent(int id)
        {
            var uid = User.GetUserId();
            var ev = await _context.Events.FirstOrDefaultAsync(e => e.Id == id && e.UserId == uid);
            if (ev == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy sự kiện.";
                return BackToCaller(nameof(Events));
            }
            var now = DateTime.Now;
            if (ResolveEnd(ev) > now)
            {
                ev.StartTime = now.AddHours(-2);
                ev.EndTime = DateOnly.FromDateTime(ev.StartTime);
                ev.IsAllDay = false;
            }
            if (!string.IsNullOrWhiteSpace(ev.SourceType) && ev.SourceId.HasValue)
            {
                var src = ev.SourceType.Trim().ToLowerInvariant();
                if (src == "task")
                {
                    var t = await _context.Tasks.FirstOrDefaultAsync(x => x.Id == ev.SourceId.Value && (x.UserId == uid || x.AssignedTo == uid));
                    if (t != null) { t.Status = "done"; t.CompletedAt ??= now; t.UpdatedAt = now; }
                }
                else if (src == "project_milestone")
                {
                    var m = await _context.ProjectMilestones.FirstOrDefaultAsync(x => x.Id == ev.SourceId.Value);
                    if (m != null) m.IsCompleted = true;
                }
                else if (src == "assignment")
                {
                    var a = await _context.Assignments.FirstOrDefaultAsync(x => x.Id == ev.SourceId.Value && _context.Courses.Any(c => c.Id == x.CourseId && c.UserId == uid));
                    if (a != null) a.IsSubmitted = true;
                }
            }
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Đã đánh dấu hoàn thành sự kiện \"{ev.Title}\".";
            return BackToCaller(nameof(Events));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> UncompleteEvent(int id)
        {
            var uid = User.GetUserId();
            var ev = await _context.Events.FirstOrDefaultAsync(e => e.Id == id && e.UserId == uid);
            if (ev == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy sự kiện.";
                return BackToCaller(nameof(Events));
            }
            var nextDay = DateTime.Today.AddDays(1).AddHours(9);
            ev.StartTime = nextDay;
            ev.EndTime = DateOnly.FromDateTime(nextDay);
            ev.IsAllDay = false;

            if (!string.IsNullOrWhiteSpace(ev.SourceType) && ev.SourceId.HasValue)
            {
                var src = ev.SourceType.Trim().ToLowerInvariant();
                if (src == "task")
                {
                    var t = await _context.Tasks.FirstOrDefaultAsync(x => x.Id == ev.SourceId.Value && (x.UserId == uid || x.AssignedTo == uid));
                    if (t != null) { t.Status = "todo"; t.CompletedAt = null; t.UpdatedAt = DateTime.Now; }
                }
                else if (src == "project_milestone")
                {
                    var m = await _context.ProjectMilestones.FirstOrDefaultAsync(x => x.Id == ev.SourceId.Value);
                    if (m != null) m.IsCompleted = false;
                }
                else if (src == "assignment")
                {
                    var a = await _context.Assignments.FirstOrDefaultAsync(x => x.Id == ev.SourceId.Value && _context.Courses.Any(c => c.Id == x.CourseId && c.UserId == uid));
                    if (a != null) a.IsSubmitted = false;
                }
            }
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Đã chuyển sự kiện \"{ev.Title}\" về trạng thái chưa hoàn thành.";
            return BackToCaller(nameof(Events));
        }

        // ================================================================== Hàm hỗ trợ

        private async Task UpsertEventReminderAsync(int uid, Event ev, int offsetMinutes)
        {
            var existing = await _context.Reminders
                .Where(r => r.UserId == uid && r.RefType == "event" && r.RefId == ev.Id)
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
                    UserId = uid,
                    RefType = "event",
                    RefId = ev.Id,
                    OffsetMinutes = offsetMinutes,
                    RemindAt = remindAt,
                    IsSent = false,
                    CreatedAt = DateTime.Now
                });
            }
        }

        private async Task<List<TimeEventItem>> LoadEventsAsync(int uid, DateTime? rangeFrom, DateTime? rangeTo)
        {
            var q = _context.Events.AsNoTracking().Where(e => e.UserId == uid);
            if (rangeFrom.HasValue) q = q.Where(e => e.StartTime >= rangeFrom.Value);
            if (rangeTo.HasValue) q = q.Where(e => e.StartTime < rangeTo.Value);
            var rows = await q.OrderBy(e => e.StartTime).ToListAsync();
            var eventIds = rows.Select(r => r.Id).ToList();
            var remMap = eventIds.Count == 0
                ? new Dictionary<int, int>()
                : (await _context.Reminders.AsNoTracking()
                    .Where(r => r.UserId == uid && r.RefType == "event" && eventIds.Contains(r.RefId) && r.OffsetMinutes.HasValue)
                    .Select(r => new { r.RefId, Offset = r.OffsetMinutes!.Value })
                    .ToListAsync())
                    .GroupBy(x => x.RefId)
                    .ToDictionary(g => g.Key, g => g.First().Offset);

            var now = DateTime.Now;
            return rows.Select(e => Map(e, now, remMap.TryGetValue(e.Id, out var m) && m > 0 ? m.ToString() : "")).ToList();
        }

        /// <summary>
        /// Giờ kết thúc. Event.EndTime hiện chỉ là DateOnly (không có giờ), nên tạm tính: sự kiện nhiều ngày kết thúc
        /// 23:59 ngày cuối, còn lại mặc định kéo dài 1 giờ. KHI BACK-END ĐỔI EndTime SANG DateTime: trả thẳng giá trị đó.
        /// </summary>
        private static DateTime ResolveEnd(Event e)
        {
            var endDate = e.EndTime.ToDateTime(TimeOnly.MinValue);
            if (e.IsAllDay) return e.StartTime.Date.AddDays(1).AddMinutes(-1);
            if (endDate > e.StartTime.Date) return endDate.AddDays(1).AddMinutes(-1);
            return e.StartTime.AddHours(1);
        }

        private static string ResolveSource(Event e)
        {
            var s = (e.SourceType ?? "").Trim().ToLowerInvariant();
            if (s == "") return "personal";
            if (s.Contains("course") || s.Contains("study") || s.Contains("schedule") || s.Contains("assign") || s.Contains("học")) return "study";
            if (s.Contains("task") || s.Contains("deadline") || s.Contains("công việc")) return "task";
            if (s.Contains("project") || s.Contains("dự án")) return "project";
            if (s.Contains("life") || s.Contains("sinh hoạt")) return "life";
            return "personal";
        }

        private TimeEventItem Map(Event e, DateTime now, string reminder = "")
        {
            var src = ResolveSource(e);
            var info = Sources[src];
            var editable = true;
            var end = ResolveEnd(e);
            var rule = (e.RecurrenceRule ?? "").Trim().ToLowerInvariant();
            var (recKey, recLabel) = rule switch
            {
                "" or "none" => ("none", "Không lặp"),
                var r when r.Contains("daily") => ("daily", "Hằng ngày"),
                var r when r.Contains("weekly") => ("weekly", "Hằng tuần"),
                var r when r.Contains("monthly") => ("monthly", "Hằng tháng"),
                _ => ("custom", "Tùy chỉnh")
            };

            return new TimeEventItem
            {
                Id = e.Id,
                Title = e.Title,
                Source = src,
                SourceLabel = info.Label,
                TypeLabel = DisplayEventType(e.EventType, info.Label),
                Color = editable && e.Color is { Length: 7 } c && c[0] == '#' && c.Skip(1).All(Uri.IsHexDigit) ? c : info.Color,
                Start = e.StartTime,
                End = end,
                IsAllDay = e.IsAllDay,
                Location = e.Location ?? "",
                Description = e.Description ?? "",
                Reminder = reminder,
                Recurrence = recLabel,
                RecurrenceKey = recKey,
                OriginLabel = info.Origin,
                OriginUrl = editable || info.Controller == null ? "" : Url.Action(info.Action, info.Controller) ?? "",
                Editable = editable,
                // Entity chưa có trạng thái hủy, nên trạng thái chỉ suy ra từ thời gian.
                Status = e.IsAllDay ? (e.StartTime.Date < now.Date ? "done" : e.StartTime.Date == now.Date ? "ongoing" : "upcoming")
                                    : (end <= now ? "done" : e.StartTime <= now ? "ongoing" : "upcoming")
            };
        }

        /// <summary>Gán vị trí trên lưới giờ và chia làn cho các sự kiện trùng giờ trong cùng một ngày.</summary>
        private static void Layout(List<TimeEventItem> day, int startHour, int endHour)
        {
            double total = (endHour - startHour) * 60.0;
            foreach (var e in day)
            {
                var s = Math.Clamp((e.Start - e.Start.Date).TotalMinutes - startHour * 60, 0, total);
                var en = Math.Clamp((e.End.Date > e.Start.Date ? endHour * 60 : (e.End - e.End.Date).TotalMinutes) - startHour * 60, 0, total);
                e.TopPct = Math.Round(s / total * 100, 2);
                e.HeightPct = Math.Round(Math.Max(en - s, 30) / total * 100, 2);
            }

            // Gom thành cụm trùng giờ, mỗi cụm chia làn theo thứ tự bắt đầu
            var cluster = new List<TimeEventItem>();
            DateTime clusterEnd = DateTime.MinValue;
            void Flush()
            {
                if (cluster.Count == 0) return;
                var laneEnds = new List<DateTime>();
                foreach (var e in cluster)
                {
                    var lane = laneEnds.FindIndex(x => x <= e.Start);
                    if (lane < 0) { laneEnds.Add(e.End); lane = laneEnds.Count - 1; } else laneEnds[lane] = e.End;
                    e.Lane = lane;
                }
                foreach (var e in cluster) e.Lanes = laneEnds.Count;
                cluster.Clear();
            }
            foreach (var e in day.OrderBy(x => x.Start))
            {
                if (cluster.Count > 0 && e.Start >= clusterEnd) { Flush(); clusterEnd = DateTime.MinValue; }
                cluster.Add(e);
                if (e.End > clusterEnd) clusterEnd = e.End;
            }
            Flush();
        }
    }
}
