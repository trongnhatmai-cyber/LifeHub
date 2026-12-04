// =====================================================================================
//  LIFEHUB - DỮ LIỆU MẪU (MockData.cs)
//
//  MỤC ĐÍCH
//    Đổ dữ liệu giả vào SQL Server để xem toàn bộ web hoạt động: Học tập, Công việc, Dự án,
//    Thời gian, Tài chính, Mục tiêu, Thói quen, Sinh hoạt, Kiến thức, Thông báo, Cài đặt, AI, Báo cáo.
//
//  KHÔNG CẦN SỬA FILE NÀO KHÁC
//    File này tự gắn vào lúc ứng dụng khởi động nhờ [assembly: HostingStartup].
//    Không có file nào khác tham chiếu tới nó, nên xóa file này là build vẫn bình thường.
//
//  CÁCH DÙNG
//    1. Chép file vào dự án (đường dẫn gợi ý: LifeHub/MockData/MockData.cs) rồi chạy dự án như thường.
//    2. Lần chạy đầu tiên (môi trường Development) sẽ tự tạo dữ liệu. Trong cửa sổ log có dòng "[MockData]".
//    3. Đăng nhập:   demo@lifehub.mock   /   Demo@123456
//       (Trình duyệt phải mở bằng HTTPS vì cookie đăng nhập đặt SecurePolicy = Always.)
//
//  CÁCH XÓA DỮ LIỆU MẪU RỒI XÓA FILE (dữ liệu nằm trong database nên phải xóa dữ liệu TRƯỚC khi xóa file)
//    1. Chạy:   dotnet run --MockData:Remove=true
//       (hoặc đặt biến môi trường MockData__Remove=true). Lần chạy này xóa sạch dữ liệu mẫu rồi mở web bình thường.
//    2. Tắt ứng dụng, xóa file MockData.cs. Xong.
//
//  CÁC CÔNG TẮC (cấu hình dòng lệnh, biến môi trường hoặc appsettings)
//    MockData:Enabled=false      không tự tạo dữ liệu nữa (giữ file nhưng tạm tắt)
//    MockData:Remove=true        chỉ xóa dữ liệu mẫu
//    MockData:Reseed=true        xóa dữ liệu mẫu cũ rồi tạo lại (ngày tháng được làm mới theo hôm nay)
//    MockData:AllowNonDevelopment=true   cho phép chạy ngoài môi trường Development (mặc định KHÔNG)
//
//  NHẬN DIỆN DỮ LIỆU MẪU
//    Mọi tài khoản mẫu có email kết thúc bằng @lifehub.mock. Dữ liệu của họ bị xóa theo các tài khoản này.
//    Huy hiệu (achievements) mẫu có BadgeCode bắt đầu bằng "mock_".
//    Bảng project_roles (Manager/Member/Viewer) được dùng chung với ứng dụng nên KHÔNG bị xóa.
//
//  THAM CHIẾU DỰ PHÒNG
//    Nếu vì lý do nào đó không thấy dòng "[MockData]" trong log, thêm một dòng vào Program.cs sau app.Build():
//        await LifeHub.MockData.MockDataStartup.RunAsync(app.Services);
//    (nhớ xóa dòng này khi xóa file).
// =====================================================================================

using LifeHub.DataAccessLayer;
using LifeHub.Models;
using LifeHub.Models.AIManagement;
using LifeHub.Models.FinanceManagement;
using LifeHub.Models.GoalManagement;
using LifeHub.Models.HabitManagement;
using LifeHub.Models.KnowledgeManagement;
using LifeHub.Models.LifestyleManagement;
using LifeHub.Models.ProjectManagement;
using LifeHub.Models.StudyManagement;
using LifeHub.Models.SystemManagement;
using LifeHub.Models.TimeManagement;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Security.Cryptography;
// Namespace TaskManagement có lớp "Task" trùng tên System.Threading.Tasks.Task, nên chỉ khai báo bí danh từng lớp.
using TaskEntity = LifeHub.Models.TaskManagement.Task;
using TaskCategory = LifeHub.Models.TaskManagement.TaskCategory;
using TaskComment = LifeHub.Models.TaskManagement.TaskComment;
using TaskTag = LifeHub.Models.TaskManagement.TaskTag;
using Tag = LifeHub.Models.TaskManagement.Tag;

// Auto-startup mock seeding disabled so mock accounts do not regenerate automatically.
// [assembly: HostingStartup(typeof(LifeHub.MockData.MockDataStartup))]

namespace LifeHub.MockData;

/// <summary>Điểm gắn tự động vào ứng dụng (không cần sửa Program.cs).</summary>
public class MockDataStartup : IHostingStartup
{
    public void Configure(IWebHostBuilder builder)
        => builder.ConfigureServices(services => services.AddHostedService<MockDataHostedService>());

    /// <summary>Chạy thủ công (chỉ dùng cho cách dự phòng ghi ở đầu file).</summary>
    public static async Task RunAsync(IServiceProvider services, CancellationToken ct = default)
    {
        var config = services.GetRequiredService<IConfiguration>();
        var env = services.GetRequiredService<IHostEnvironment>();
        var log = services.GetRequiredService<ILoggerFactory>().CreateLogger("MockData");

        bool remove = config.GetValue<bool>("MockData:Remove");
        bool reseed = config.GetValue<bool>("MockData:Reseed");
        bool enabled = config.GetValue("MockData:Enabled", false);

        if (!env.IsDevelopment() && !config.GetValue<bool>("MockData:AllowNonDevelopment"))
        {
            log.LogInformation("[MockData] Bỏ qua vì không phải môi trường Development.");
            return;
        }
        if (!enabled && !remove && !reseed) return;

        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        if ((await db.Database.GetPendingMigrationsAsync(ct)).Any())
        {
            log.LogInformation("[MockData] Đang áp dụng migration còn thiếu...");
            await db.Database.MigrateAsync(ct);
        }

        if (remove || reseed)
        {
            int removed = await MockDataSeeder.RemoveAsync(db, ct);
            log.LogInformation("[MockData] Đã xóa dữ liệu mẫu ({Count} tài khoản mẫu). Bây giờ có thể xóa file MockData.cs.", removed);
            if (remove && !reseed) return;
        }

        if (await db.Users.AnyAsync(u => u.Email == MockDataSeeder.DemoEmail, ct))
        {
            log.LogInformation("[MockData] Dữ liệu mẫu đã có sẵn. Đăng nhập: {Email} / {Password}", MockDataSeeder.DemoEmail, MockDataSeeder.DemoPassword);
            return;
        }

        log.LogInformation("[MockData] Đang tạo dữ liệu mẫu...");
        await new MockDataSeeder(db, ct).SeedAsync();
        log.LogInformation("[MockData] Xong. Đăng nhập: {Email} / {Password}", MockDataSeeder.DemoEmail, MockDataSeeder.DemoPassword);
    }
}

/// <summary>Chạy lúc khởi động. Mọi lỗi chỉ được ghi log, không làm sập ứng dụng.</summary>
public class MockDataHostedService : IHostedService
{
    private readonly IServiceProvider _services;
    private readonly ILogger<MockDataHostedService> _log;

