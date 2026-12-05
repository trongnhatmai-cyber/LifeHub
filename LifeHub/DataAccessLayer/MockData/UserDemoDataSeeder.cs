using System.Security.Cryptography;
using LifeHub.BusinessLogicLayer.SystemManagement;
using LifeHub.Models;
using LifeHub.Models.FinanceManagement;
using LifeHub.Models.GoalManagement;
using LifeHub.Models.HabitManagement;
using LifeHub.Models.KnowledgeManagement;
using LifeHub.Models.LifestyleManagement;
using LifeHub.Models.ProjectManagement;
using LifeHub.Models.StudyManagement;
using LifeHub.Models.SystemManagement;
using LifeHub.Models.TimeManagement;
using Microsoft.EntityFrameworkCore;
using KeyResultEntity = LifeHub.Models.GoalManagement.KeyResult;
using TaskCategory = LifeHub.Models.TaskManagement.TaskCategory;
using TaskComment = LifeHub.Models.TaskManagement.TaskComment;
using TaskEntity = LifeHub.Models.TaskManagement.Task;
using TaskTag = LifeHub.Models.TaskManagement.TaskTag;
using Tag = LifeHub.Models.TaskManagement.Tag;

namespace LifeHub.DataAccessLayer.MockData;

/// <summary>
/// Nạp bộ dữ kiện mẫu đầy đủ cho một tài khoản User có sẵn (chỉ chạy khi truyền --SeedUserDemo=&lt;email&gt;)
/// mà không tạo thêm tài khoản mock phụ nào.
/// </summary>
public static class UserDemoDataSeeder
{
    public static async Task SeedForEmailAsync(IServiceProvider services, string email, ILogger logger)
    {
        var normalized = email.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(normalized)) return;

        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var achievements = scope.ServiceProvider.GetRequiredService<AchievementService>();