    public MockDataHostedService(IServiceProvider services, ILogger<MockDataHostedService> log)
    {
        _services = services;
        _log = log;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            await MockDataStartup.RunAsync(_services, cancellationToken);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "[MockData] Không tạo được dữ liệu mẫu. Ứng dụng vẫn chạy bình thường.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

public partial class MockDataSeeder
{
    public const string MockDomain = "@lifehub.mock";
    public const string DemoEmail = "demo@lifehub.mock";
    public const string DemoPassword = "Demo@123456";

    private readonly ApplicationDbContext _db;
    private readonly CancellationToken _ct;
    private readonly DateTime _now = DateTime.Now;
    private readonly DateTime _today = DateTime.Today;
    private readonly Random _rng = new(20261129);
    private readonly PasswordHasher<User> _hasher = new();

    public MockDataSeeder(ApplicationDbContext db, CancellationToken ct)
    {
        _db = db;
        _ct = ct;
    }

    // ------------------------------------------------------------------ XÓA DỮ LIỆU MẪU
    /// <summary>Xóa toàn bộ dữ liệu của các tài khoản @lifehub.mock theo thứ tự khóa ngoại. Trả về số tài khoản mẫu đã xóa.</summary>
    public static async Task<int> RemoveAsync(ApplicationDbContext db, CancellationToken ct)
    {
        var ids = await db.Users.Where(u => u.Email.EndsWith(MockDomain)).Select(u => u.Id).ToListAsync(ct);
        if (ids.Count == 0)
        {
            // Vẫn dọn huy hiệu mẫu nếu còn sót.
            await db.UserAchievements.Where(x => db.Achievements.Any(a => a.Id == x.AchievementId && a.BadgeCode.StartsWith("mock_"))).ExecuteDeleteAsync(ct);
            await db.Achievements.Where(a => a.BadgeCode.StartsWith("mock_")).ExecuteDeleteAsync(ct);
            return 0;
        }

        // AI
        await db.AiMessages.Where(m => db.AiConversations.Any(c => c.Id == m.ConversationId && ids.Contains(c.UserId))).ExecuteDeleteAsync(ct);
        await db.AiConversations.Where(c => ids.Contains(c.UserId)).ExecuteDeleteAsync(ct);

        // Sinh hoạt
        await db.UserAchievements.Where(x => ids.Contains(x.UserId)).ExecuteDeleteAsync(ct);
        await db.UserAchievements.Where(x => db.Achievements.Any(a => a.Id == x.AchievementId && a.BadgeCode.StartsWith("mock_"))).ExecuteDeleteAsync(ct);
        await db.Achievements.Where(a => a.BadgeCode.StartsWith("mock_")).ExecuteDeleteAsync(ct);
        await db.ProductivityScores.Where(x => ids.Contains(x.UserId)).ExecuteDeleteAsync(ct);
        await db.LifestyleLogs.Where(x => ids.Contains(x.UserId)).ExecuteDeleteAsync(ct);

        // Kiến thức
        await db.SharedItems.Where(x => ids.Contains(x.OwnerId) || ids.Contains(x.SharedWithUserId)).ExecuteDeleteAsync(ct);
        await db.NoteTags.Where(nt => db.Notes.Any(n => n.Id == nt.NoteId && ids.Contains(n.UserId))).ExecuteDeleteAsync(ct);
        await db.Notes.Where(n => ids.Contains(n.UserId)).ExecuteDeleteAsync(ct);
        await db.Documents.Where(d => ids.Contains(d.UserId)).ExecuteDeleteAsync(ct);
        await db.NoteCategories.Where(c => ids.Contains(c.UserId)).ExecuteDeleteAsync(ct);

        // Thói quen
        await db.HabitLogs.Where(l => db.Habits.Any(h => h.Id == l.HabitId && ids.Contains(h.UserId))).ExecuteDeleteAsync(ct);
        await db.Habits.Where(h => ids.Contains(h.UserId)).ExecuteDeleteAsync(ct);

        // Hệ thống
        await db.Reminders.Where(x => ids.Contains(x.UserId)).ExecuteDeleteAsync(ct);
        await db.Notifications.Where(x => ids.Contains(x.UserId)).ExecuteDeleteAsync(ct);
        await db.SystemLogs.Where(x => x.UserId.HasValue && ids.Contains(x.UserId.Value)).ExecuteDeleteAsync(ct);
        await db.UserTokens.Where(x => ids.Contains(x.UserId)).ExecuteDeleteAsync(ct);
        await db.UserSettings.Where(x => ids.Contains(x.UserId)).ExecuteDeleteAsync(ct);

        // Tài chính
        await db.Transactions.Where(x => ids.Contains(x.UserId)).ExecuteDeleteAsync(ct);
        await db.Budgets.Where(x => ids.Contains(x.UserId)).ExecuteDeleteAsync(ct);
        await db.SavingsGoals.Where(x => ids.Contains(x.UserId)).ExecuteDeleteAsync(ct);
        await db.Wallets.Where(x => ids.Contains(x.UserId)).ExecuteDeleteAsync(ct);
        await db.Categories.Where(x => x.UserId.HasValue && ids.Contains(x.UserId.Value)).ExecuteDeleteAsync(ct);

        // Thời gian
        await db.PomodoroSessions.Where(x => ids.Contains(x.UserId)).ExecuteDeleteAsync(ct);
        await db.Events.Where(x => ids.Contains(x.UserId)).ExecuteDeleteAsync(ct);

        // Công việc
        var taskIds = db.Tasks.Where(t => ids.Contains(t.UserId) || (t.AssignedTo.HasValue && ids.Contains(t.AssignedTo.Value))).Select(t => t.Id);
        await db.TaskComments.Where(c => ids.Contains(c.UserId) || taskIds.Contains(c.TaskId)).ExecuteDeleteAsync(ct);
        await db.TaskTags.Where(tt => taskIds.Contains(tt.TaskId)).ExecuteDeleteAsync(ct);
        await db.Tasks.Where(t => ids.Contains(t.UserId) || (t.AssignedTo.HasValue && ids.Contains(t.AssignedTo.Value))).ExecuteDeleteAsync(ct);
        await db.Tags.Where(t => ids.Contains(t.UserId)).ExecuteDeleteAsync(ct);
        await db.TaskCategories.Where(c => ids.Contains(c.UserId)).ExecuteDeleteAsync(ct);

        // Mục tiêu
        await db.KeyResults.Where(k => db.Goals.Any(g => g.Id == k.GoalId && ids.Contains(g.UserId))).ExecuteDeleteAsync(ct);
        await db.Goals.Where(g => ids.Contains(g.UserId)).ExecuteDeleteAsync(ct);

        // Dự án
        var projectIds = db.Projects.Where(p => ids.Contains(p.CreatedBy)).Select(p => p.Id);
        await db.ProjectActivities.Where(a => ids.Contains(a.UserId) || projectIds.Contains(a.ProjectId)).ExecuteDeleteAsync(ct);
        await db.ProjectInvitations.Where(i => projectIds.Contains(i.ProjectId) || ids.Contains(i.InvitedBy) || (i.InvitedUserId.HasValue && ids.Contains(i.InvitedUserId.Value))).ExecuteDeleteAsync(ct);
        await db.ProjectMilestones.Where(m => projectIds.Contains(m.ProjectId)).ExecuteDeleteAsync(ct);
        await db.ProjectMembers.Where(m => projectIds.Contains(m.ProjectId) || ids.Contains(m.UserId)).ExecuteDeleteAsync(ct);
        await db.Projects.Where(p => ids.Contains(p.CreatedBy)).ExecuteDeleteAsync(ct);

        // Học tập
        await db.Assignments.Where(a => db.Courses.Any(c => c.Id == a.CourseId && ids.Contains(c.UserId))).ExecuteDeleteAsync(ct);
        await db.CourseSchedules.Where(s => db.Courses.Any(c => c.Id == s.CourseId && ids.Contains(c.UserId))).ExecuteDeleteAsync(ct);
        await db.Courses.Where(c => ids.Contains(c.UserId)).ExecuteDeleteAsync(ct);
        await db.Semesters.Where(s => ids.Contains(s.UserId)).ExecuteDeleteAsync(ct);

        // Tài khoản
        await db.Users.Where(u => ids.Contains(u.Id)).ExecuteDeleteAsync(ct);
        return ids.Count;
    }

    // ------------------------------------------------------------------ TẠO DỮ LIỆU MẪU
    public async Task SeedAsync()
    {
        await SeedUsersAsync();
        await SeedStudyAsync();
        await SeedGoalsAsync();
        await SeedProjectsAndTasksAsync();
        await SeedTimeAsync();
        await SeedHabitsAsync();
        await SeedFinanceAsync();
        await SeedKnowledgeAsync();
        await SeedLifestyleAsync();
        await SeedSystemAsync();
        await SeedAiAsync();
    }

    // ------------------------------------------------------------------ TIỆN ÍCH CHUNG
    private async Task Save() { await _db.SaveChangesAsync(_ct); }

    /// <summary>Thời điểm = hôm nay + số ngày lệch, tại giờ:phút.</summary>
    private DateTime At(int day, int hour = 9, int minute = 0) => _today.AddDays(day).AddHours(hour).AddMinutes(minute);
    private DateOnly D(int day) => DateOnly.FromDateTime(_today.AddDays(day));
    private static TimeSpan Ts(int hour, int minute = 0) => new(hour, minute, 0);
    private int Pick(int min, int max) => _rng.Next(min, max + 1);
    private T OneOf<T>(params T[] items) => items[_rng.Next(items.Length)];
    private bool Chance(double p) => _rng.NextDouble() < p;
    /// <summary>Số tiền ngẫu nhiên làm tròn theo bước (VND).</summary>
    private decimal Money(int lo, int hi, int step) => _rng.Next(lo / step, hi / step + 1) * (decimal)step;

    private static string SemName(DateOnly start)
    {
        int academicYear = start.Month >= 8 ? start.Year : start.Year - 1;
        int term = start.Month >= 8 ? 1 : 2;
        return $"Học kỳ {term} năm học {academicYear}-{academicYear + 1}";
    }

    // ------------------------------------------------------------------ 1. TÀI KHOẢN
    private User _me = null!, _binh = null!, _chi = null!, _dung = null!;

    private User MakeUser(string email, string name, string? phone, int createdDaysAgo)
    {
        var user = new User
        {
            Email = email,
            FullName = name,
            PhoneNumber = phone,
            Role = UserRole.User,
            EmailVerified = true,
            Active = true,
            CreatedAt = _now.AddDays(-createdDaysAgo),
            LastLoginAt = _now.AddHours(-2)
        };
        user.PasswordHash = _hasher.HashPassword(user, DemoPassword);
        return user;
    }

    private async Task SeedUsersAsync()
    {
        _me = MakeUser(DemoEmail, "Nguyễn Minh Anh", "0901234567", 120);
        _binh = MakeUser("binh.tran" + MockDomain, "Trần Quốc Bình", "0912345678", 110);
        _chi = MakeUser("chi.le" + MockDomain, "Lê Thảo Chi", "0923456789", 100);
        _dung = MakeUser("dung.pham" + MockDomain, "Phạm Đức Dũng", null, 90);
        _db.Users.AddRange(_me, _binh, _chi, _dung);
        await Save();

        foreach (var u in new[] { _me, _binh, _chi, _dung })
        {
            _db.UserSettings.Add(new UserSettings
            {
                UserId = u.Id,
                ThemeMode = "light",
                Language = "vi",
                Timezone = "Asia/Ho_Chi_Minh",
                VisibleModules = null,          // null = hiện tất cả mục ở thanh bên
                PomodoroWorkMin = 25,
                PomodoroBreakMin = 5,
                PomodoroLongBreakMin = 15,
                NotifyEmail = true,
                NotifyPush = true
            });
        }
        await Save();
    }
}

// =====================================================================================
//  2. HỌC TẬP + 3. MỤC TIÊU
// =====================================================================================
public partial class MockDataSeeder
{
    private Semester _curSem = null!;
    private readonly Dictionary<string, Course> _courses = new();
    private readonly List<CourseSchedule> _schedules = new();

    private int CourseId(string code) => _courses[code].Id;

    private async Task SeedStudyAsync()
    {
        var prevStart = D(-230);
        var curStart = D(-70);
        var prev = new Semester { UserId = _me.Id, Name = SemName(prevStart), StartDate = prevStart, EndDate = D(-130), IsCurrent = false };
        _curSem = new Semester { UserId = _me.Id, Name = SemName(curStart), StartDate = curStart, EndDate = D(75), IsCurrent = true };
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

        // ----- Thời khóa biểu (DayOfWeek: 0 = Chủ nhật ... 6 = Thứ bảy). Cố ý để EN201 thứ Sáu trùng giờ với CS305 để thấy cảnh báo trùng lịch.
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

        // ----- Bài tập và kỳ thi
        Assignment A(string code, string title, string type, int dueDay, int hour, int minute, int weight,
                     decimal? score, bool submitted, int? duration = null, string? location = null, string? notes = null)
            => new()
            {
                CourseId = CourseId(code), Title = title, AssignmentType = type, DueDate = At(dueDay, hour, minute),
                WeightPercent = weight, Score = score, MaxScore = 10m, IsSubmitted = submitted || score.HasValue,
                DurationMinutes = duration, Location = location, Notes = notes
            };

        _db.Assignments.AddRange(
            // CS201
            A("CS201", "Quiz 1: Mảng và danh sách liên kết", "quiz", -40, 9, 0, 10, 9.0m, true),
            A("CS201", "Bài tập 1: Cài đặt Stack và Queue", "assignment", -28, 23, 59, 10, 8.5m, true),
            A("CS201", "Bài tập 2: Cây nhị phân tìm kiếm", "assignment", -12, 23, 59, 10, 7.5m, true),
            A("CS201", "Bài tập 3: Duyệt đồ thị BFS/DFS", "assignment", -2, 23, 59, 10, null, false, notes: "Nộp qua LMS, kèm file báo cáo PDF."),
            A("CS201", "Thi giữa kỳ", "midterm", 9, 13, 0, 30, null, false, 90, "Phòng A2-301", "Phạm vi: chương 1 đến 5."),
            A("CS201", "Thi cuối kỳ", "final", 48, 7, 30, 40, null, false, 120, "Hội trường B"),
            // CS305
            A("CS305", "Bài tập lớn: Thiết kế ERD", "assignment", -20, 23, 59, 15, 7.5m, true),
            A("CS305", "Quiz SQL cơ bản", "quiz", -9, 9, 0, 10, 8.0m, true),
            A("CS305", "Bài tập 2: Truy vấn nâng cao", "assignment", -1, 23, 59, 10, null, true, notes: "Đã nộp, đang chờ chấm."),
            A("CS305", "Đồ án: Hệ thống quản lý thư viện", "project", 21, 23, 59, 25, null, false, notes: "Làm nhóm 3 người."),
            A("CS305", "Thi cuối kỳ", "final", 52, 9, 0, 40, null, false, 90, "Phòng B1-204"),
            // MA102
            A("MA102", "Quiz 1: Giới hạn nhiều biến", "quiz", -35, 9, 0, 10, 6.5m, true),
            A("MA102", "Thi giữa kỳ", "midterm", -14, 7, 30, 30, 7.0m, true, 90, "Phòng C3-105"),
            A("MA102", "Bài tập tích phân bội", "assignment", 3, 23, 59, 10, null, false),
            A("MA102", "Quiz 2: Tích phân đường", "quiz", 16, 9, 0, 10, null, false),
            A("MA102", "Thi cuối kỳ", "final", 45, 13, 0, 50, null, false, 120, "Hội trường A"),
            // EN201
            A("EN201", "Thuyết trình nhóm: Công nghệ AI", "project", -18, 9, 0, 20, 8.0m, true),
            A("EN201", "Bài viết luận (Essay)", "assignment", -1, 23, 59, 15, null, false),
            A("EN201", "Quiz từ vựng chuyên ngành", "quiz", 5, 13, 0, 10, null, false),
            A("EN201", "Thi cuối kỳ", "final", 50, 7, 30, 40, null, false, 60, "Phòng máy C2"),
            // SE310
            A("SE310", "Bài tập: Use case và SRS", "assignment", -25, 23, 59, 10, 9.0m, true),
            A("SE310", "Quiz UML", "quiz", 7, 9, 0, 10, null, false),
            A("SE310", "Đồ án nhóm: Ứng dụng quản lý", "project", 24, 23, 59, 40, null, false, notes: "Nộp mã nguồn và demo."),
            A("SE310", "Thi cuối kỳ", "final", 55, 13, 0, 40, null, false, 90, "Phòng A1-402"),
            // Học kỳ trước (đã hoàn thành)
            A("CS101", "Bài tập lớn", "project", -150, 23, 59, 50, 8.6m, true),
            A("CS101", "Thi cuối kỳ", "final", -140, 7, 30, 50, 8.8m, true, 90, "Hội trường A"),
            A("MA101", "Bài tập cuối kỳ", "assignment", -145, 23, 59, 40, 8.2m, true),
            A("MA101", "Thi cuối kỳ", "final", -135, 13, 0, 60, 7.0m, true, 120, "Hội trường B"));

        // ----- Tài liệu học tập (liên kết ngoài, không cần file thật)
        Document Doc(string code, string name, string kind, string url, int? sizeKb, string? note, int daysAgo)
            => new()
            {
                UserId = _me.Id, CourseId = CourseId(code), FileName = name, FileType = kind, FilePath = url,
                FileSizeKb = sizeKb, Description = note, UploadedAt = _now.AddDays(-daysAgo)
            };
        _db.Documents.AddRange(
            Doc("CS201", "Slide chương 3 - Cây nhị phân.pdf", "pdf", "https://example.com/mock/cs201-chuong3.pdf", 2480, "Bài giảng tuần 6", 30),
            Doc("CS201", "Visualgo - minh họa thuật toán", "link", "https://visualgo.net/", null, "Trang mô phỏng giải thuật", 25),
            Doc("CS201", "Đề thi giữa kỳ các năm trước.pdf", "pdf", "https://example.com/mock/cs201-de-thi.pdf", 1320, null, 6),
            Doc("CS305", "Slide chuẩn hóa dữ liệu.pptx", "slide", "https://example.com/mock/cs305-chuan-hoa.pptx", 3640, "Tuần 5", 22),
            Doc("CS305", "Video: JOIN trong SQL", "video", "https://www.youtube.com/watch?v=mock-sql-join", null, "Xem trước buổi thực hành", 15),
            Doc("MA102", "Bảng công thức tích phân bội.pdf", "pdf", "https://example.com/mock/ma102-cong-thuc.pdf", 780, null, 18),
            Doc("EN201", "Danh sách từ vựng Technology.pdf", "pdf", "https://example.com/mock/en201-vocab.pdf", 540, "Unit 3 và 4", 12),
            Doc("SE310", "Mẫu tài liệu SRS (IEEE 830).pdf", "pdf", "https://example.com/mock/se310-srs-mau.pdf", 960, null, 40),
            Doc("SE310", "Slide UML và Use Case.pptx", "slide", "https://example.com/mock/se310-uml.pptx", 4120, null, 20));
        await Save();
    }

    // -------------------------------------------------------------------------------- MỤC TIÊU
    private readonly Dictionary<string, Goal> _goals = new();
    private int GoalId(string key) => _goals[key].Id;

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

        KeyResult K(string goal, string title, decimal target, decimal current, string unit)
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
}

// =====================================================================================
//  4. DỰ ÁN + 5. CÔNG VIỆC
// =====================================================================================
public partial class MockDataSeeder
{
    private ProjectRole _roleManager = null!, _roleMember = null!, _roleViewer = null!;
    private readonly Dictionary<string, Project> _projects = new();
    private readonly Dictionary<string, ProjectMilestone> _milestones = new();
    private readonly Dictionary<string, TaskCategory> _taskCats = new();
    private readonly Dictionary<string, Tag> _tags = new();
    private ProjectInvitation _inviteToMe = null!;

    // Công việc được nhắc tới ở các phân hệ khác (lịch, pomodoro, nhắc việc).
    private TaskEntity _tBfs = null!, _tMid = null!, _tSlide = null!, _tEmail = null!, _tFee = null!, _tReview = null!, _tDash = null!, _tCode = null!;
    private readonly List<TaskEntity> _focusTasks = new();

    private async Task<ProjectRole> EnsureRole(string name, string desc, bool isDefault)
    {
        var role = await _db.ProjectRoles.FirstOrDefaultAsync(r => r.Name == name, _ct);
        if (role != null) return role;
        role = new ProjectRole { Name = name, Description = desc, IsDefault = isDefault, CreatedAt = _now };
        _db.ProjectRoles.Add(role);
        await Save();
        return role;
    }

    private void P(string key, User creator, string name, string desc, int startDay, int? dueDay, string status, int progress, string color)
    {
        _projects[key] = new Project
        {
            CreatedBy = creator.Id, Name = name, Description = desc, StartDate = D(startDay),
            DueDate = dueDay.HasValue ? D(dueDay.Value) : null, Status = status, ProgressPercent = progress,
            Color = color, CreatedAt = _now.AddDays(startDay), UpdatedAt = _now.AddHours(-Pick(1, 40))
        };
    }

    private void M(string project, User user, ProjectRole role, int joinedDaysAgo)
        => _db.ProjectMembers.Add(new ProjectMember
        {
            ProjectId = _projects[project].Id, UserId = user.Id, ProjectRoleId = role.Id, JoinedAt = _now.AddDays(-joinedDaysAgo)
        });

    private void Ms(string key, string project, string title, int dueDay, bool done)
    {
        var m = new ProjectMilestone { ProjectId = _projects[project].Id, Title = title, DueDate = D(dueDay), IsCompleted = done };
        _milestones[key] = m;
        _db.ProjectMilestones.Add(m);
    }

    private void Act(string project, User user, string action, string detail, int hoursAgo, string? targetType = null, int? targetId = null)
        => _db.ProjectActivities.Add(new ProjectActivity
        {
            ProjectId = _projects[project].Id, UserId = user.Id, Action = action, Detail = detail,
            TargetType = targetType, TargetId = targetId, CreatedAt = _now.AddHours(-hoursAgo)
        });

    /// <summary>Tạo công việc và đưa vào DbContext. Muốn tạo việc con thì phải lưu việc cha trước để có Id.</summary>
    private TaskEntity Tk(User creator, string title, string status, string priority, DateTime? deadline,
        User? assignee = null, string? project = null, TaskEntity? parent = null, string? goal = null, string? course = null,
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
            UserId = creator.Id,
            AssignedTo = assignee?.Id,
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

    private void Comment(TaskEntity task, User user, string text, int hoursAgo)
        => _db.TaskComments.Add(new TaskComment { TaskId = task.Id, UserId = user.Id, Content = text, CreatedAt = _now.AddHours(-hoursAgo) });

    private void TagIt(TaskEntity task, params string[] names)
    {
        foreach (var name in names)
            _db.TaskTags.Add(new TaskTag { TaskId = task.Id, TagId = _tags[name].Id });
    }

    private async Task SeedProjectsAndTasksAsync()
    {
        // ----- Vai trò dự án (dùng chung toàn hệ thống nên chỉ tạo khi chưa có)
        _roleManager = await EnsureRole("Manager", "Quản lý toàn bộ dự án.", false);
        _roleMember = await EnsureRole("Member", "Tạo và cập nhật nhiệm vụ.", true);
        _roleViewer = await EnsureRole("Viewer", "Chỉ xem nội dung dự án.", false);

        // ----- Dự án
        P("portfolio", _me, "Website portfolio cá nhân", "Thiết kế và xây dựng website giới thiệu bản thân, dự án và kỹ năng.", -30, 30, "running", 55, "#2563eb");
        P("se310", _me, "Đồ án Công nghệ phần mềm", "Ứng dụng quản lý học tập theo nhóm cho môn SE310.", -40, 24, "running", 40, "#7c3aed");
        P("marketing", _chi, "Chiến dịch Marketing Q4", "Chiến dịch Black Friday cho cửa hàng của nhóm.", -25, 20, "running", 65, "#ea580c");
        P("booking", _binh, "Ra mắt ứng dụng đặt lịch", "Ứng dụng đặt lịch hẹn cho tiệm cắt tóc.", -5, 90, "planning", 5, "#0891b2");
        P("archive", _me, "Dọn dẹp tài liệu năm trước", "Sắp xếp và lưu trữ tài liệu học tập của năm trước.", -90, -30, "completed", 100, "#16a34a");
        P("dalat", _me, "Chuyến đi Đà Lạt", "Lên kế hoạch chuyến đi cuối năm cùng bạn bè.", -20, 45, "paused", 20, "#db2777");
        _db.Projects.AddRange(_projects.Values);
        await Save();

        // ----- Thành viên (người tạo dự án cũng được thêm làm Manager để hiện trong danh sách nhóm)
        M("portfolio", _me, _roleManager, 30); M("portfolio", _binh, _roleMember, 28); M("portfolio", _chi, _roleViewer, 25);
        M("se310", _me, _roleManager, 40); M("se310", _binh, _roleMember, 38); M("se310", _chi, _roleMember, 38); M("se310", _dung, _roleMember, 35);
        M("marketing", _chi, _roleManager, 25); M("marketing", _me, _roleMember, 24); M("marketing", _binh, _roleMember, 24);
        M("booking", _binh, _roleManager, 5);
        M("archive", _me, _roleManager, 90);
        M("dalat", _me, _roleManager, 20); M("dalat", _dung, _roleMember, 18);

        // ----- Lời mời: một lời mời gửi cho tài khoản demo (để thử nút Chấp nhận/Từ chối) và một lời mời đã chấp nhận trước đó.
        _inviteToMe = new ProjectInvitation
        {
            ProjectId = _projects["booking"].Id, InvitedBy = _binh.Id, InvitedUserId = _me.Id, InvitedEmail = _me.Email,
            ProjectRoleId = _roleMember.Id, Token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),
            Status = "pending", CreatedAt = _now.AddHours(-5), ExpiresAt = _now.AddDays(7)
        };
        _db.ProjectInvitations.AddRange(
            _inviteToMe,
            new ProjectInvitation
            {
                ProjectId = _projects["portfolio"].Id, InvitedBy = _me.Id, InvitedUserId = null, InvitedEmail = "khach.moi" + MockDomain,
                ProjectRoleId = _roleViewer.Id, Token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),
                Status = "pending", CreatedAt = _now.AddDays(-1), ExpiresAt = _now.AddDays(6)
            },
            new ProjectInvitation
            {
                ProjectId = _projects["se310"].Id, InvitedBy = _me.Id, InvitedUserId = _dung.Id, InvitedEmail = _dung.Email,
                ProjectRoleId = _roleMember.Id, Token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),
                Status = "accepted", CreatedAt = _now.AddDays(-36), ExpiresAt = _now.AddDays(-29), RespondedAt = _now.AddDays(-35)
            });

        // ----- Cột mốc
        Ms("pf1", "portfolio", "Hoàn thành thiết kế wireframe", -20, true);
        Ms("pf2", "portfolio", "Code xong giao diện chính", 10, false);
        Ms("pf3", "portfolio", "Ra mắt website", 30, false);
        Ms("se1", "se310", "Nộp tài liệu SRS", -30, true);
        Ms("se2", "se310", "Demo bản alpha cho giảng viên", 10, false);
        Ms("se3", "se310", "Bảo vệ đồ án", 24, false);
        Ms("mk1", "marketing", "Chốt nội dung chiến dịch", -10, true);
        Ms("mk2", "marketing", "Bắt đầu chạy quảng cáo", 5, false);
        Ms("mk3", "marketing", "Kết thúc chiến dịch Black Friday", 20, false);
        Ms("bk1", "booking", "Chốt phạm vi dự án", 14, false);
        Ms("ar1", "archive", "Phân loại xong tài liệu", -40, true);
        Ms("dl1", "dalat", "Chốt ngày đi và số người", 10, false);
        await Save();

        // ----- Danh mục và thẻ công việc
        TaskCategory Cat(string name, string desc, string color, string icon)
        {
            var c = new TaskCategory { UserId = _me.Id, Name = name, Description = desc, Color = color, Icon = icon };
            _taskCats[name] = c;
            return c;
        }
        _db.TaskCategories.AddRange(
            Cat("Học tập", "Bài tập, ôn thi và tài liệu môn học.", "#3B82F6", "book"),
            Cat("Công việc", "Việc nhóm, họp hành và công việc làm thêm.", "#F59E0B", "briefcase"),
            Cat("Cá nhân", "Việc nhà, mua sắm và các việc lặt vặt.", "#EC4899", "heart"),
            Cat("Sức khỏe", "Tập luyện, khám bệnh và nghỉ ngơi.", "#10B981", "heart"),
            Cat("Mục tiêu", "Việc gắn với mục tiêu dài hạn.", "#8B5CF6", "target"),
            Cat("Quan trọng", "Việc không được bỏ lỡ.", "#EF4444", "star"));

        Tag TagOf(string name, string color)
        {
            var t = new Tag { UserId = _me.Id, Name = name, Color = color };
            _tags[name] = t;
            return t;
        }
        _db.Tags.AddRange(
            TagOf("gấp", "#ef4444"), TagOf("ôn thi", "#2563eb"), TagOf("họp", "#f59e0b"),
            TagOf("mua sắm", "#db2777"), TagOf("sức khỏe", "#10b981"), TagOf("ý tưởng", "#8b5cf6"));
        await Save();

        // ----- Công việc cá nhân
        _tBfs = Tk(_me, "Làm Bài tập 3: Duyệt đồ thị BFS/DFS", "in_progress", "urgent", At(0, 22), course: "CS201", category: "Học tập", goal: "gpa",
            desc: "Cài đặt BFS/DFS bằng C++ và viết báo cáo ngắn kèm ví dụ minh họa.", est: 120);
        Tk(_me, "Mua đồ ăn cho cả tuần", "todo", "low", At(0, 18), category: "Cá nhân", est: 60);
        var tCv = Tk(_me, "Gửi CV cho công ty thực tập", "todo", "high", At(0, 17), category: "Mục tiêu", goal: "portfolio", est: 45,
            desc: "Cập nhật CV, viết thư xin việc và gửi cho 3 công ty.");
        _tMid = Tk(_me, "Ôn tập giữa kỳ Cấu trúc dữ liệu", "in_progress", "high", At(7, 20), course: "CS201", category: "Học tập", goal: "gpa",
            desc: "Ôn chương 1 đến 5 và làm lại đề các năm trước.", est: 240, sort: 1);
        _tSlide = Tk(_me, "Chuẩn bị slide thuyết trình SE310", "todo", "medium", At(4, 20), course: "SE310", category: "Học tập", est: 150);
        Tk(_me, "Đăng ký khám sức khỏe định kỳ", "todo", "low", At(10, 12), category: "Sức khỏe", goal: "weight");
        var tBill = Tk(_me, "Đóng tiền điện nước", "todo", "medium", At(2, 17), category: "Cá nhân", recur: "FREQ=MONTHLY");
        Tk(_me, "Trả sách thư viện", "todo", "high", At(-3, 17), category: "Cá nhân");
        _tFee = Tk(_me, "Nộp học phí học kỳ", "in_progress", "urgent", At(-1, 16), category: "Quan trọng");
        _tReview = Tk(_me, "Bản nháp báo cáo CSDL", "review", "medium", At(6, 20), course: "CS305", category: "Học tập", est: 180);
        Tk(_me, "Ôn từ vựng IELTS chủ đề Technology", "todo", "medium", At(3, 21), category: "Học tập", goal: "ielts", est: 45, recur: "FREQ=WEEKLY");
        Tk(_me, "Chạy bộ 5 km buổi sáng", "todo", "medium", At(1, 6), category: "Sức khỏe", goal: "weight", est: 40, recur: "FREQ=DAILY");
        Tk(_me, "Viết bài blog chia sẻ về cây nhị phân", "todo", "low", At(12, 21), category: "Mục tiêu", goal: "portfolio", est: 120);
        Tk(_me, "Mua quà sinh nhật cho Bình", "todo", "medium", At(5, 18), category: "Cá nhân");
        var tDone1 = Tk(_me, "Ôn Quiz SQL cơ bản", "done", "high", At(-9, 8), course: "CS305", category: "Học tập");
        Tk(_me, "Đặt lịch họp nhóm đồ án", "done", "medium", At(-4, 12), category: "Công việc");
        Tk(_me, "Hoàn thành slide giới thiệu bản thân", "done", "low", At(-6, 20), category: "Mục tiêu", goal: "portfolio");
        Tk(_me, "Giặt và dọn phòng", "done", "low", At(-2, 10), category: "Cá nhân");
        Tk(_me, "Viết nhật ký tuần", "done", "low", At(-1, 21), category: "Cá nhân");
        Tk(_me, "Nộp Bài tập 2: Cây nhị phân tìm kiếm", "done", "high", At(-12, 23), course: "CS201", category: "Học tập");
        Tk(_me, "Làm bài tập tích phân đường", "done", "medium", At(-3, 20), course: "MA102", category: "Học tập");
        Tk(_me, "Mua sách tham khảo Giải tích", "done", "low", At(-5, 17), category: "Cá nhân");
        Tk(_me, "Chạy bộ 3 km làm quen", "done", "low", At(-7, 6), category: "Sức khỏe", goal: "weight");
        Tk(_me, "Đăng ký môn học học kỳ này", "done", "high", At(-60, 9), category: "Học tập");

        // ----- Công việc trong dự án
        // Website portfolio
        Tk(_me, "Thiết kế wireframe trang chủ", "done", "high", At(-22, 17), assignee: _me, project: "portfolio");
        Tk(_me, "Chọn bộ màu và font chữ", "done", "medium", At(-18, 17), assignee: _binh, project: "portfolio");
        _tCode = Tk(_me, "Code giao diện trang Giới thiệu", "in_progress", "high", At(5, 18), assignee: _binh, project: "portfolio", est: 240);
        Tk(_me, "Viết nội dung mục Dự án nổi bật", "in_progress", "medium", At(9, 20), assignee: _me, project: "portfolio", est: 180);
        Tk(_me, "Kiểm thử trên thiết bị di động", "review", "high", At(12, 17), assignee: _binh, project: "portfolio");
        Tk(_me, "Tối ưu hiệu năng và SEO", "todo", "medium", At(20, 17), assignee: _me, project: "portfolio");
        Tk(_me, "Triển khai lên hosting", "todo", "low", At(28, 17), assignee: _binh, project: "portfolio");
        // Đồ án Công nghệ phần mềm
        Tk(_me, "Khảo sát yêu cầu và viết SRS", "done", "high", At(-30, 17), assignee: _me, project: "se310");
        Tk(_me, "Thiết kế CSDL (ERD)", "done", "high", At(-20, 17), assignee: _binh, project: "se310");
        Tk(_me, "Dựng khung dự án ASP.NET MVC", "in_progress", "high", At(6, 17), assignee: _dung, project: "se310", est: 300);
        Tk(_me, "Xây dựng module Đăng nhập/Đăng ký", "review", "high", At(3, 17), assignee: _chi, project: "se310");
        _tDash = Tk(_me, "Thiết kế giao diện Dashboard", "in_progress", "medium", At(8, 17), assignee: _me, project: "se310");
        Tk(_me, "Nộp bản đặc tả kỹ thuật cho giảng viên", "todo", "urgent", At(-1, 17), assignee: _me, project: "se310");
        Tk(_me, "Viết test case chức năng chính", "todo", "medium", At(15, 17), assignee: _chi, project: "se310");
        var tReport = Tk(_me, "Chuẩn bị báo cáo và slide bảo vệ", "todo", "high", At(22, 17), assignee: _me, project: "se310", est: 360);
        // Chiến dịch Marketing (do Chi tạo, giao cho tài khoản demo)
        Tk(_chi, "Lên kế hoạch nội dung Black Friday", "done", "high", At(-14, 17), assignee: _chi, project: "marketing");
        _tEmail = Tk(_chi, "Soạn nội dung email chiến dịch", "in_progress", "urgent", At(3, 12), assignee: _me, project: "marketing",
            desc: "Soạn 3 email: thông báo, nhắc nhở và ngày cuối. Chèn mã giảm giá và liên kết đặt hàng.");
        var tBanner = Tk(_chi, "Thiết kế banner quảng cáo", "review", "high", At(2, 17), assignee: _binh, project: "marketing");
        Tk(_chi, "Đặt lịch đăng bài mạng xã hội", "in_progress", "medium", At(2, 10), assignee: _me, project: "marketing");
        Tk(_chi, "Chạy thử quảng cáo Facebook", "todo", "medium", At(5, 9), assignee: _binh, project: "marketing");
        Tk(_chi, "Báo cáo hiệu quả chiến dịch", "todo", "low", At(18, 17), assignee: _chi, project: "marketing");
        // Dự án khác
        Tk(_binh, "Khảo sát đối thủ cạnh tranh", "in_progress", "medium", At(10, 17), assignee: _binh, project: "booking");
        Tk(_binh, "Phác thảo luồng đặt lịch", "todo", "medium", At(18, 17), assignee: _binh, project: "booking");
        Tk(_me, "Phân loại tài liệu theo môn", "done", "medium", At(-50, 17), assignee: _me, project: "archive");
        Tk(_me, "Quét và lưu tài liệu giấy", "done", "low", At(-42, 17), assignee: _me, project: "archive");
        Tk(_me, "Chốt điểm đến và ngày đi", "todo", "medium", At(10, 17), assignee: _me, project: "dalat");
        Tk(_me, "Đặt phòng homestay", "todo", "low", At(30, 17), assignee: _dung, project: "dalat");
        await Save();

        // ----- Việc con (cần Id của việc cha)
        Tk(_me, "Ôn lý thuyết cây và đồ thị", "done", "medium", At(-1, 20), parent: _tMid, course: "CS201", category: "Học tập");
        Tk(_me, "Làm đề thi các năm trước", "todo", "high", At(5, 20), parent: _tMid, course: "CS201", category: "Học tập");
        Tk(_me, "Tổng hợp công thức vào ghi chú", "in_progress", "medium", At(3, 20), parent: _tMid, course: "CS201", category: "Học tập");
        Tk(_me, "Viết chương 1 và 2 của báo cáo", "todo", "high", At(14, 17), parent: tReport, assignee: _me, project: "se310");
        Tk(_me, "Làm slide bảo vệ", "todo", "medium", At(18, 17), parent: tReport, assignee: _me, project: "se310");
        Tk(_me, "Tập thuyết trình nhóm", "todo", "medium", At(21, 17), parent: tReport, assignee: _me, project: "se310");
        Tk(_chi, "Chọn ảnh sản phẩm cho banner", "done", "medium", At(-1, 17), parent: tBanner, assignee: _binh, project: "marketing");
        Tk(_chi, "Chỉnh sửa kích thước theo từng nền tảng", "in_progress", "medium", At(2, 12), parent: tBanner, assignee: _binh, project: "marketing");
        await Save();

        // ----- Thẻ gắn vào công việc
        TagIt(_tBfs, "gấp", "ôn thi"); TagIt(_tMid, "ôn thi"); TagIt(_tSlide, "họp"); TagIt(_tFee, "gấp");
        TagIt(tCv, "gấp"); TagIt(tBill, "mua sắm"); TagIt(_tReview, "ôn thi"); TagIt(tDone1, "ôn thi");
        TagIt(_tEmail, "gấp", "họp"); TagIt(_tCode, "ý tưởng");

        // ----- Bình luận
        Comment(_tBfs, _me, "Nhớ đính kèm file báo cáo PDF và mã nguồn trước khi nộp.", 20);
        Comment(_tEmail, _chi, "Nhớ chèn mã giảm giá BLACK20 và liên kết đặt hàng nhé.", 14);
        Comment(_tEmail, _me, "Mình sẽ gửi bản nháp đầu tiên trước thứ Năm.", 11);
        Comment(_tEmail, _binh, "Bản nháp mình xem xong sẽ góp ý ngay.", 6);
        Comment(tBanner, _chi, "Banner đẹp rồi, chỉ cần chỉnh lại kích thước cho Facebook.", 9);
        Comment(_tCode, _me, "Phần Giới thiệu cần thêm ảnh đại diện nhé.", 30);
        Comment(_tCode, _binh, "Ok, mình sẽ cập nhật trong hôm nay.", 28);
        Comment(_tDash, _binh, "Dashboard nên có biểu đồ tiến độ theo tuần.", 18);
        Comment(_tReview, _me, "Đã bổ sung phần chuẩn hóa dữ liệu, chờ góp ý lần cuối.", 8);

        // ----- Nhật ký hoạt động dự án
        Act("portfolio", _me, "project_created", "Đã tạo dự án.", 24 * 30);
        Act("portfolio", _binh, "task_status", "Đã cập nhật trạng thái nhiệm vụ: Code giao diện trang Giới thiệu.", 30, "task", _tCode.Id);
        Act("portfolio", _me, "milestone_status", "Đã hoàn thành cột mốc: Hoàn thành thiết kế wireframe.", 24 * 20);
        Act("portfolio", _me, "member_invited", "Đã mời khach.moi" + MockDomain + ".", 24);
        Act("se310", _me, "project_created", "Đã tạo dự án.", 24 * 40);
        Act("se310", _me, "member_invited", "Đã mời Trần Quốc Bình.", 24 * 39);
        Act("se310", _dung, "invitation_accepted", "Đã chấp nhận lời mời tham gia dự án.", 24 * 35);
        Act("se310", _chi, "task_status", "Đã chuyển nhiệm vụ Đăng nhập/Đăng ký sang Chờ duyệt.", 12);
        Act("se310", _me, "task_comment", "Đã bình luận trong nhiệm vụ Thiết kế giao diện Dashboard.", 17, "task", _tDash.Id);
        Act("marketing", _chi, "project_created", "Đã tạo dự án.", 24 * 25);
        Act("marketing", _chi, "member_invited", "Đã mời Nguyễn Minh Anh.", 24 * 24);
        Act("marketing", _chi, "task_assigned", "Đã giao nhiệm vụ Soạn nội dung email chiến dịch cho Nguyễn Minh Anh.", 48, "task", _tEmail.Id);
        Act("marketing", _me, "task_comment", "Đã bình luận trong nhiệm vụ Soạn nội dung email chiến dịch.", 11, "task", _tEmail.Id);
        Act("booking", _binh, "project_created", "Đã tạo dự án.", 24 * 5);
        Act("booking", _binh, "member_invited", "Đã mời Nguyễn Minh Anh.", 5);
        Act("archive", _me, "project_status", "Đã đổi trạng thái dự án thành Hoàn thành.", 24 * 30);
        Act("dalat", _me, "project_status", "Đã đổi trạng thái dự án thành Tạm dừng.", 24 * 6);
        await Save();

        _focusTasks.AddRange(new[] { _tBfs, _tMid, _tSlide, _tReview, _tDash, _tCode });
    }
}

// =====================================================================================
//  6. THỜI GIAN (lịch, pomodoro, nhắc việc) + 7. THÓI QUEN
// =====================================================================================
public partial class MockDataSeeder
{
    private readonly Dictionary<DateOnly, int> _pomodoroPerDay = new();
    private readonly Dictionary<DateOnly, int> _habitsDonePerDay = new();

    private Event Ev(string title, DateTime start, DateTime end, string type, string? loc = null, string? color = null,
        bool allDay = false, string? rule = null, string? srcType = null, int? srcId = null, string? desc = null)
        => new()
        {
            UserId = _me.Id, Title = title, Description = desc, EventType = type, Location = loc,
            StartTime = start, EndTime = DateOnly.FromDateTime(end), IsAllDay = allDay, Color = color,
            RecurrenceRule = rule, SourceType = srcType, SourceId = srcId, CreatedAt = _now.AddDays(-10)
        };

    private Reminder Rem(string refType, int refId, DateTime when, int offsetMinutes)
        => new()
        {
            UserId = _me.Id, RefType = refType, RefId = refId, RemindAt = when, OffsetMinutes = offsetMinutes,
            IsSent = when <= _now, SentAt = when <= _now ? when : null, CreatedAt = _now.AddDays(-2)
        };

    private async Task SeedTimeAsync()
    {
        // ----- Sự kiện cá nhân (SourceType để trống = sửa được trong trang Quản lý thời gian)
        _db.Events.AddRange(
            Ev("Họp nhóm đồ án SE310", At(1, 19), At(1, 20, 30), "Họp", "Google Meet", "#7c3aed", rule: "FREQ=WEEKLY", desc: "Cập nhật tiến độ và phân công việc tuần tới."),
            Ev("Tập gym", At(0, 18, 30), At(0, 19, 30), "Sức khỏe", "Phòng gym California", "#10b981", rule: "FREQ=WEEKLY"),
            Ev("Cà phê với nhóm bạn", At(2, 15), At(2, 17), "Cá nhân", "Highlands Coffee", "#f59e0b"),
            Ev("Sinh nhật Bình", At(6, 0), At(6, 0), "Sinh nhật", null, "#db2777", allDay: true),
            Ev("Khám răng định kỳ", At(8, 9), At(8, 10), "Sức khỏe", "Nha khoa Sài Gòn", "#10b981"),
            Ev("Workshop UX/UI cho người mới", At(11, 14), At(11, 17), "Sự kiện", "Dreamplex, Quận 1", "#2563eb", desc: "Đã đăng ký tham dự."),
            Ev("Chuyến đi Đà Lạt", At(20, 0), At(22, 0), "Du lịch", "Đà Lạt", "#db2777", allDay: true),
            Ev("Họp mặt CLB Lập trình", At(-5, 18), At(-5, 20), "Họp", "Phòng sinh hoạt CLB", "#7c3aed"),
            Ev("Ăn tối cùng gia đình", At(-3, 19), At(-3, 21), "Cá nhân", "Nhà", "#f59e0b"),
            Ev("Xem phim cuối tuần", At(-8, 20), At(-8, 22), "Giải trí", "CGV Vincom", "#ea580c"));

        // ----- Lịch học: sinh từ thời khóa biểu cho 2 tuần trước và 2 tuần sau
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

        // ----- Hạn nộp và kỳ thi sắp tới (đồng bộ từ phân hệ Học tập)
        var curCourseIds = _courses.Values.Where(c => c.Status == "active").Select(c => c.Id).ToList();
        var upcoming = await _db.Assignments
            .Where(a => curCourseIds.Contains(a.CourseId) && a.DueDate >= _today && a.DueDate < _today.AddDays(30))
            .ToListAsync(_ct);
        foreach (var a in upcoming)
        {
            var course = _courses.Values.First(c => c.Id == a.CourseId);
            bool exam = a.AssignmentType is "midterm" or "final";
            var end = exam && a.DurationMinutes.HasValue ? a.DueDate.AddMinutes(a.DurationMinutes.Value) : a.DueDate;
            _db.Events.Add(Ev((exam ? "Thi: " : "Hạn nộp: ") + a.Title, a.DueDate, end, exam ? "Kỳ thi" : "Hạn nộp",
                a.Location, course.Color, srcType: "assignment", srcId: a.Id, desc: course.CourseCode));
        }

        // ----- Hạn công việc, cột mốc dự án và kế hoạch sinh hoạt
        foreach (var t in new[] { _tBfs, _tFee, _tEmail, _tSlide })
            if (t.Deadline.HasValue)
                _db.Events.Add(Ev("Hạn: " + t.Title, t.Deadline.Value, t.Deadline.Value.AddMinutes(30), "Hạn công việc",
                    srcType: "task", srcId: t.Id));
        foreach (var key in new[] { "se2", "mk2", "pf2" })
        {
            var m = _milestones[key];
            _db.Events.Add(Ev("Cột mốc: " + m.Title, m.DueDate!.Value.ToDateTime(new TimeOnly(9, 0)), m.DueDate!.Value.ToDateTime(new TimeOnly(10, 0)),
                "Cột mốc dự án", srcType: "project_milestone", srcId: m.Id));
        }
        for (int off = 1; off <= 5; off++)
            _db.Events.Add(Ev("Chạy bộ buổi sáng", At(off, 6), At(off, 6, 45), "Sinh hoạt", "Công viên Gia Định", srcType: "life_plan"));
        await Save();

        // ----- Phiên Pomodoro 14 ngày gần nhất
        var slots = new[] { (8, 0), (9, 0), (10, 30), (14, 0), (15, 0), (16, 30), (20, 0), (21, 0) };
        var activeCourses = _courses.Values.Where(c => c.Status == "active").ToList();
        for (int off = -13; off <= 0; off++)
        {
            if (off == -6 || off == -10) continue;      // ngày nghỉ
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

        // ----- Nhắc việc (một số đã gửi, một số sắp gửi)
        _db.Reminders.AddRange(
            Rem("task", _tBfs.Id, _tBfs.Deadline!.Value.AddMinutes(-60), 60),
            Rem("task", _tMid.Id, _tMid.Deadline!.Value.AddMinutes(-1440), 1440),
            Rem("task", _tEmail.Id, _tEmail.Deadline!.Value.AddMinutes(-120), 120),
            Rem("task", _tSlide.Id, _tSlide.Deadline!.Value.AddMinutes(-60), 60),
            Rem("task", _tFee.Id, _tFee.Deadline!.Value.AddMinutes(-1440), 1440));
        await Save();
    }

    // -------------------------------------------------------------------------------- THÓI QUEN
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

        // Thói quen hằng ngày: tạo chuỗi hiện tại đúng độ dài "streak", phần trước đó ngẫu nhiên theo xác suất p.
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

        // Thói quen hằng tuần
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

        // Thói quen hằng tháng: tổng kết vào ngày mùng 1
        for (int off = -44; off <= 0; off++)
            if (D(off).Day == 1) Log(hFin, off, "Đã rà soát chi tiêu và ngân sách tháng trước.");
        hFin.CurrentStreak = 2; hFin.LongestStreak = 3;

        // Thói quen đã tạm tắt: chỉ có vài ngày đầu
        int earlyRun = 0, earlyBest = 0;
        for (int off = -44; off <= -30; off++)
        {
            if (Chance(0.6)) { Log(hEarly, off); earlyRun++; earlyBest = Math.Max(earlyBest, earlyRun); } else earlyRun = 0;
        }
        hEarly.CurrentStreak = 0; hEarly.LongestStreak = earlyBest;
        await Save();
    }
}