        var user = await db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == normalized);
        if (user == null)
        {
            logger.LogWarning("[UserDemoSeed] Không tìm thấy tài khoản {Email}.", email);
            return;
        }

        // Chống chạy trùng nếu tài khoản đã có dữ liệu mẫu trước đó
        if (await db.Courses.AnyAsync(c => c.UserId == user.Id && c.CourseCode == "CS201")
            || await db.Goals.AnyAsync(g => g.UserId == user.Id)
            || await db.Habits.AnyAsync(h => h.UserId == user.Id))
        {
            await achievements.EvaluateAsync(user.Id);
            logger.LogInformation("[UserDemoSeed] Tài khoản {Email} đã có bộ dữ kiện mẫu, đã đồng bộ lại thành tựu.", user.Email);
            return;
        }

        var runner = new Runner(db, user);
        await runner.RunAsync();
        await achievements.EvaluateAsync(user.Id);
        logger.LogInformation("[UserDemoSeed] Đã nạp đầy đủ dữ kiện mẫu cho {Email} (ID {Id}).", user.Email, user.Id);
    }

    private sealed class Runner
    {
        private readonly ApplicationDbContext _db;
        private readonly User _me;
        private readonly DateTime _now = DateTime.Now;
        private readonly DateTime _today = DateTime.Today;
        private readonly Random _rng = new(20261205);

        private Semester _curSem = null!;
        private readonly Dictionary<string, Course> _courses = new();
        private readonly List<CourseSchedule> _schedules = new();
        private readonly Dictionary<string, Goal> _goals = new();
        private readonly Dictionary<string, Project> _projects = new();
        private readonly Dictionary<string, ProjectMilestone> _milestones = new();
        private readonly Dictionary<string, TaskCategory> _taskCats = new();
        private readonly Dictionary<string, Tag> _tags = new();
        private readonly Dictionary<DateOnly, int> _pomodoroPerDay = new();
        private readonly Dictionary<DateOnly, int> _habitsDonePerDay = new();
        private readonly List<TaskEntity> _focusTasks = new();

        private TaskEntity _tBfs = null!, _tMid = null!, _tSlide = null!, _tFee = null!, _tReview = null!, _tDash = null!;

        public Runner(ApplicationDbContext db, User me)
        {
            _db = db;
            _me = me;
        }

        private async Task Save() => await _db.SaveChangesAsync();
        private DateTime At(int day, int hour = 9, int minute = 0) => _today.AddDays(day).AddHours(hour).AddMinutes(minute);
        private DateOnly D(int day) => DateOnly.FromDateTime(_today.AddDays(day));
        private static TimeSpan Ts(int hour, int minute = 0) => new(hour, minute, 0);
        private int Pick(int min, int max) => _rng.Next(min, max + 1);
        private T OneOf<T>(params T[] items) => items[_rng.Next(items.Length)];
        private bool Chance(double p) => _rng.NextDouble() < p;
        private decimal Money(int lo, int hi, int step) => _rng.Next(lo / step, hi / step + 1) * (decimal)step;
        private int CourseId(string code) => _courses[code].Id;
        private int GoalId(string key) => _goals[key].Id;

        private static string SemName(DateOnly start)
        {
            int academicYear = start.Month >= 8 ? start.Year : start.Year - 1;
            int term = start.Month >= 8 ? 1 : 2;
            return $"Học kỳ {term} năm học {academicYear}-{academicYear + 1}";
        }

        public async Task RunAsync()
        {
            if (!await _db.UserSettings.AnyAsync(s => s.UserId == _me.Id))
            {
                _db.UserSettings.Add(new UserSettings
                {
                    UserId = _me.Id,
                    ThemeMode = "light",
                    Language = "vi",
                    Timezone = "Asia/Ho_Chi_Minh",
                    PomodoroWorkMin = 25,
                    PomodoroBreakMin = 5,
                    PomodoroLongBreakMin = 15,
                    NotifyEmail = true,
                    NotifyPush = true
                });
                await Save();
            }

            await SeedStudyAsync();
            await SeedGoalsAsync();
            await SeedProjectsAndTasksAsync();
            await SeedTimeAsync();
            await SeedHabitsAsync();
            await SeedFinanceAsync();
            await SeedKnowledgeAsync();
            await SeedLifestyleAsync();
            await SeedSystemAsync();
        }

        private async Task SeedStudyAsync()
        {
            var prevStart = D(-230);
            var curStart = D(-70);
            var prev = new Semester { UserId = _me.Id, Name = SemName(prevStart), StartDate = prevStart, EndDate = D(-130), IsCurrent = false };
            var hasCurrentSem = await _db.Semesters.AnyAsync(s => s.UserId == _me.Id && s.IsCurrent);
            _curSem = new Semester { UserId = _me.Id, Name = SemName(curStart), StartDate = curStart, EndDate = D(75), IsCurrent = !hasCurrentSem };
            _db.Semesters.AddRange(prev, _curSem);
            await Save();

            Course C(string code, string name, int credits, string teacher, string room, string color,
                     decimal target, decimal? final, string status, Semester sem) => new()
            {
                UserId = _me.Id, SemesterId = sem.Id, CourseCode = code, CourseName = name, Credits = credits,
                InstructorName = teacher, RoomLocation = room, Color = color, TargetScore = target,
                FinalScore = final, Status = status, CreatedAt = _now.AddDays(-100)
            };

            var list = new[]
            {
                C("CS201", "Cấu trúc dữ liệu và giải thuật", 3, "TS. Lê Văn Hùng", "A2-301", "#2563eb", 8.5m, null, "active", _curSem),
                C("CS305", "Cơ sở dữ liệu", 3, "ThS. Nguyễn Thu Hà", "B1-204", "#16a34a", 8.0m, null, "active", _curSem),
                C("MA102", "Giải tích 2", 4, "PGS. Trần Minh Quân", "C3-105", "#ea580c", 7.5m, null, "active", _curSem),
                C("EN201", "Tiếng Anh chuyên ngành", 2, "Cô Phạm Lan Anh", "Online", "#db2777", 8.0m, null, "active", _curSem),
                C("SE310", "Công nghệ phần mềm", 3, "TS. Đỗ Quang Vinh", "A1-402", "#7c3aed", 8.5m, null, "active", _curSem),
                C("CS101", "Nhập môn lập trình", 3, "ThS. Vũ Thanh Tùng", "A2-101", "#0891b2", 8.5m, 8.7m, "completed", prev),
                C("MA101", "Giải tích 1", 4, "TS. Hoàng Thị Mai", "C3-201", "#ca8a04", 8.0m, 7.4m, "completed", prev),
            };
            _db.Courses.AddRange(list);
            await Save();
            foreach (var c in list) _courses[c.CourseCode] = c;

            void S(string code, DayOfWeek day, int h1, int m1, int h2, int m2, string room)
                => _schedules.Add(new CourseSchedule
                {
                    CourseId = CourseId(code), DayOfWeek = (int)day, StartTime = Ts(h1, m1), EndTime = Ts(h2, m2),
                    RoomOrLink = room, StartDate = _curSem.StartDate, EndDate = _curSem.EndDate
                });
            S("CS201", DayOfWeek.Monday, 7, 30, 10, 0, "A2-301");
            S("CS201", DayOfWeek.Thursday, 13, 0, 15, 30, "A2-301");
            S("CS305", DayOfWeek.Tuesday, 7, 30, 10, 0, "B1-204");
            S("CS305", DayOfWeek.Friday, 9, 30, 11, 30, "B1-204");
            S("MA102", DayOfWeek.Monday, 13, 0, 15, 0, "C3-105");
            S("MA102", DayOfWeek.Wednesday, 7, 30, 9, 30, "C3-105");
            S("EN201", DayOfWeek.Wednesday, 13, 0, 15, 0, "https://meet.google.com/abc-defg-hij");
            S("EN201", DayOfWeek.Friday, 10, 30, 12, 0, "https://meet.google.com/abc-defg-hij");
            S("SE310", DayOfWeek.Tuesday, 13, 0, 16, 0, "A1-402");
            S("SE310", DayOfWeek.Saturday, 7, 30, 10, 0, "A1-402");
            _db.CourseSchedules.AddRange(_schedules);

            Assignment A(string code, string title, string type, int dueDay, int hour, int minute, int weight,
                         decimal? score, bool submitted, int? duration = null, string? location = null, string? notes = null)
                => new()
                {
                    CourseId = CourseId(code), Title = title, AssignmentType = type, DueDate = At(dueDay, hour, minute),
                    WeightPercent = weight, Score = score, MaxScore = 10m, IsSubmitted = submitted || score.HasValue,
                    DurationMinutes = duration, Location = location, Notes = notes
                };

            _db.Assignments.AddRange(
                A("CS201", "Quiz 1: Mảng và danh sách liên kết", "quiz", -40, 9, 0, 10, 9.0m, true),
                A("CS201", "Bài tập 1: Cài đặt Stack và Queue", "assignment", -28, 23, 59, 10, 8.5m, true),
                A("CS201", "Bài tập 2: Cây nhị phân tìm kiếm", "assignment", -12, 23, 59, 10, 7.5m, true),
                A("CS201", "Bài tập 3: Duyệt đồ thị BFS/DFS", "assignment", 1, 23, 59, 10, null, false, notes: "Nộp qua LMS, kèm file báo cáo PDF."),
                A("CS201", "Thi giữa kỳ", "midterm", 9, 13, 0, 30, null, false, 90, "Phòng A2-301", "Phạm vi: chương 1 đến 5."),
                A("CS201", "Thi cuối kỳ", "final", 48, 7, 30, 40, null, false, 120, "Hội trường B"),
                A("CS305", "Bài tập lớn: Thiết kế ERD", "assignment", -20, 23, 59, 15, 7.5m, true),
                A("CS305", "Quiz SQL cơ bản", "quiz", -9, 9, 0, 10, 8.0m, true),
                A("CS305", "Bài tập 2: Truy vấn nâng cao", "assignment", -1, 23, 59, 10, null, true, notes: "Đã nộp, đang chờ chấm."),
                A("CS305", "Đồ án: Hệ thống quản lý thư viện", "project", 21, 23, 59, 25, null, false, notes: "Làm nhóm 3 người."),
                A("CS305", "Thi cuối kỳ", "final", 52, 9, 0, 40, null, false, 90, "Phòng B1-204"),
                A("MA102", "Quiz 1: Giới hạn nhiều biến", "quiz", -35, 9, 0, 10, 6.5m, true),
                A("MA102", "Thi giữa kỳ", "midterm", -14, 7, 30, 30, 7.0m, true, 90, "Phòng C3-105"),
                A("MA102", "Bài tập tích phân bội", "assignment", 3, 23, 59, 10, null, false),
                A("MA102", "Quiz 2: Tích phân đường", "quiz", 16, 9, 0, 10, null, false),
                A("MA102", "Thi cuối kỳ", "final", 45, 13, 0, 50, null, false, 120, "Hội trường A"),
                A("EN201", "Thuyết trình nhóm: Công nghệ AI", "project", -18, 9, 0, 20, 8.0m, true),
                A("EN201", "Bài viết luận (Essay)", "assignment", 1, 20, 0, 15, null, false),
                A("EN201", "Quiz từ vựng chuyên ngành", "quiz", 5, 13, 0, 10, null, false),
                A("EN201", "Thi cuối kỳ", "final", 50, 7, 30, 40, null, false, 60, "Phòng máy C2"),
                A("SE310", "Bài tập: Use case và SRS", "assignment", -25, 23, 59, 10, 9.0m, true),
                A("SE310", "Quiz UML", "quiz", 7, 9, 0, 10, null, false),
                A("SE310", "Đồ án nhóm: Ứng dụng quản lý", "project", 24, 23, 59, 40, null, false, notes: "Nộp mã nguồn và demo."),
                A("SE310", "Thi cuối kỳ", "final", 55, 13, 0, 40, null, false, 90, "Phòng A1-402"),
                A("CS101", "Bài tập lớn", "project", -150, 23, 59, 50, 8.6m, true),
                A("CS101", "Thi cuối kỳ", "final", -140, 7, 30, 50, 8.8m, true, 90, "Hội trường A"),
                A("MA101", "Bài tập cuối kỳ", "assignment", -145, 23, 59, 40, 8.2m, true),
                A("MA101", "Thi cuối kỳ", "final", -135, 13, 0, 60, 7.0m, true, 120, "Hội trường B"));

            Document Doc(string code, string name, string kind, string url, int? sizeKb, string? note, int daysAgo)
                => new()
                {
                    UserId = _me.Id, CourseId = CourseId(code), FileName = name, FileType = kind, FilePath = url,
                    FileSizeKb = sizeKb, Description = note, UploadedAt = _now.AddDays(-daysAgo)
                };
            _db.Documents.AddRange(
                Doc("CS201", "Slide chương 3 - Cây nhị phân.pdf", "pdf", "https://example.com/study/cs201-chuong3.pdf", 2480, "Bài giảng tuần 6", 30),
                Doc("CS201", "Visualgo - minh họa thuật toán", "link", "https://visualgo.net/", null, "Trang mô phỏng giải thuật", 25),
                Doc("CS201", "Đề thi giữa kỳ các năm trước.pdf", "pdf", "https://example.com/study/cs201-de-thi.pdf", 1320, null, 6),
                Doc("CS305", "Slide chuẩn hóa dữ liệu.pptx", "slide", "https://example.com/study/cs305-chuan-hoa.pptx", 3640, "Tuần 5", 22),
                Doc("CS305", "Video: JOIN trong SQL", "video", "https://www.youtube.com/watch?v=demo-sql-join", null, "Xem trước buổi thực hành", 15),
                Doc("MA102", "Bảng công thức tích phân bội.pdf", "pdf", "https://example.com/study/ma102-cong-thuc.pdf", 780, null, 18),
                Doc("EN201", "Danh sách từ vựng Technology.pdf", "pdf", "https://example.com/study/en201-vocab.pdf", 540, "Unit 3 và 4", 12),
                Doc("SE310", "Mẫu tài liệu SRS (IEEE 830).pdf", "pdf", "https://example.com/study/se310-srs-mau.pdf", 960, null, 40),
                Doc("SE310", "Slide UML và Use Case.pptx", "slide", "https://example.com/study/se310-uml.pptx", 4120, null, 20));
            await Save();
        }

        private async Task SeedGoalsAsync()
        {
            Goal G(string key, string title, string desc, string cat, string type, int startDay, int targetDay,
                   string status, int progress, string? review = null)
            {
                var goal = new Goal
                {
                    UserId = _me.Id, Title = title, Description = desc, Category = cat, GoalType = type,
                    StartDate = D(startDay), TargetDate = D(targetDay), Status = status, ProgressPercent = progress,
                    IsCompleted = status == "completed", ReviewNote = review, CreatedAt = _now.AddDays(startDay)
                };
                _goals[key] = goal;
                return goal;
            }

            _db.Goals.AddRange(
                G("gpa", "Đạt GPA 3.4/4 trong học kỳ này", "Giữ điểm đều ở tất cả các môn, ưu tiên Cấu trúc dữ liệu và CSDL.", "study", "short", -70, 75, "active", 60),
                G("ielts", "Đạt IELTS 6.5", "Học từ vựng mỗi ngày và luyện đề mỗi cuối tuần.", "study", "long", -60, 180, "active", 35),
                G("weight", "Giảm 3 kg trong 3 tháng", "Tập thể dục đều đặn và ăn uống lành mạnh.", "health", "short", -45, 45, "active", 55),
                G("laptop", "Tiết kiệm mua laptop mới", "Dành 4 triệu mỗi tháng cho quỹ mua laptop.", "finance", "short", -80, 90, "active", 48),
                G("portfolio", "Hoàn thành website portfolio", "Có website giới thiệu bản thân để nộp hồ sơ thực tập.", "career", "short", -30, 30, "active", 70),
                G("books", "Đọc 12 cuốn sách trong năm", "Mỗi tháng một cuốn, ưu tiên sách kỹ năng và công nghệ.", "personal", "long", -330, 35, "active", 75),
                G("run5k", "Chạy 5 km không nghỉ", "Đã hoàn thành.", "health", "short", -120, -20, "completed", 100,
                  "Chạy được 5 km trong 31 phút. Lần sau đặt mục tiêu 10 km và giữ nhịp chạy ổn định hơn."),
                G("guitar", "Học guitar cơ bản", "Tạm dừng vì lịch thi, sẽ quay lại sau kỳ thi.", "personal", "long", -150, 200, "paused", 20));
            await Save();

            KeyResultEntity K(string goal, string title, decimal target, decimal current, string unit)
                => new() { GoalId = GoalId(goal), Title = title, TargetValue = target, CurrentValue = current, Unit = unit, IsCompleted = current >= target };

            _db.KeyResults.AddRange(
                K("gpa", "Điểm trung bình các bài kiểm tra", 8.5m, 8.0m, "điểm"),
                K("gpa", "Nộp bài tập đúng hạn", 12, 9, "bài"),
                K("gpa", "Đi học đầy đủ", 30, 27, "buổi"),
                K("ielts", "Học từ vựng mới", 600, 210, "từ"),
                K("ielts", "Làm đề Reading/Listening", 20, 6, "đề"),
                K("ielts", "Điểm thi thử", 6.5m, 5.5m, "band"),
                K("weight", "Cân nặng giảm", 3, 1.6m, "kg"),
                K("weight", "Buổi tập thể dục", 36, 22, "buổi"),
                K("laptop", "Số tiền đã tiết kiệm", 25000000, 12000000, "VND"),
                K("portfolio", "Số trang hoàn thành", 5, 4, "trang"),
                K("portfolio", "Dự án nổi bật đã đăng", 3, 2, "dự án"),
                K("portfolio", "Tối ưu điểm Lighthouse", 90, 72, "điểm"),
                K("books", "Số sách đã đọc", 12, 9, "cuốn"),
                K("run5k", "Quãng đường chạy liên tục", 5, 5, "km"),
                K("guitar", "Bài hát chơi được", 5, 1, "bài"));
            await Save();
        }

        private async Task<ProjectRole> EnsureRole(string name, string desc, bool isDefault)
        {
            var role = await _db.ProjectRoles.FirstOrDefaultAsync(r => r.Name == name);
            if (role != null) return role;
            role = new ProjectRole { Name = name, Description = desc, IsDefault = isDefault, CreatedAt = _now };
            _db.ProjectRoles.Add(role);
            await Save();
            return role;
        }

        private async Task SeedProjectsAndTasksAsync()
        {
            var roleManager = await EnsureRole("Manager", "Quản lý toàn bộ dự án.", false);
            await EnsureRole("Member", "Tạo và cập nhật nhiệm vụ.", true);
            await EnsureRole("Viewer", "Chỉ xem nội dung dự án.", false);

            void P(string key, string name, string desc, int startDay, int? dueDay, string status, int progress, string color)
            {
                _projects[key] = new Project
                {
                    CreatedBy = _me.Id, Name = name, Description = desc, StartDate = D(startDay),
                    DueDate = dueDay.HasValue ? D(dueDay.Value) : null, Status = status, ProgressPercent = progress,
                    Color = color, CreatedAt = _now.AddDays(startDay), UpdatedAt = _now.AddHours(-Pick(1, 40))
                };
            }

            P("portfolio", "Website portfolio cá nhân", "Thiết kế và xây dựng website giới thiệu bản thân, dự án và kỹ năng.", -30, 30, "running", 55, "#2563eb");
            P("se310", "Đồ án Công nghệ phần mềm", "Ứng dụng quản lý học tập theo nhóm cho môn SE310.", -40, 24, "running", 40, "#7c3aed");
            P("archive", "Dọn dẹp tài liệu năm trước", "Sắp xếp và lưu trữ tài liệu học tập của năm trước.", -90, -30, "completed", 100, "#16a34a");
            P("dalat", "Chuyến đi Đà Lạt", "Lên kế hoạch chuyến đi cuối năm cùng bạn bè.", -20, 45, "paused", 20, "#db2777");
            _db.Projects.AddRange(_projects.Values);
            await Save();

            foreach (var p in _projects.Values)
            {
                _db.ProjectMembers.Add(new ProjectMember
                {
                    ProjectId = p.Id, UserId = _me.Id, ProjectRoleId = roleManager.Id, JoinedAt = p.CreatedAt
                });
            }

            void Ms(string key, string project, string title, int dueDay, bool done)
            {
                var m = new ProjectMilestone { ProjectId = _projects[project].Id, Title = title, DueDate = D(dueDay), IsCompleted = done };
                _milestones[key] = m;
                _db.ProjectMilestones.Add(m);
            }
            Ms("pf1", "portfolio", "Hoàn thành thiết kế wireframe", -20, true);
            Ms("pf2", "portfolio", "Code xong giao diện chính", 10, false);
            Ms("pf3", "portfolio", "Ra mắt website", 30, false);
            Ms("se1", "se310", "Nộp tài liệu SRS", -30, true);
            Ms("se2", "se310", "Demo bản alpha cho giảng viên", 10, false);
            Ms("se3", "se310", "Bảo vệ đồ án", 24, false);
            Ms("ar1", "archive", "Phân loại xong tài liệu", -40, true);
            Ms("dl1", "dalat", "Chốt ngày đi và số người", 10, false);
            await Save();

            var existingTaskCats = await _db.TaskCategories
                .Where(c => c.UserId == _me.Id)
                .ToListAsync();
            foreach (var ec in existingTaskCats)
                _taskCats[ec.Name] = ec;

            void EnsureTaskCat(string name, string desc, string color, string icon)
            {
                var match = _taskCats.Keys.FirstOrDefault(k => string.Equals(k, name, StringComparison.OrdinalIgnoreCase));
                if (match != null)
                {
                    _taskCats[name] = _taskCats[match];
                    return;
                }
                var c = new TaskCategory { UserId = _me.Id, Name = name, Description = desc, Color = color, Icon = icon };
                _taskCats[name] = c;
                _db.TaskCategories.Add(c);
            }

            EnsureTaskCat("Học tập", "Bài tập, ôn thi và tài liệu môn học.", "#3B82F6", "book");
            EnsureTaskCat("Công việc", "Việc nhóm, họp hành và công việc làm thêm.", "#F59E0B", "briefcase");
            EnsureTaskCat("Cá nhân", "Việc nhà, mua sắm và các việc lặt vặt.", "#EC4899", "heart");
            EnsureTaskCat("Sức khỏe", "Tập luyện, khám bệnh và nghỉ ngơi.", "#10B981", "heart");
            EnsureTaskCat("Mục tiêu", "Việc gắn với mục tiêu dài hạn.", "#8B5CF6", "target");
            EnsureTaskCat("Quan trọng", "Việc không được bỏ lỡ.", "#EF4444", "star");

            var existingTags = await _db.Tags.Where(t => t.UserId == _me.Id).ToListAsync();
            foreach (var et in existingTags)
                _tags[et.Name] = et;

            void EnsureTag(string name, string color)
            {
                var match = _tags.Keys.FirstOrDefault(k => string.Equals(k, name, StringComparison.OrdinalIgnoreCase));
                if (match != null)
                {
                    _tags[name] = _tags[match];
                    return;
                }
                var t = new Tag { UserId = _me.Id, Name = name, Color = color };
                _tags[name] = t;
                _db.Tags.Add(t);
            }

            EnsureTag("gấp", "#ef4444");
            EnsureTag("ôn thi", "#2563eb");
            EnsureTag("họp", "#f59e0b");
            EnsureTag("mua sắm", "#db2777");
            EnsureTag("sức khỏe", "#10b981");
            EnsureTag("ý tưởng", "#8b5cf6");
            await Save();

            TaskEntity Tk(string title, string status, string priority, DateTime? deadline,
                string? project = null, TaskEntity? parent = null, string? goal = null, string? course = null,
                string? category = null, string? desc = null, int? est = null, string? recur = null, int sort = 0)
            {
                bool done = status == "done";
                DateTime created = _now.AddDays(-Pick(6, 28)).AddHours(-Pick(0, 8));
                DateTime? completed = null;
                if (done)
                {
                    completed = (deadline ?? _now.AddDays(-2)).AddHours(-Pick(1, 20));
                    if (completed > _now) completed = _now.AddHours(-1);
                    if (created > completed) created = completed.Value.AddDays(-Pick(2, 10));
                }

                var task = new TaskEntity
                {
                    UserId = _me.Id,
                    AssignedTo = project != null ? _me.Id : null,
                    ProjectId = project != null ? _projects[project].Id : null,
                    ParentTaskId = parent?.Id,
                    GoalId = goal != null ? GoalId(goal) : null,
                    CourseId = course != null ? CourseId(course) : null,
                    CategoryId = category != null ? _taskCats[category].Id : null,
                    Title = title, Description = desc, Priority = priority, Status = status, Deadline = deadline,
                    EstimatedMinutes = est, RecurrenceRule = recur, SortOrder = sort,
                    CreatedAt = created, CompletedAt = completed, UpdatedAt = completed ?? _now.AddDays(-Pick(0, 3))
                };
                _db.Tasks.Add(task);
                return task;
            }

            _tBfs = Tk("Làm Bài tập 3: Duyệt đồ thị BFS/DFS", "in_progress", "urgent", At(0, 22), course: "CS201", category: "Học tập", goal: "gpa",
                desc: "Cài đặt BFS/DFS bằng C# và viết báo cáo ngắn kèm ví dụ minh họa.", est: 120);
            Tk("Mua đồ ăn cho cả tuần", "todo", "low", At(0, 18), category: "Cá nhân", est: 60);
            var tCv = Tk("Gửi CV cho công ty thực tập", "todo", "high", At(0, 17), category: "Mục tiêu", goal: "portfolio", est: 45,
                desc: "Cập nhật CV, viết thư xin việc và gửi cho 3 công ty.");
            _tMid = Tk("Ôn tập giữa kỳ Cấu trúc dữ liệu", "in_progress", "high", At(7, 20), course: "CS201", category: "Học tập", goal: "gpa",
                desc: "Ôn chương 1 đến 5 và làm lại đề các năm trước.", est: 240, sort: 1);
            _tSlide = Tk("Chuẩn bị slide thuyết trình SE310", "todo", "medium", At(4, 20), course: "SE310", category: "Học tập", est: 150);
            Tk("Đăng ký khám sức khỏe định kỳ", "todo", "low", At(10, 12), category: "Sức khỏe", goal: "weight");
            var tBill = Tk("Đóng tiền điện nước", "todo", "medium", At(2, 17), category: "Cá nhân", recur: "FREQ=MONTHLY");
            Tk("Trả sách thư viện", "todo", "high", At(-3, 17), category: "Cá nhân");
            _tFee = Tk("Nộp học phí học kỳ", "in_progress", "urgent", At(-1, 16), category: "Quan trọng");
            _tReview = Tk("Bản nháp báo cáo CSDL", "review", "medium", At(6, 20), course: "CS305", category: "Học tập", est: 180);
            Tk("Ôn từ vựng IELTS chủ đề Technology", "todo", "medium", At(3, 21), category: "Học tập", goal: "ielts", est: 45, recur: "FREQ=WEEKLY");
            Tk("Chạy bộ 5 km buổi sáng", "todo", "medium", At(1, 6), category: "Sức khỏe", goal: "weight", est: 40, recur: "FREQ=DAILY");
            Tk("Viết bài blog chia sẻ về cây nhị phân", "todo", "low", At(12, 21), category: "Mục tiêu", goal: "portfolio", est: 120);
            var tDone1 = Tk("Ôn Quiz SQL cơ bản", "done", "high", At(-9, 8), course: "CS305", category: "Học tập");
            Tk("Đặt lịch họp nhóm đồ án", "done", "medium", At(-4, 12), category: "Công việc");
            Tk("Hoàn thành slide giới thiệu bản thân", "done", "low", At(-6, 20), category: "Mục tiêu", goal: "portfolio");
            Tk("Giặt và dọn phòng", "done", "low", At(-2, 10), category: "Cá nhân");
            Tk("Viết nhật ký tuần", "done", "low", At(-1, 21), category: "Cá nhân");
            Tk("Nộp Bài tập 2: Cây nhị phân tìm kiếm", "done", "high", At(-12, 23), course: "CS201", category: "Học tập");
            Tk("Làm bài tập tích phân đường", "done", "medium", At(-3, 20), course: "MA102", category: "Học tập");
            Tk("Mua sách tham khảo Giải tích", "done", "low", At(-5, 17), category: "Cá nhân");
            Tk("Chạy bộ 3 km làm quen", "done", "low", At(-7, 6), category: "Sức khỏe", goal: "weight");
            Tk("Đăng ký môn học học kỳ này", "done", "high", At(-60, 9), category: "Học tập");

            // Việc trong dự án
            Tk("Thiết kế wireframe trang chủ", "done", "high", At(-22, 17), project: "portfolio");
            Tk("Chọn bộ màu và font chữ", "done", "medium", At(-18, 17), project: "portfolio");
            var tCode = Tk("Code giao diện trang Giới thiệu", "in_progress", "high", At(5, 18), project: "portfolio", est: 240);
            Tk("Viết nội dung mục Dự án nổi bật", "in_progress", "medium", At(9, 20), project: "portfolio", est: 180);
            Tk("Kiểm thử trên thiết bị di động", "review", "high", At(12, 17), project: "portfolio");
            Tk("Tối ưu hiệu năng và SEO", "todo", "medium", At(20, 17), project: "portfolio");

            Tk("Khảo sát yêu cầu và viết SRS", "done", "high", At(-30, 17), project: "se310");
            Tk("Thiết kế CSDL (ERD)", "done", "high", At(-20, 17), project: "se310");
            _tDash = Tk("Thiết kế giao diện Dashboard", "in_progress", "medium", At(8, 17), project: "se310");
            Tk("Nộp bản đặc tả kỹ thuật cho giảng viên", "todo", "urgent", At(-1, 17), project: "se310");
            var tReport = Tk("Chuẩn bị báo cáo và slide bảo vệ", "todo", "high", At(22, 17), project: "se310", est: 360);

            Tk("Phân loại tài liệu theo môn", "done", "medium", At(-50, 17), project: "archive");
            Tk("Quét và lưu tài liệu giấy", "done", "low", At(-42, 17), project: "archive");
            Tk("Chốt điểm đến và ngày đi", "todo", "medium", At(10, 17), project: "dalat");
            Tk("Đặt phòng homestay", "todo", "low", At(30, 17), project: "dalat");
            await Save();

            // Việc con
            Tk("Ôn lý thuyết cây và đồ thị", "done", "medium", At(-1, 20), parent: _tMid, course: "CS201", category: "Học tập");
            Tk("Làm đề thi các năm trước", "todo", "high", At(5, 20), parent: _tMid, course: "CS201", category: "Học tập");
            Tk("Tổng hợp công thức vào ghi chú", "in_progress", "medium", At(3, 20), parent: _tMid, course: "CS201", category: "Học tập");
            Tk("Viết chương 1 và 2 của báo cáo", "todo", "high", At(14, 17), parent: tReport, project: "se310");
            Tk("Làm slide bảo vệ", "todo", "medium", At(18, 17), parent: tReport, project: "se310");
            await Save();

            void TagIt(TaskEntity task, params string[] names)
            {
                foreach (var n in names) _db.TaskTags.Add(new TaskTag { TaskId = task.Id, TagId = _tags[n].Id });
            }
            TagIt(_tBfs, "gấp", "ôn thi"); TagIt(_tMid, "ôn thi"); TagIt(_tSlide, "họp"); TagIt(_tFee, "gấp");
            TagIt(tCv, "gấp"); TagIt(tBill, "mua sắm"); TagIt(_tReview, "ôn thi"); TagIt(tDone1, "ôn thi");
            TagIt(tCode, "ý tưởng");

            _db.TaskComments.AddRange(
                new TaskComment { TaskId = _tBfs.Id, UserId = _me.Id, Content = "Nhớ đính kèm file báo cáo PDF và mã nguồn trước khi nộp.", CreatedAt = _now.AddHours(-20) },
                new TaskComment { TaskId = tCode.Id, UserId = _me.Id, Content = "Phần Giới thiệu cần thêm ảnh đại diện và link GitHub.", CreatedAt = _now.AddHours(-30) },
                new TaskComment { TaskId = _tDash.Id, UserId = _me.Id, Content = "Dashboard cần bổ sung biểu đồ tiến độ theo tuần.", CreatedAt = _now.AddHours(-18) },
                new TaskComment { TaskId = _tReview.Id, UserId = _me.Id, Content = "Đã bổ sung phần chuẩn hóa dữ liệu, chờ rà soát lần cuối.", CreatedAt = _now.AddHours(-8) });

            void Act(string project, string action, string detail, int hoursAgo, string? targetType = null, int? targetId = null)
                => _db.ProjectActivities.Add(new ProjectActivity
                {
                    ProjectId = _projects[project].Id, UserId = _me.Id, Action = action, Detail = detail,
                    TargetType = targetType, TargetId = targetId, CreatedAt = _now.AddHours(-hoursAgo)
                });
            Act("portfolio", "project_created", "Đã tạo dự án.", 24 * 30);
            Act("portfolio", "milestone_status", "Đã hoàn thành cột mốc: Hoàn thành thiết kế wireframe.", 24 * 20);
            Act("se310", "project_created", "Đã tạo dự án.", 24 * 40);
            Act("se310", "task_comment", "Đã bình luận trong nhiệm vụ Thiết kế giao diện Dashboard.", 17, "task", _tDash.Id);
            Act("archive", "project_status", "Đã đổi trạng thái dự án thành Hoàn thành.", 24 * 30);
            Act("dalat", "project_status", "Đã đổi trạng thái dự án thành Tạm dừng.", 24 * 6);
            await Save();

            _focusTasks.AddRange(new[] { _tBfs, _tMid, _tSlide, _tReview, _tDash, tCode });
        }

        private async Task SeedTimeAsync()
        {
            Event Ev(string title, DateTime start, DateTime end, string type, string? loc = null, string? color = null,
                bool allDay = false, string? rule = null, string? srcType = null, int? srcId = null, string? desc = null)
                => new()
                {
                    UserId = _me.Id, Title = title, Description = desc, EventType = type, Location = loc,
                    StartTime = start, EndTime = DateOnly.FromDateTime(end), IsAllDay = allDay, Color = color,
                    RecurrenceRule = rule, SourceType = srcType, SourceId = srcId, CreatedAt = _now.AddDays(-10)
                };

            _db.Events.AddRange(
                Ev("Họp nhóm đồ án SE310", At(1, 19), At(1, 20, 30), "Họp", "Google Meet", "#7c3aed", rule: "FREQ=WEEKLY", desc: "Cập nhật tiến độ và phân công việc tuần tới."),
                Ev("Tập gym", At(0, 18, 30), At(0, 19, 30), "Sức khỏe", "Phòng gym California", "#10b981", rule: "FREQ=WEEKLY"),
                Ev("Cà phê cuối tuần", At(2, 15), At(2, 17), "Cá nhân", "Highlands Coffee", "#f59e0b"),
                Ev("Khám răng định kỳ", At(8, 9), At(8, 10), "Sức khỏe", "Nha khoa Sài Gòn", "#10b981"),
                Ev("Workshop UX/UI cho người mới", At(11, 14), At(11, 17), "Sự kiện", "Dreamplex, Quận 1", "#2563eb", desc: "Đã đăng ký tham dự."),
                Ev("Chuyến đi Đà Lạt", At(20, 0), At(22, 0), "Du lịch", "Đà Lạt", "#db2777", allDay: true),
                Ev("Ăn tối cùng gia đình", At(-3, 19), At(-3, 21), "Cá nhân", "Nhà", "#f59e0b"),
                Ev("Xem phim cuối tuần", At(-8, 20), At(-8, 22), "Giải trí", "CGV Vincom", "#ea580c"));

            for (int off = -14; off <= 14; off++)
            {
                var date = D(off);
                if (date < _curSem.StartDate || date > _curSem.EndDate) continue;
                foreach (var s in _schedules.Where(x => x.DayOfWeek == (int)date.DayOfWeek))
                {
                    var course = _courses.Values.First(c => c.Id == s.CourseId);
                    var start = At(off, s.StartTime.Hours, s.StartTime.Minutes);
                    var end = At(off, s.EndTime.Hours, s.EndTime.Minutes);
                    _db.Events.Add(Ev(course.CourseName, start, end, "Lớp học", s.RoomOrLink, course.Color,
                        srcType: "course_schedule", srcId: s.Id, desc: $"{course.CourseCode} - {course.InstructorName}"));
                }
            }

            var curCourseIds = _courses.Values.Where(c => c.Status == "active").Select(c => c.Id).ToList();
            var upcoming = await _db.Assignments
                .Where(a => curCourseIds.Contains(a.CourseId) && a.DueDate >= _today && a.DueDate < _today.AddDays(30))
                .ToListAsync();
            foreach (var a in upcoming)
            {
                var course = _courses.Values.First(c => c.Id == a.CourseId);
                bool exam = a.AssignmentType is "midterm" or "final";
                var end = exam && a.DurationMinutes.HasValue ? a.DueDate.AddMinutes(a.DurationMinutes.Value) : a.DueDate;
                _db.Events.Add(Ev((exam ? "Thi: " : "Hạn nộp: ") + a.Title, a.DueDate, end, exam ? "Kỳ thi" : "Hạn nộp",
                    a.Location, course.Color, srcType: "assignment", srcId: a.Id, desc: course.CourseCode));
            }

            foreach (var t in new[] { _tBfs, _tFee, _tSlide })
                if (t.Deadline.HasValue)
                    _db.Events.Add(Ev("Hạn: " + t.Title, t.Deadline.Value, t.Deadline.Value.AddMinutes(30), "Hạn công việc",
                        srcType: "task", srcId: t.Id));
            foreach (var key in new[] { "se2", "pf2" })
            {
                var m = _milestones[key];
                _db.Events.Add(Ev("Cột mốc: " + m.Title, m.DueDate!.Value.ToDateTime(new TimeOnly(9, 0)), m.DueDate!.Value.ToDateTime(new TimeOnly(10, 0)),
                    "Cột mốc dự án", srcType: "project_milestone", srcId: m.Id));
            }
            for (int off = 1; off <= 5; off++)
                _db.Events.Add(Ev("Chạy bộ buổi sáng", At(off, 6), At(off, 6, 45), "Sinh hoạt", "Công viên Gia Định", srcType: "life_plan"));
            await Save();

            var slots = new[] { (8, 0), (9, 0), (10, 30), (14, 0), (15, 0), (16, 30), (20, 0), (21, 0) };
            var activeCourses = _courses.Values.Where(c => c.Status == "active").ToList();
            for (int off = -13; off <= 0; off++)
            {
                if (off == -6 || off == -10) continue;
                int count = Pick(2, 6);
                foreach (var (h, m) in slots.OrderBy(_ => _rng.Next()).Take(count).OrderBy(x => x.Item1).ThenBy(x => x.Item2))
                {
                    var start = At(off, h, m);
                    int duration = OneOf(25, 25, 25, 50);
                    var end = start.AddMinutes(duration);
                    if (end > _now) continue;
                    var task = Chance(0.7) ? OneOf(_focusTasks.ToArray()) : null;
                    int? courseId = task?.CourseId;
                    if (courseId == null && Chance(0.3)) courseId = OneOf(activeCourses.ToArray()).Id;
                    bool completed = Chance(0.92);
                    _db.PomodoroSessions.Add(new PomodoroSession
                    {
                        UserId = _me.Id, TaskId = task?.Id, CourseId = courseId, DurationMinutes = duration, BreakMinutes = 5,
                        StartedAt = start, CompletedAt = completed ? end : null, IsCompleted = completed
                    });
                    if (completed)
                    {
                        var day = DateOnly.FromDateTime(start);
                        _pomodoroPerDay[day] = _pomodoroPerDay.GetValueOrDefault(day) + 1;
                    }
                }
            }

            Reminder Rem(string refType, int refId, DateTime when, int offsetMinutes)
                => new()
                {
                    UserId = _me.Id, RefType = refType, RefId = refId, RemindAt = when, OffsetMinutes = offsetMinutes,
                    IsSent = when <= _now, SentAt = when <= _now ? when : null, CreatedAt = _now.AddDays(-2)
                };
            _db.Reminders.AddRange(
                Rem("task", _tBfs.Id, _tBfs.Deadline!.Value.AddMinutes(-60), 60),
                Rem("task", _tMid.Id, _tMid.Deadline!.Value.AddMinutes(-1440), 1440),
                Rem("task", _tSlide.Id, _tSlide.Deadline!.Value.AddMinutes(-60), 60),
                Rem("task", _tFee.Id, _tFee.Deadline!.Value.AddMinutes(-1440), 1440));
            await Save();
        }

        private async Task SeedHabitsAsync()
        {
            Habit H(string title, string color, string freq, int target, TimeOnly? remind, string? goal, int createdDaysAgo, bool active = true)
                => new()
                {
                    UserId = _me.Id, Title = title, ColorCode = color, Frequency = freq, TargetPerPeriod = target, ReminderTime = remind,
                    GoalId = goal != null ? GoalId(goal) : null, Active = active, CreatedAt = _now.AddDays(-createdDaysAgo)
                };

            var hRead = H("Đọc sách 30 phút", "#2563eb", "daily", 1, new TimeOnly(21, 0), "books", 45);
            var hWater = H("Uống đủ 2 lít nước", "#0891b2", "daily", 1, new TimeOnly(8, 0), null, 45);
            var hGym = H("Tập thể dục 30 phút", "#16a34a", "weekly", 4, new TimeOnly(18, 0), "weight", 45);
            var hVocab = H("Ôn từ vựng IELTS", "#7c3aed", "daily", 1, new TimeOnly(20, 0), "ielts", 45);
            var hClean = H("Dọn dẹp phòng", "#ea580c", "weekly", 1, new TimeOnly(9, 0), null, 45);
            var hFin = H("Tổng kết chi tiêu tháng", "#db2777", "monthly", 1, new TimeOnly(20, 30), "laptop", 45);
            var hDiary = H("Viết nhật ký", "#d97706", "daily", 1, new TimeOnly(22, 0), null, 45);
            var hEarly = H("Dậy lúc 5h30", "#64748b", "daily", 1, new TimeOnly(5, 30), null, 60, active: false);
            _db.Habits.AddRange(hRead, hWater, hGym, hVocab, hClean, hFin, hDiary, hEarly);
            await Save();

            void Log(Habit h, int off, string? note = null)
            {
                var date = D(off);
                _db.HabitLogs.Add(new HabitLog { HabitId = h.Id, CheckDate = date, IsCompleted = true, CountValue = 1, Note = note });
                _habitsDonePerDay[date] = _habitsDonePerDay.GetValueOrDefault(date) + 1;
            }

            void Daily(Habit h, int streak, bool todayDone, double p, string[]? notes = null)
            {
                const int first = -44;
                var done = new Dictionary<int, bool>();
                int runEnd = todayDone ? 0 : -1;
                for (int off = first; off <= 0; off++)
                {
                    bool d;
                    if (streak > 0 && off <= runEnd && off > runEnd - streak) d = true;
                    else if (streak > 0 && off == runEnd - streak) d = false;
                    else if (streak > 0 && off > runEnd) d = false;
                    else if (streak == 0 && off >= -1) d = false;
                    else if (streak == 0 && off == -2) d = true;
                    else d = Chance(p);
                    done[off] = d;
                    if (d) Log(h, off, notes != null && Chance(0.25) ? OneOf(notes) : null);
                }
                int cur = 0;
                for (int off = done[0] ? 0 : -1; off >= first && done[off]; off--) cur++;
                int longest = 0, run = 0;
                for (int off = first; off <= 0; off++)
                {
                    if (done[off]) { run++; longest = Math.Max(longest, run); } else run = 0;
                }
                h.CurrentStreak = cur;
                h.LongestStreak = Math.Max(longest, cur);
            }

            Daily(hRead, 12, true, 0.85, new[] { "Đọc Atomic Habits, chương 4", "Đọc Clean Code, chương 2", "Đọc 40 trang", "Đọc trước khi ngủ" });
            Daily(hWater, 5, false, 0.8);
            Daily(hVocab, 3, true, 0.7, new[] { "Học 20 từ chủ đề Technology", "Ôn lại từ đã quên", "Làm bài kiểm tra từ vựng" });
            Daily(hDiary, 0, false, 0.6);

            for (int off = -44; off <= 0; off++)
            {
                var dow = D(off).DayOfWeek;
                if ((dow is DayOfWeek.Monday or DayOfWeek.Wednesday or DayOfWeek.Friday or DayOfWeek.Saturday) && Chance(0.85))
                    Log(hGym, off, Chance(0.3) ? OneOf("Tập ngực và tay", "Chạy bộ 3 km", "Tập chân", "Cardio 30 phút") : null);
                if (dow == DayOfWeek.Sunday && Chance(0.9))
                    Log(hClean, off);
            }
            hGym.CurrentStreak = 3; hGym.LongestStreak = 5;
            hClean.CurrentStreak = 5; hClean.LongestStreak = 7;

            for (int off = -44; off <= 0; off++)
                if (D(off).Day == 1) Log(hFin, off, "Đã rà soát chi tiêu và ngân sách tháng trước.");
            hFin.CurrentStreak = 2; hFin.LongestStreak = 3;

            int earlyRun = 0, earlyBest = 0;
            for (int off = -44; off <= -30; off++)
            {
                if (Chance(0.6)) { Log(hEarly, off); earlyRun++; earlyBest = Math.Max(earlyBest, earlyRun); } else earlyRun = 0;
            }
            hEarly.CurrentStreak = 0; hEarly.LongestStreak = earlyBest;
            await Save();
        }

        private async Task SeedFinanceAsync()
        {
            var cat = new Dictionary<string, Category>(StringComparer.OrdinalIgnoreCase);
            var existingCats = await _db.Categories.Where(c => c.UserId == _me.Id).ToListAsync();
            foreach (var ec in existingCats)
                cat[ec.Name] = ec;

            void EnsureCg(string name, string type, string icon, string color, int? parentId = null)
            {
                if (cat.ContainsKey(name)) return;
                var c = new Category { UserId = _me.Id, Name = name, Type = type, Icon = icon, Color = color, ParentId = parentId, IsDefault = false };
                cat[name] = c;
                _db.Categories.Add(c);
            }
            EnsureCg("Ăn uống", "Expense", "🍜", "#ef4444");
            EnsureCg("Đi lại", "Expense", "🚌", "#f59e0b");
            EnsureCg("Mua sắm", "Expense", "🛍️", "#ec4899");
            EnsureCg("Hóa đơn và nhà ở", "Expense", "🏠", "#6366f1");
            EnsureCg("Giải trí", "Expense", "🎬", "#8b5cf6");
            EnsureCg("Sức khỏe", "Expense", "💊", "#10b981");
            EnsureCg("Học tập", "Expense", "📚", "#3b82f6");
            EnsureCg("Lương", "Income", "💼", "#16a34a");
            EnsureCg("Thu nhập phụ", "Income", "💻", "#0ea5e9");
            EnsureCg("Quà tặng", "Income", "🎁", "#f472b6");
            EnsureCg("Thưởng", "Income", "⭐", "#eab308");
            await Save();
            EnsureCg("Cà phê và trà sữa", "Expense", "☕", "#b45309", cat["Ăn uống"].Id);
            await Save();

            var existingWallets = await _db.Wallets.Where(w => w.UserId == _me.Id).ToListAsync();
            Wallet EnsureW(string name, string type, decimal balance, string color)
            {
                var found = existingWallets.FirstOrDefault(w => string.Equals(w.Name, name, StringComparison.OrdinalIgnoreCase));
                if (found != null) return found;
                var w = new Wallet { UserId = _me.Id, Name = name, WalletType = type, InitialBalance = balance, Currency = "VND", Color = color, IsActive = true, CreatedAt = _now.AddDays(-120) };
                _db.Wallets.Add(w);
                return w;
            }
            var cash = EnsureW("Tiền mặt", "cash", 2_350_000m, "#16a34a");
            var bank = EnsureW("Vietcombank", "bank", 18_740_000m, "#2563eb");
            var momo = EnsureW("MoMo", "ewallet", 1_260_000m, "#be185d");
            var saving = EnsureW("Quỹ dự phòng", "savings", 22_500_000m, "#7c3aed");

            SavingsGoal Sg(string title, string color, decimal target, int deadlineDay, string? goal = null)
                => new() { UserId = _me.Id, Title = title, Color = color, TargetAmount = target, CurrentAmount = 0m, Deadline = D(deadlineDay), GoalId = goal != null ? GoalId(goal) : null, CreatedAt = _now.AddDays(-100) };
            var laptop = Sg("Laptop mới", "#2563eb", 25_000_000m, 90, "laptop");
            var japan = Sg("Du lịch Nhật Bản", "#db2777", 60_000_000m, 300);
            var bike = Sg("Xe đạp thể thao", "#16a34a", 6_000_000m, -20);
            var fund = Sg("Quỹ khẩn cấp 3 tháng", "#7c3aed", 30_000_000m, 200);
            _db.SavingsGoals.AddRange(laptop, japan, bike, fund);
            await Save();

            var txs = new List<Transaction>();
            Transaction Tx(string type, Wallet w, decimal amount, int off, string note, Category? c = null, Wallet? to = null, SavingsGoal? sg = null)
            {
                int hour = off == 0 ? Math.Min(Pick(7, 21), Math.Max(0, _now.Hour - 1)) : Pick(7, 21);
                return new Transaction
                {
                    UserId = _me.Id, WalletId = w.Id, ToWalletId = to?.Id, CategoryId = c?.Id, SavingsGoalId = sg?.Id,
                    TransactionType = type, Amount = amount, TransactionDate = D(off), Note = note,
                    CreatedAt = _today.AddDays(off).AddHours(hour).AddMinutes(Pick(0, 59))
                };
            }

            var foods = new[] { "Cơm trưa", "Bún bò", "Phở bò", "Cơm tấm", "Bánh mì", "Ăn tối cùng bạn", "Mì cay", "Cơm gà" };
            var coffees = new[] { "Cà phê sáng", "Trà sữa", "Cà phê học nhóm", "Matcha latte" };
            var rides = new[] { "Grab đi học", "Đổ xăng", "Gửi xe", "Vé xe buýt" };
            var shops = new[] { "Mua sách", "Mua quần áo", "Văn phòng phẩm", "Mua đồ gia dụng" };
            var fun = new[] { "Xem phim", "Netflix", "Chơi game", "Đi karaoke" };

            for (int off = -110; off <= 0; off++)
            {
                var date = D(off);
                int dom = date.Day;
                if (dom == 1) txs.Add(Tx("Income", bank, 15_000_000m, off, $"Lương tháng {date.Month:00}", cat["Lương"]));
                if (dom == 12) txs.Add(Tx("Income", bank, Money(1_500_000, 3_000_000, 100_000), off, "Dạy kèm môn Toán", cat["Thu nhập phụ"]));
                if (dom == 20 && Chance(0.5)) txs.Add(Tx("Income", momo, Money(200_000, 500_000, 50_000), off, "Làm thêm cuối tuần", cat["Thu nhập phụ"]));
                if (dom == 3) txs.Add(Tx("Expense", bank, 3_200_000m, off, "Tiền thuê trọ", cat["Hóa đơn và nhà ở"]));
                if (dom == 5) txs.Add(Tx("Expense", bank, Money(300_000, 450_000, 10_000), off, "Tiền điện nước", cat["Hóa đơn và nhà ở"]));
                if (dom == 7) txs.Add(Tx("Expense", momo, 250_000m, off, "Internet và điện thoại", cat["Hóa đơn và nhà ở"]));
                if (dom == 2) txs.Add(Tx("Transfer", bank, 1_000_000m, off, "Rút tiền mặt", to: cash));
                if (dom == 10) txs.Add(Tx("Transfer", bank, 500_000m, off, "Nạp tiền vào MoMo", to: momo));
                if (dom == 8) txs.Add(Tx("Transfer", bank, 2_000_000m, off, "Chuyển vào quỹ dự phòng", to: saving));

                if (Chance(0.9))
                {
                    var amount = Money(30_000, 70_000, 5_000);
                    txs.Add(Tx("Expense", amount < 50_000 && Chance(0.6) ? cash : momo, amount, off, OneOf(foods), cat["Ăn uống"]));
                }
                if (Chance(0.5)) txs.Add(Tx("Expense", Chance(0.5) ? cash : momo, Money(30_000, 55_000, 5_000), off, OneOf(coffees), cat["Cà phê và trà sữa"]));
                if (Chance(0.45)) txs.Add(Tx("Expense", Chance(0.5) ? cash : momo, Money(20_000, 80_000, 5_000), off, OneOf(rides), cat["Đi lại"]));
                if (Chance(0.12)) txs.Add(Tx("Expense", Chance(0.5) ? bank : momo, Money(150_000, 600_000, 50_000), off, OneOf(shops), cat["Mua sắm"]));
                if (Chance(0.10)) txs.Add(Tx("Expense", momo, Money(80_000, 200_000, 10_000), off, OneOf(fun), cat["Giải trí"]));
                if (Chance(0.04)) txs.Add(Tx("Expense", cash, Money(100_000, 250_000, 10_000), off, "Mua thuốc và vitamin", cat["Sức khỏe"]));
                if (Chance(0.06)) txs.Add(Tx("Expense", momo, Money(50_000, 180_000, 10_000), off, "Photo tài liệu và mua sách", cat["Học tập"]));
            }
            txs.Add(Tx("Income", momo, 500_000m, -40, "Quà sinh nhật từ gia đình", cat["Quà tặng"]));
            txs.Add(Tx("Income", bank, 1_000_000m, -18, "Thưởng hoàn thành dự án", cat["Thưởng"]));
            txs.Add(Tx("Expense", bank, 1_200_000m, -26, "Phí thi thử IELTS", cat["Học tập"]));

            var contributions = new List<(SavingsGoal Goal, int Off, decimal Amount)>
            {
                (laptop, -75, 4_000_000m), (laptop, -45, 4_000_000m), (laptop, -20, 4_000_000m),
                (japan, -60, 3_000_000m), (japan, -30, 3_000_000m),
                (bike, -95, 2_000_000m), (bike, -70, 2_000_000m), (bike, -40, 2_000_000m),
                (fund, -85, 3_000_000m), (fund, -55, 3_000_000m), (fund, -25, 3_000_000m)
            };
            foreach (var (goal, off, amount) in contributions)
            {
                txs.Add(Tx("Expense", bank, amount, off, "Góp quỹ: " + goal.Title, null, null, goal));
                goal.CurrentAmount += amount;
            }
            bike.IsAchieved = bike.CurrentAmount >= bike.TargetAmount;
            _db.Transactions.AddRange(txs.OrderBy(t => t.TransactionDate).ThenBy(t => t.CreatedAt));

            var limits = new (string Cat, decimal Limit)[]
            {
                ("Ăn uống", 3_500_000m), ("Đi lại", 800_000m), ("Mua sắm", 700_000m), ("Hóa đơn và nhà ở", 4_000_000m),
                ("Giải trí", 400_000m), ("Sức khỏe", 300_000m), ("Học tập", 500_000m)
            };
            for (int back = 0; back <= 2; back++)
            {
                var month = _today.AddMonths(-back);
                foreach (var (name, limit) in limits)
                {
                    var catId = cat[name].Id;
                    if (!await _db.Budgets.AnyAsync(b => b.UserId == _me.Id && b.CategoryId == catId && b.Month == month.Month && b.Year == month.Year))
                        _db.Budgets.Add(new Budget { UserId = _me.Id, CategoryId = catId, LimitAmount = limit, Month = month.Month, Year = month.Year, AlertThresholdPercent = 80 });
                }
            }
            await Save();
        }

        private async Task SeedKnowledgeAsync()
        {
            NoteCategory Nc(string name, int? parentId = null) => new() { UserId = _me.Id, Name = name, ParentId = parentId };
            var study = Nc("Học tập"); var work = Nc("Công việc"); var idea = Nc("Ý tưởng"); var diary = Nc("Nhật ký cá nhân");
            _db.NoteCategories.AddRange(study, work, idea, diary);
            await Save();
            var ctdl = Nc("Cấu trúc dữ liệu", study.Id); var csdl = Nc("Cơ sở dữ liệu", study.Id);
            _db.NoteCategories.AddRange(ctdl, csdl);
            await Save();

            Note N(string title, string content, NoteCategory? category, bool pinned, int daysAgo, string? course = null, string? project = null)
                => new()
                {
                    UserId = _me.Id, CategoryId = category?.Id, CourseId = course != null ? CourseId(course) : null,
                    ProjectId = project != null ? _projects[project].Id : null, Title = title, Content = content, IsPinned = pinned,
                    CreatedAt = _now.AddDays(-daysAgo - 3), UpdatedAt = _now.AddDays(-daysAgo)
                };

            var nIntegral = N("Công thức tích phân bội",
                "Tích phân kép trên miền chữ nhật: tính lần lượt theo x rồi theo y.\nĐổi biến sang tọa độ cực: x = r·cosθ, y = r·sinθ, dA = r dr dθ.\nTích phân bội ba dùng tọa độ trụ hoặc cầu, nhớ nhân thêm Jacobian.",
                study, true, 4, course: "MA102");
            var nBst = N("Ghi chú: Cây nhị phân tìm kiếm (BST)",
                "- Thêm, tìm, xóa đều có độ phức tạp O(h), h là chiều cao cây.\n- Duyệt in-order cho dãy đã sắp xếp.\n- Xóa nút có hai con: thay bằng nút kế nhiệm (nhỏ nhất bên phải).\n- Cây AVL tự cân bằng để h = O(log n).",
                ctdl, true, 2, course: "CS201");
            var nNorm = N("Các dạng chuẩn hóa CSDL (1NF đến BCNF)",
                "1NF: mọi thuộc tính là nguyên tố.\n2NF: không phụ thuộc hàm riêng phần vào khóa.\n3NF: không phụ thuộc bắc cầu.\nBCNF: mọi định thức đều là siêu khóa.",
                csdl, false, 8, course: "CS305");
            var nIdea = N("Ý tưởng ứng dụng quản lý chi tiêu cho sinh viên",
                "Tính năng chính: ghi chi tiêu nhanh bằng một chạm, nhắc ngân sách, báo cáo cuối tuần.\nĐiểm khác biệt: chia hóa đơn nhóm trọ, gợi ý tiết kiệm theo thói quen.",
                idea, true, 6);
            var nMeet = N("Biên bản họp nhóm đồ án tuần 3",
                "Nội dung chính: chốt công nghệ ASP.NET MVC + SQL Server; hoàn thiện phân công các module Học tập, Công việc, Tài chính và Sinh hoạt.",
                work, false, 9, project: "se310");
            var nInterview = N("Checklist chuẩn bị phỏng vấn thực tập",
                "- Ôn lại cấu trúc dữ liệu cơ bản và SQL.\n- Chuẩn bị giới thiệu 2 dự án trong portfolio.\n- Tìm hiểu công ty và sản phẩm.\n- Chuẩn bị 3 câu hỏi cho nhà tuyển dụng.",
                work, false, 3);
            var nDiary = N("Nhật ký tuần này",
                "Tuần này khá bận nhưng giữ được thói quen đọc sách. Cần ngủ sớm hơn và uống đủ nước.",
                diary, false, 1);
            var nVocab = N("Từ vựng IELTS chủ đề Technology",
                "innovation, breakthrough, cutting-edge, automation, privacy, algorithm, digital transformation.",
                study, false, 5);
            _db.Notes.AddRange(nIntegral, nBst, nNorm, nIdea, nMeet, nInterview, nDiary, nVocab);
            await Save();

            _db.NoteTags.AddRange(
                new NoteTag { NoteId = nBst.Id, TagId = _tags["ôn thi"].Id },
                new NoteTag { NoteId = nNorm.Id, TagId = _tags["ôn thi"].Id },
                new NoteTag { NoteId = nIdea.Id, TagId = _tags["ý tưởng"].Id },
                new NoteTag { NoteId = nMeet.Id, TagId = _tags["họp"].Id },
                new NoteTag { NoteId = nInterview.Id, TagId = _tags["gấp"].Id });

            Document Dc(string name, string type, int sizeKb, string? note, int daysAgo, string? project = null)
                => new()
                {
                    UserId = _me.Id, ProjectId = project != null ? _projects[project].Id : null, FileName = name, FileType = type,
                    FilePath = "https://example.com/docs/" + Uri.EscapeDataString(name), FileSizeKb = sizeKb, Description = note,
                    UploadedAt = _now.AddDays(-daysAgo)
                };
            _db.Documents.AddRange(
                Dc("Đặc tả yêu cầu SRS v1.2.pdf", "pdf", 2300, "Bản đã chốt với giảng viên", 20, "se310"),
                Dc("Hợp đồng thuê trọ.pdf", "pdf", 820, null, 60),
                Dc("CV - Bảo Châu.docx", "docx", 145, "Bản dùng để nộp thực tập", 9),
                Dc("Bảng theo dõi chi tiêu.xlsx", "xlsx", 310, null, 33),
                Dc("Wireframe trang chủ.pdf", "pdf", 1850, "Xuất từ Figma", 24, "portfolio"));
            await Save();
        }

        private async Task SeedLifestyleAsync()
        {
            var activities = new[] { "Chạy bộ buổi sáng", "Đi bộ quanh hồ", "Tập gym", "Yoga", "Đá cầu lông", "Đạp xe", "Giãn cơ nhẹ" };
            var lifeNotes = new[] { "Hôm nay thấy khỏe, tập xong rất sảng khoái.", "Ngủ muộn vì ôn bài.", "Hơi mệt, cần nghỉ ngơi thêm.", "Trời mưa nên tập trong nhà." };
            for (int off = -44; off <= 0; off++)
            {
                var log = new LifestyleLog { UserId = _me.Id, LogDate = D(off) };
                if (off >= -1 || !Chance(0.1))
                {
                    var bed = new TimeOnly(23, 0).AddMinutes(Pick(-30, 90));
                    int minutes = Pick(340, 495);
                    log.BedTime = bed;
                    log.WakeTime = bed.AddMinutes(minutes);
                    log.SleepHours = Math.Round(minutes / 60m, 1);
                    log.SleepQuality = minutes >= 450 ? Pick(4, 5) : minutes >= 390 ? Pick(3, 4) : Pick(2, 3);
                }
                log.WaterMl = Pick(14, 25) * 100;
                if (Chance(0.65))
                {
                    log.ActivityType = OneOf(activities);
                    log.PhysicalActivityMinutes = Pick(4, 14) * 5;
                    log.ActivityCategory = "Thể thao";
                    log.ActivityStartTime = new TimeOnly(17, 30);
                }
                if (off % 3 == 0) log.WeightKg = Math.Round(55.5m - (decimal)(44 + off) / 44m * 1.4m + Pick(-2, 2) / 10m, 1);
                log.MoodRate = Pick(3, 5);
                if (Chance(0.18)) log.Notes = OneOf(lifeNotes);
                _db.LifestyleLogs.Add(log);
            }

            // Kế hoạch sinh hoạt cá nhân (LifestylePlan)
            var plan = new LifestylePlan
            {
                UserId = _me.Id,
                Name = "Lịch sinh hoạt cân bằng học tập",
                Description = "Duy trì vận động buổi sáng, uống đủ nước và đọc sách buổi tối.",
                StartDate = D(-30),
                EndDate = D(60),
                Frequency = "daily",
                IsActive = true,
                CreatedAt = _now.AddDays(-30)
            };
            _db.LifestylePlans.Add(plan);
            await Save();

            var pa1 = new LifestylePlanActivity { PlanId = plan.Id, Name = "Chạy bộ & giãn cơ buổi sáng", ScheduledTime = new TimeOnly(6, 15), DurationMinutes = 30, DaysOfWeek = "1,2,3,4,5,6", SortOrder = 1 };
            var pa2 = new LifestylePlanActivity { PlanId = plan.Id, Name = "Nghỉ giải lao mắt & uống nước", ScheduledTime = new TimeOnly(15, 0), DurationMinutes = 15, DaysOfWeek = "1,2,3,4,5,6,0", SortOrder = 2 };
            var pa3 = new LifestylePlanActivity { PlanId = plan.Id, Name = "Đọc sách & chuẩn bị ngủ sớm", ScheduledTime = new TimeOnly(22, 0), DurationMinutes = 30, DaysOfWeek = "1,2,3,4,5,6,0", SortOrder = 3 };
            _db.LifestylePlanActivities.AddRange(pa1, pa2, pa3);
            await Save();

            for (int off = -6; off <= -1; off++)
            {
                var dt = D(off);
                _db.LifestylePlanLogs.Add(new LifestylePlanLog { PlanActivityId = pa1.Id, UserId = _me.Id, CheckDate = dt, IsCompleted = true, CompletedAt = dt.ToDateTime(new TimeOnly(6, 50)) });
                _db.LifestylePlanLogs.Add(new LifestylePlanLog { PlanActivityId = pa2.Id, UserId = _me.Id, CheckDate = dt, IsCompleted = true, CompletedAt = dt.ToDateTime(new TimeOnly(15, 20)) });
            }

            for (int off = -29; off <= 0; off++)
            {
                var date = D(off);
                int tasks = Pick(1, 5), overdue = Pick(0, 1);
                int habits = _habitsDonePerDay.GetValueOrDefault(date);
                int pomos = _pomodoroPerDay.GetValueOrDefault(date);
                _db.ProductivityScores.Add(new ProductivityScore
                {
                    UserId = _me.Id, ScoreDate = date,
                    ScoreValue = Math.Clamp(45 + tasks * 7 + habits * 5 + pomos * 3 - overdue * 5 + Pick(-4, 4), 0, 100),
                    TasksCompleted = tasks, HabitsCompleted = habits, PomodorosDone = pomos, OverduePenalties = overdue,
                    CreatedAt = off == 0 ? _now : _today.AddDays(off).AddHours(23).AddMinutes(59)
                });
            }
            await Save();
        }

        private async Task SeedSystemAsync()
        {
            Notification Nt(string title, string message, string type, string? link, bool read, int hoursAgo)
                => new()
                {
                    UserId = _me.Id, Title = title, Message = message, NotificationType = type, LinkUrl = link,
                    IsRead = read, CreatedAt = _now.AddHours(-hoursAgo)
                };

            _db.Notifications.AddRange(
                Nt("Chào mừng trở lại LifeHub", "Dữ liệu học tập, công việc, tài chính, thói quen và sinh hoạt đã được đồng bộ sẵn sàng cho tài khoản của bạn.", "system", "/Dashboard", false, 1),
                Nt("Thói quen hôm nay", "Bạn đã giữ chuỗi 12 ngày với “Đọc sách 30 phút”. Hãy duy trì tiếp hôm nay nhé!", "habit_reminder", "/Habit", false, 3),
                Nt("Tiến độ mục tiêu", "Mục tiêu “Hoàn thành website portfolio” đã đạt 70%.", "goal_progress", "/Goal", true, 24),
                Nt("Gợi ý giấc ngủ", "Theo dõi giấc ngủ giúp duy trì điểm năng suất ổn định hơn.", "lifestyle", "/Lifestyle/Sleep", true, 48));

            _db.SystemLogs.AddRange(
                new SystemLog { UserId = _me.Id, Action = "login", Details = "Đăng nhập thành công.", IpAddress = "127.0.0.1", CreatedAt = _now.AddHours(-2) },
                new SystemLog { UserId = _me.Id, Action = "update", Details = "Khởi tạo đầy đủ dữ liệu các phân hệ cho tài khoản kiểm thử.", IpAddress = "127.0.0.1", CreatedAt = _now.AddHours(-1) });
            await Save();
        }
    }
}