// =====================================================================================
//  8. TÀI CHÍNH + 9. KIẾN THỨC
// =====================================================================================
public partial class MockDataSeeder
{
    private async Task SeedFinanceAsync()
    {
        // ----- Danh mục thu/chi (Type: "Expense" hoặc "Income")
        var cat = new Dictionary<string, Category>();
        Category Cg(string name, string type, string icon, string color, int? parentId = null)
        {
            var c = new Category { UserId = _me.Id, Name = name, Type = type, Icon = icon, Color = color, ParentId = parentId, IsDefault = false };
            cat[name] = c;
            return c;
        }
        _db.Categories.AddRange(
            Cg("Ăn uống", "Expense", "🍜", "#ef4444"), Cg("Đi lại", "Expense", "🚌", "#f59e0b"),
            Cg("Mua sắm", "Expense", "🛍️", "#ec4899"), Cg("Hóa đơn và nhà ở", "Expense", "🏠", "#6366f1"),
            Cg("Giải trí", "Expense", "🎬", "#8b5cf6"), Cg("Sức khỏe", "Expense", "💊", "#10b981"),
            Cg("Học tập", "Expense", "📚", "#3b82f6"),
            Cg("Lương", "Income", "💼", "#16a34a"), Cg("Thu nhập phụ", "Income", "💻", "#0ea5e9"),
            Cg("Quà tặng", "Income", "🎁", "#f472b6"), Cg("Thưởng", "Income", "⭐", "#eab308"));
        await Save();
        _db.Categories.Add(Cg("Cà phê và trà sữa", "Expense", "☕", "#b45309", cat["Ăn uống"].Id));
        await Save();

        // ----- Ví (InitialBalance được ứng dụng dùng như số dư hiện tại)
        Wallet W(string name, string type, decimal balance, string color)
            => new() { UserId = _me.Id, Name = name, WalletType = type, InitialBalance = balance, Currency = "VND", Color = color, IsActive = true, CreatedAt = _now.AddDays(-120) };
        var cash = W("Tiền mặt", "cash", 2_350_000m, "#16a34a");
        var bank = W("Vietcombank", "bank", 18_740_000m, "#2563eb");
        var momo = W("MoMo", "ewallet", 1_260_000m, "#be185d");
        var saving = W("Quỹ dự phòng", "savings", 22_500_000m, "#7c3aed");
        _db.Wallets.AddRange(cash, bank, momo, saving);

        // ----- Mục tiêu tiết kiệm (số đã tiết kiệm được cộng từ các lần góp bên dưới)
        SavingsGoal Sg(string title, string color, decimal target, int deadlineDay, string? goal = null)
            => new() { UserId = _me.Id, Title = title, Color = color, TargetAmount = target, CurrentAmount = 0m, Deadline = D(deadlineDay), GoalId = goal != null ? GoalId(goal) : null, CreatedAt = _now.AddDays(-100) };
        var laptop = Sg("Laptop mới", "#2563eb", 25_000_000m, 90, "laptop");
        var japan = Sg("Du lịch Nhật Bản", "#db2777", 60_000_000m, 300);
        var bike = Sg("Xe đạp thể thao", "#16a34a", 6_000_000m, -20);
        var fund = Sg("Quỹ khẩn cấp 3 tháng", "#7c3aed", 30_000_000m, 200);
        _db.SavingsGoals.AddRange(laptop, japan, bike, fund);
        await Save();

        // ----- Giao dịch 110 ngày gần nhất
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

        // Các lần góp vào mục tiêu tiết kiệm (chi từ ví, đồng thời tăng số tiền đã tiết kiệm)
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

        // ----- Ngân sách tháng hiện tại và 2 tháng trước
        var limits = new (string Cat, decimal Limit)[]
        {
            ("Ăn uống", 3_500_000m), ("Đi lại", 800_000m), ("Mua sắm", 700_000m), ("Hóa đơn và nhà ở", 4_000_000m),
            ("Giải trí", 400_000m), ("Sức khỏe", 300_000m), ("Học tập", 500_000m)
        };
        for (int back = 0; back <= 2; back++)
        {
            var month = _today.AddMonths(-back);
            foreach (var (name, limit) in limits)
                _db.Budgets.Add(new Budget { UserId = _me.Id, CategoryId = cat[name].Id, LimitAmount = limit, Month = month.Month, Year = month.Year, AlertThresholdPercent = 80 });
        }
        await Save();
    }

    // -------------------------------------------------------------------------------- KIẾN THỨC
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
            "Tham dự: Anh, Bình, Chi, Dũng.\nQuyết định: dùng ASP.NET MVC, SQL Server; chia việc theo module.\nViệc cần làm: Dũng dựng khung dự án, Chi làm đăng nhập, Anh làm dashboard.",
            work, false, 9, project: "se310");
        var nInterview = N("Checklist chuẩn bị phỏng vấn thực tập",
            "- Ôn lại cấu trúc dữ liệu cơ bản và SQL.\n- Chuẩn bị giới thiệu 2 dự án trong portfolio.\n- Tìm hiểu công ty và sản phẩm.\n- Chuẩn bị 3 câu hỏi cho nhà tuyển dụng.",
            work, false, 3);
        var nDiary = N("Nhật ký tuần này",
            "Tuần này khá bận nhưng giữ được thói quen đọc sách. Cần ngủ sớm hơn và uống đủ nước.",
            diary, false, 1);
        var nVocab = N("Từ vựng IELTS chủ đề Technology",
            "innovation, breakthrough, cutting-edge, automation, privacy, algorithm, artificial intelligence, digital divide.",
            study, false, 5);
        var nCampaign = N("Ghi chú kế hoạch Black Friday",
            "Khung giờ đăng bài tốt nhất: 11:00 và 20:00.\nƯu đãi chính: giảm 20% với mã BLACK20, miễn phí vận chuyển đơn từ 300k.",
            work, false, 7, project: "marketing");
        _db.Notes.AddRange(nIntegral, nBst, nNorm, nIdea, nMeet, nInterview, nDiary, nVocab, nCampaign);

        // Ghi chú của Bình, chia sẻ cho tài khoản demo
        var nGit = new Note
        {
            UserId = _binh.Id, Title = "Hướng dẫn Git cho nhóm",
            Content = "Mỗi người làm trên nhánh riêng, tạo pull request để người khác xem trước khi gộp vào main.\nĐặt tên commit rõ ràng: feat, fix, docs.",
            IsPinned = false, CreatedAt = _now.AddDays(-15), UpdatedAt = _now.AddDays(-12)
        };
        _db.Notes.Add(nGit);
        await Save();

        _db.NoteTags.AddRange(
            new NoteTag { NoteId = nBst.Id, TagId = _tags["ôn thi"].Id },
            new NoteTag { NoteId = nNorm.Id, TagId = _tags["ôn thi"].Id },
            new NoteTag { NoteId = nIdea.Id, TagId = _tags["ý tưởng"].Id },
            new NoteTag { NoteId = nMeet.Id, TagId = _tags["họp"].Id },
            new NoteTag { NoteId = nInterview.Id, TagId = _tags["gấp"].Id },
            new NoteTag { NoteId = nCampaign.Id, TagId = _tags["họp"].Id });

        // ----- Tài liệu cá nhân và tài liệu dự án (liên kết ngoài)
        Document Dc(string name, string type, int sizeKb, string? note, int daysAgo, string? project = null)
            => new()
            {
                UserId = _me.Id, ProjectId = project != null ? _projects[project].Id : null, FileName = name, FileType = type,
                FilePath = "https://example.com/mock/" + Uri.EscapeDataString(name), FileSizeKb = sizeKb, Description = note,
                UploadedAt = _now.AddDays(-daysAgo)
            };
        var dSrs = Dc("Đặc tả yêu cầu SRS v1.2.pdf", "pdf", 2300, "Bản đã chốt với giảng viên", 20, "se310");
        _db.Documents.AddRange(
            dSrs,
            Dc("Hợp đồng thuê trọ.pdf", "pdf", 820, null, 60),
            Dc("CV - Nguyễn Minh Anh.docx", "docx", 145, "Bản dùng để nộp thực tập", 9),
            Dc("Bảng theo dõi chi tiêu.xlsx", "xlsx", 310, null, 33),
            Dc("Wireframe trang chủ.pdf", "pdf", 1850, "Xuất từ Figma", 24, "portfolio"),
            Dc("Kế hoạch chiến dịch Q4.pptx", "pptx", 5200, null, 14, "marketing"));
        await Save();

        // ----- Chia sẻ
        _db.SharedItems.AddRange(
            new SharedItem { OwnerId = _binh.Id, SharedWithUserId = _me.Id, ItemType = "note", ItemId = nGit.Id, Permission = "view", CreatedAt = _now.AddDays(-11) },
            new SharedItem { OwnerId = _me.Id, SharedWithUserId = _binh.Id, ItemType = "note", ItemId = nBst.Id, Permission = "view", CreatedAt = _now.AddDays(-2) },
            new SharedItem { OwnerId = _me.Id, SharedWithUserId = _dung.Id, ItemType = "note", ItemId = nMeet.Id, Permission = "edit", CreatedAt = _now.AddDays(-8) },
            new SharedItem { OwnerId = _me.Id, SharedWithUserId = _chi.Id, ItemType = "document", ItemId = dSrs.Id, Permission = "edit", CreatedAt = _now.AddDays(-19) });
        await Save();
    }
}

// =====================================================================================
//  10. SINH HOẠT + 11. HỆ THỐNG (thông báo, nhật ký) + 12. TRỢ LÝ AI
// =====================================================================================
public partial class MockDataSeeder
{
    private async Task SeedLifestyleAsync()
    {
        // ----- Nhật ký sinh hoạt 45 ngày (mỗi ngày một dòng: giấc ngủ, nước, vận động, cân nặng, tâm trạng)
        var activities = new[] { "Chạy bộ buổi sáng", "Đi bộ quanh hồ", "Tập gym", "Yoga", "Đá cầu lông", "Đạp xe", "Giãn cơ nhẹ" };
        var lifeNotes = new[] { "Hôm nay thấy khỏe, tập xong rất sảng khoái.", "Ngủ muộn vì ôn bài.", "Hơi mệt, cần nghỉ ngơi thêm.", "Trời mưa nên tập trong nhà." };
        for (int off = -44; off <= 0; off++)
        {
            var log = new LifestyleLog { UserId = _me.Id, LogDate = D(off) };
            if (off >= -1 || !Chance(0.1))
            {
                var bed = new TimeOnly(23, 0).AddMinutes(Pick(-30, 100));
                int minutes = Pick(330, 500);
                log.BedTime = bed;
                log.WakeTime = bed.AddMinutes(minutes);
                log.SleepHours = Math.Round(minutes / 60m, 1);
                log.SleepQuality = minutes >= 450 ? Pick(4, 5) : minutes >= 390 ? Pick(3, 4) : Pick(2, 3);
            }
            log.WaterMl = Pick(12, 26) * 100;
            if (Chance(0.6))
            {
                log.ActivityType = OneOf(activities);
                log.PhysicalActivityMinutes = Pick(4, 15) * 5;
            }
            if (off % 3 == 0) log.WeightKg = Math.Round(69.0m - (decimal)(44 + off) / 44m * 1.6m + Pick(-2, 2) / 10m, 1);
            log.MoodRate = Pick(2, 5);
            if (Chance(0.15)) log.Notes = OneOf(lifeNotes);
            _db.LifestyleLogs.Add(log);
        }

        // ----- Điểm năng suất 30 ngày (lấy số liệu từ pomodoro và thói quen đã tạo)
        for (int off = -29; off <= 0; off++)
        {
            var date = D(off);
            int tasks = Pick(0, 5), overdue = Pick(0, 2);
            int habits = _habitsDonePerDay.GetValueOrDefault(date);
            int pomos = _pomodoroPerDay.GetValueOrDefault(date);
            _db.ProductivityScores.Add(new ProductivityScore
            {
                UserId = _me.Id, ScoreDate = date,
                ScoreValue = Math.Clamp(40 + tasks * 7 + habits * 5 + pomos * 3 - overdue * 5 + Pick(-5, 5), 0, 100),
                TasksCompleted = tasks, HabitsCompleted = habits, PomodorosDone = pomos, OverduePenalties = overdue,
                CreatedAt = off == 0 ? _now : _today.AddDays(off).AddHours(23).AddMinutes(59)
            });
        }

        // ----- Huy hiệu (BadgeCode bắt đầu bằng "mock_" để dễ xóa)
        Achievement Ac(string code, string title, string desc, string icon, string cond, int value, int points)
            => new() { BadgeCode = code, Title = title, Description = desc, BadgeIcon = icon, ConditionType = cond, ConditionValue = value, PointsReward = points };
        var first = Ac("mock_first_task", "Bước đầu tiên", "Hoàn thành công việc đầu tiên.", "🏁", "tasks_completed", 1, 10);
        var streak = Ac("mock_streak_7", "Chuỗi 7 ngày", "Duy trì một thói quen 7 ngày liên tiếp.", "🔥", "habit_streak", 7, 30);
        var pomo = Ac("mock_pomodoro_50", "Tập trung 50 phiên", "Hoàn thành 50 phiên Pomodoro.", "⏱️", "pomodoro_count", 50, 50);
        var saver = Ac("mock_saver", "Người tiết kiệm", "Hoàn thành một mục tiêu tiết kiệm.", "💰", "savings_goal", 1, 40);
        var early = Ac("mock_early_bird", "Dậy sớm", "Ghi giấc ngủ 7 ngày liên tiếp.", "🌅", "sleep_logs", 7, 20);
        var reader = Ac("mock_reader", "Mọt sách", "Đọc 10 cuốn sách.", "📚", "books_read", 10, 60);
        var goal = Ac("mock_goal_done", "Về đích", "Hoàn thành một mục tiêu.", "🎯", "goals_completed", 1, 40);
        var master = Ac("mock_focus_master", "Bậc thầy tập trung", "Đạt 90 điểm năng suất trong một ngày.", "🏆", "productivity_score", 90, 100);
        _db.Achievements.AddRange(first, streak, pomo, saver, early, reader, goal, master);
        await Save();

        _db.UserAchievements.AddRange(
            new UserAchievement { UserId = _me.Id, AchievementId = first.Id, EarnedAt = _now.AddDays(-60) },
            new UserAchievement { UserId = _me.Id, AchievementId = streak.Id, EarnedAt = _now.AddDays(-30) },
            new UserAchievement { UserId = _me.Id, AchievementId = saver.Id, EarnedAt = _now.AddDays(-20) },
            new UserAchievement { UserId = _me.Id, AchievementId = goal.Id, EarnedAt = _now.AddDays(-20) });
        await Save();
    }

    private async Task SeedSystemAsync()
    {
        Notification Nt(string title, string message, string type, string? link, bool read, int hoursAgo, string? refType = null, int? refId = null)
            => new()
            {
                UserId = _me.Id, Title = title, Message = message, NotificationType = type, LinkUrl = link,
                RefType = refType, RefId = refId, IsRead = read, CreatedAt = _now.AddHours(-hoursAgo)
            };

        _db.Notifications.AddRange(
            Nt("Lời mời tham gia dự án", "Trần Quốc Bình đã mời bạn tham gia dự án “Ra mắt ứng dụng đặt lịch” với vai trò Member.",
                "project_invitation", $"/Project/Details/{_projects["booking"].Id}", false, 5, "project_invitation", _inviteToMe.Id),
            Nt("Công việc sắp đến hạn", "“Làm Bài tập 3: Duyệt đồ thị BFS/DFS” hết hạn lúc 22:00 hôm nay.", "task_deadline", "/Task", false, 1),
            Nt("Bài tập đã quá hạn", "“Bài tập 3: Duyệt đồ thị BFS/DFS” (CS201) đã quá hạn 2 ngày.", "study_assignment", "/Study/Assignments", false, 3),
            Nt("Thói quen chưa hoàn thành", "Bạn chưa hoàn thành “Uống đủ 2 lít nước” hôm nay.", "habit_reminder", "/Habit", false, 2),
            Nt("Ngân sách sắp vượt mức", "Danh mục Mua sắm đã dùng hơn 80% ngân sách tháng này.", "budget_alert", "/Finance", false, 8),
            Nt("Gợi ý giấc ngủ", "Trung bình 7 ngày qua bạn ngủ ít hơn 7 giờ. Thử đi ngủ sớm hơn 30 phút.", "lifestyle", "/Lifestyle/Sleep", false, 20),
            Nt("Hoạt động dự án", "Lê Thảo Chi đã chuyển nhiệm vụ “Xây dựng module Đăng nhập/Đăng ký” sang Chờ duyệt.", "project_activity",
                $"/Project/Details/{_projects["se310"].Id}", true, 12),
            Nt("Tiến độ mục tiêu", "Mục tiêu “Hoàn thành website portfolio” đã đạt 70%.", "goal_progress", "/Goal", true, 26),
            Nt("Huy hiệu mới", "Bạn nhận được huy hiệu “Chuỗi 7 ngày”. Tiếp tục phát huy nhé!", "achievement", "/Lifestyle", true, 48),
            Nt("Bạn được giao công việc mới", "Lê Thảo Chi đã giao “Soạn nội dung email chiến dịch” cho bạn.", "task_assigned", "/Task", true, 50),
            Nt("Kỳ thi sắp tới", "Thi giữa kỳ Cấu trúc dữ liệu diễn ra sau 9 ngày.", "study_exam", "/Study/Assignments", true, 72),
            Nt("Chào mừng đến với LifeHub", "Đây là tài khoản dùng thử với dữ liệu mẫu. Hãy khám phá các phân hệ ở thanh bên.", "system", "/", true, 24 * 30));

        SystemLog Lg(string action, string details, int hoursAgo, string ip = "127.0.0.1")
            => new() { UserId = _me.Id, Action = action, Details = details, IpAddress = ip, CreatedAt = _now.AddHours(-hoursAgo) };
        _db.SystemLogs.AddRange(
            Lg("login", "Đăng nhập thành công.", 2),
            Lg("update", "Cập nhật cài đặt giao diện và thông báo.", 30),
            Lg("share", "Chia sẻ ghi chú “Ghi chú: Cây nhị phân tìm kiếm (BST)” cho Trần Quốc Bình (chỉ xem).", 48),
            Lg("login", "Đăng nhập thành công.", 26),
            Lg("security", "Đổi mật khẩu tài khoản.", 24 * 12),
            Lg("login", "Đăng nhập thành công.", 24 * 3, "192.168.1.15"),
            Lg("share", "Chia sẻ tài liệu “Đặc tả yêu cầu SRS v1.2.pdf” cho Lê Thảo Chi (được sửa).", 24 * 19),
            Lg("update", "Cập nhật thông tin hồ sơ cá nhân.", 24 * 40));
        await Save();
    }

    private async Task SeedAiAsync()
    {
        var c1 = new AiConversation { UserId = _me.Id, Title = "Lập kế hoạch ôn thi giữa kỳ", CreatedAt = _now.AddDays(-2) };
        var c2 = new AiConversation { UserId = _me.Id, Title = "Gợi ý tiết kiệm tháng này", CreatedAt = _now.AddDays(-6) };
        _db.AiConversations.AddRange(c1, c2);
        await Save();

        AiMessage Msg(AiConversation c, string role, string content, int minutesAfterStart)
            => new() { ConversationId = c.Id, Role = role, Content = content, CreatedAt = c.CreatedAt.AddMinutes(minutesAfterStart) };
        _db.AiMessages.AddRange(
            Msg(c1, "user", "Tuần sau mình thi giữa kỳ Cấu trúc dữ liệu, hãy giúp mình lập kế hoạch ôn tập 7 ngày.", 0),
            Msg(c1, "assistant", "Bạn có thể chia 7 ngày như sau: 2 ngày đầu ôn lý thuyết (danh sách, ngăn xếp, hàng đợi), 2 ngày tiếp theo ôn cây và đồ thị, 2 ngày làm đề các năm trước, ngày cuối xem lại phần sai và nghỉ ngơi. Mỗi ngày nên dùng 3 đến 4 phiên Pomodoro 25 phút.", 1),
            Msg(c1, "user", "Mình nên ưu tiên phần nào trước?", 3),
            Msg(c1, "assistant", "Ưu tiên cây nhị phân tìm kiếm và duyệt đồ thị vì chiếm nhiều điểm nhất và bạn đang làm Bài tập 3 về chủ đề này.", 4),
            Msg(c2, "user", "Tháng này mình chi tiêu hơi nhiều, có cách nào tiết kiệm không?", 0),
            Msg(c2, "assistant", "Bạn thử đặt ngân sách cho danh mục Mua sắm và Giải trí thấp hơn, đồng thời tự động chuyển 3 triệu vào quỹ tiết kiệm ngay sau khi nhận lương. Chi tiêu ăn uống có thể giảm bằng cách nấu ăn thêm 2 bữa mỗi tuần.", 1));
        await Save();
    }
}