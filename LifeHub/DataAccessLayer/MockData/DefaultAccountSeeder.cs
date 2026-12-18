using LifeHub.Models;
using LifeHub.Models.SystemManagement;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LifeHub.DataAccessLayer.MockData
{
    /// <summary>
    /// Tự động tạo tài khoản Admin mặc định, bộ tài khoản mẫu (@gmail.com) kèm dữ liệu thật
    /// và dữ liệu mẫu cho Admin (thông báo, góp ý &amp; báo lỗi, nhật ký hoạt động) mỗi lần chạy ở Development.
    /// Chạy tự động qua <see cref="Program"/> — không cần tham số dòng lệnh hay file mock rời.
    ///
    /// - Development: tự tạo nếu chưa tồn tại (idempotent, không ghi đè trạng thái đang test).
    /// - Production: chỉ tạo SuperAdmin khi khai báo DefaultAdmin:Email và DefaultAdmin:Password.
    /// - Tắt hẳn: DefaultAdmin:Enabled=false | Tắt riêng mẫu phụ: DefaultAdmin:SeedSamples=false.
    /// </summary>
    public static class DefaultAccountSeeder
    {
        public const string DevEmail = "lifehub2302@gmail.com";
        public const string DevPassword = "Admin@12345";
        public const string DevFullName = "Quản trị viên cấp cao";
        public const string SampleUserPassword = "User@12345";

        private const string OpsAdminEmail = "nam.tran.admin@gmail.com";
        private const string SupportAdminEmail = "ha.le.support@gmail.com";
        private const string DemoUser1Email = "minhanh.nguyen2026@gmail.com";
        private const string DemoUser2Email = "quocbao.tran99@gmail.com";
        private const string UnverifiedUserEmail = "thaovy.le04@gmail.com";
        private const string LockedUserEmail = "hoangnam.pham98@gmail.com";

        private sealed record SeedAccount(
            string Email,
            string FullName,
            string Password,
            UserRole Role,
            bool IsSuperAdmin,
            string? AdminPermissions,
            bool Active,
            bool EmailVerified,
            int DaysAgoCreated,
            int? HoursAgoLogin,
            bool SeedRealData);

        private static readonly SeedAccount[] DevSampleAccounts =
        {
            new(
                Email: OpsAdminEmail,
                FullName: "Trần Hoài Nam",
                Password: DevPassword,
                Role: UserRole.Admin,
                IsSuperAdmin: false,
                AdminPermissions: $"{AdminPermissions.Users},{AdminPermissions.Activity},{AdminPermissions.Logs}",
                Active: true,
                EmailVerified: true,
                DaysAgoCreated: 25,
                HoursAgoLogin: 4,
                SeedRealData: false),
            new(
                Email: SupportAdminEmail,
                FullName: "Lê Thu Hà",
                Password: DevPassword,
                Role: UserRole.Admin,
                IsSuperAdmin: false,
                AdminPermissions: $"{AdminPermissions.Users},{AdminPermissions.Feedback}",
                Active: true,
                EmailVerified: true,
                DaysAgoCreated: 18,
                HoursAgoLogin: 12,
                SeedRealData: false),
            new(
                Email: DemoUser1Email,
                FullName: "Nguyễn Minh Anh",
                Password: SampleUserPassword,
                Role: UserRole.User,
                IsSuperAdmin: false,
                AdminPermissions: null,
                Active: true,
                EmailVerified: true,
                DaysAgoCreated: 20,
                HoursAgoLogin: 2,
                SeedRealData: true),
            new(
                Email: DemoUser2Email,
                FullName: "Trần Quốc Bảo",
                Password: SampleUserPassword,
                Role: UserRole.User,
                IsSuperAdmin: false,
                AdminPermissions: null,
                Active: true,
                EmailVerified: true,
                DaysAgoCreated: 10,
                HoursAgoLogin: 28,
                SeedRealData: true),
            new(
                Email: UnverifiedUserEmail,
                FullName: "Lê Thảo Vy",
                Password: SampleUserPassword,
                Role: UserRole.User,
                IsSuperAdmin: false,
                AdminPermissions: null,
                Active: true,
                EmailVerified: false,
                DaysAgoCreated: 4,
                HoursAgoLogin: null,
                SeedRealData: false),
            new(
                Email: LockedUserEmail,
                FullName: "Phạm Hoàng Nam",
                Password: SampleUserPassword,
                Role: UserRole.User,
                IsSuperAdmin: false,
                AdminPermissions: null,
                Active: false,
                EmailVerified: true,
                DaysAgoCreated: 35,
                HoursAgoLogin: 120,
                SeedRealData: false)
        };

        public static async Task EnsureAsync(IServiceProvider services, IConfiguration config, IHostEnvironment env, ILogger logger)
        {
            if (!config.GetValue("DefaultAdmin:Enabled", true)) return;

            var email = config["DefaultAdmin:Email"];
            var password = config["DefaultAdmin:Password"];
            var fullName = config["DefaultAdmin:FullName"];

            if (env.IsDevelopment())
            {
                email ??= DevEmail;
                password ??= DevPassword;
                fullName ??= DevFullName;
            }
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password)) return;

            email = email.Trim().ToLowerInvariant();
            fullName = string.IsNullOrWhiteSpace(fullName) ? "Quản trị viên" : fullName.Trim();

            try
            {
                User? superAdmin;
                using (var scope = services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                    var hasher = new PasswordHasher<User>();

                    superAdmin = await db.Users.FirstOrDefaultAsync(u => u.Email == email);
                    if (superAdmin == null)
                    {
                        superAdmin = new User
                        {
                            Email = email,
                            FullName = fullName,
                            Role = UserRole.Admin,
                            IsSuperAdmin = true,
                            AdminPermissions = string.Join(",", AdminPermissions.ToggleableOptions.Select(o => o.Key)),
                            Active = true,
                            EmailVerified = true,
                            CreatedAt = DateTime.Now
                        };
                        superAdmin.PasswordHash = hasher.HashPassword(superAdmin, password);
                        db.Users.Add(superAdmin);
                        await db.SaveChangesAsync();
                        logger.LogInformation("[Seed] Đã tạo tài khoản Quản trị viên cấp cao mặc định: {Email}", email);
                    }
                    else if (env.IsDevelopment() && (superAdmin.Role != UserRole.Admin || !superAdmin.IsSuperAdmin || !superAdmin.Active || !superAdmin.EmailVerified))
                    {
                        superAdmin.Role = UserRole.Admin;
                        superAdmin.IsSuperAdmin = true;
                        superAdmin.AdminPermissions = string.Join(",", AdminPermissions.ToggleableOptions.Select(o => o.Key));
                        superAdmin.Active = true;
                        superAdmin.EmailVerified = true;
                        superAdmin.UpdatedAt = DateTime.Now;
                        await db.SaveChangesAsync();
                        logger.LogInformation("[Seed] Đã khôi phục quyền Quản trị viên cấp cao cho {Email}", email);
                    }

                    if (env.IsDevelopment() && config.GetValue("DefaultAdmin:SeedSamples", true))
                    {
                        await EnsureDevSamplesAsync(db, hasher, logger);
                    }
                }

                if (env.IsDevelopment() && config.GetValue("DefaultAdmin:SeedSamples", true))
                {
                    foreach (var acc in DevSampleAccounts.Where(a => a.SeedRealData))
                    {
                        await UserDemoDataSeeder.SeedForEmailAsync(services, acc.Email, logger);
                    }

                    using var adminScope = services.CreateScope();
                    var adminDb = adminScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                    await EnsureAdminSamplesAsync(adminDb, email, logger);
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "[Seed] Không tạo được tài khoản mặc định. " +
                                      "Hãy chắc chắn database đã được tạo (dotnet ef database update).");
            }
        }

        private static async Task EnsureDevSamplesAsync(ApplicationDbContext db, PasswordHasher<User> hasher, ILogger logger)
        {
            var targetEmails = DevSampleAccounts.Select(a => a.Email).ToArray();
            var existing = await db.Users.AsNoTracking()
                .Where(u => targetEmails.Contains(u.Email))
                .Select(u => u.Email)
                .ToListAsync();
            var existingSet = new HashSet<string>(existing, StringComparer.OrdinalIgnoreCase);

            var now = DateTime.Now;
            var added = new List<User>();
            foreach (var acc in DevSampleAccounts)
            {
                if (existingSet.Contains(acc.Email)) continue;

                var u = new User
                {
                    Email = acc.Email,
                    FullName = acc.FullName,
                    Role = acc.Role,
                    IsSuperAdmin = acc.IsSuperAdmin,
                    AdminPermissions = acc.AdminPermissions,
                    Active = acc.Active,
                    EmailVerified = acc.EmailVerified,
                    CreatedAt = now.AddDays(-acc.DaysAgoCreated),
                    LastLoginAt = acc.HoursAgoLogin.HasValue ? now.AddHours(-acc.HoursAgoLogin.Value) : null
                };
                u.PasswordHash = hasher.HashPassword(u, acc.Password);
                added.Add(u);
            }

            if (added.Count == 0) return;

            db.Users.AddRange(added);
            await db.SaveChangesAsync();
            logger.LogInformation("[Seed] Đã tạo {Count} tài khoản mẫu @gmail.com cho môi trường Development.", added.Count);
        }

        private sealed record SampleFeedbackSpec(
            int UserId,
            FeedbackType Type,
            FeedbackStatus Status,
            string Title,
            string Content,
            string SourcePage,
            int? HandlerId,
            string? AdminReply,
            DateTime CreatedAt,
            DateTime? UpdatedAt,
            DateTime? ResolvedAt,
            string? InternalNote);

        private static async Task EnsureAdminSamplesAsync(ApplicationDbContext db, string superAdminEmail, ILogger logger)
        {
            var lookupEmails = new[]
            {
                superAdminEmail, OpsAdminEmail, SupportAdminEmail,
                DemoUser1Email, DemoUser2Email, UnverifiedUserEmail, LockedUserEmail
            };
            var users = await db.Users.AsNoTracking()
                .Where(u => lookupEmails.Contains(u.Email))
                .ToDictionaryAsync(u => u.Email.ToLowerInvariant(), u => u);

            if (!users.TryGetValue(superAdminEmail, out var superAdmin)
                || !users.TryGetValue(DemoUser1Email, out var user1)
                || !users.TryGetValue(DemoUser2Email, out var user2)
                || !users.TryGetValue(UnverifiedUserEmail, out var user3)
                || !users.TryGetValue(LockedUserEmail, out var user4))
            {
                return;
            }

            var opsAdmin = users.GetValueOrDefault(OpsAdminEmail, superAdmin);
            var supportAdmin = users.GetValueOrDefault(SupportAdminEmail, superAdmin);
            var now = DateTime.Now;
            var changed = false;

            // 1. Góp ý & Báo lỗi đa dạng loại, đánh giá tốt/xấu và trạng thái xử lý
            var existingFeedbackTitles = new HashSet<string>(
                await db.Feedbacks.AsNoTracking().Select(f => f.Title).ToListAsync(),
                StringComparer.Ordinal);

            Feedback? resolvedSampleFeedback = null;
            var sampleFeedbackSpecs = new SampleFeedbackSpec[]
            {
                new(
                    UserId: user1.Id,
                    Type: FeedbackType.Suggestion,
                    Status: FeedbackStatus.Pending,
                    Title: "Đề xuất thêm chế độ Dark Mode tự động theo giờ",
                    Content: "Mình rất thích giao diện tối của LifeHub. Nếu có thêm tùy chọn tự chuyển Sáng/Tối theo khung giờ (ví dụ 18:30 - 06:00) thì trải nghiệm buổi tối sẽ rất tiện.",
                    SourcePage: "Cài đặt giao diện",
                    HandlerId: null,
                    AdminReply: null,
                    CreatedAt: now.AddHours(-6),
                    UpdatedAt: null,
                    ResolvedAt: null,
                    InternalNote: null),
                new(
                    UserId: user2.Id,
                    Type: FeedbackType.BugReport,
                    Status: FeedbackStatus.Pending,
                    Title: "Đồng hồ Pomodoro bị lệch vài giây khi chuyển tab trình duyệt",
                    Content: "Khi mình mở sang tab khác đọc tài liệu trong lúc đếm ngược Pomodoro 25 phút rồi quay lại, bộ đếm thỉnh thoảng bị chậm khoảng 3-5 giây so với giờ hệ thống.",
                    SourcePage: "Thời gian & Pomodoro",
                    HandlerId: null,
                    AdminReply: null,
                    CreatedAt: now.AddHours(-10),
                    UpdatedAt: null,
                    ResolvedAt: null,
                    InternalNote: null),
                new(
                    UserId: user1.Id,
                    Type: FeedbackType.Experience,
                    Status: FeedbackStatus.Pending,
                    Title: "Giao diện Dashboard và Lịch học rất trực quan, dễ theo dõi!",
                    Content: "Đánh giá 5 sao cho nhóm phát triển! Biểu đồ Tuần này của bạn cùng danh sách việc ưu tiên trên Dashboard giúp mình kiểm soát deadline học tập và dự án rõ ràng hơn hẳn.",
                    SourcePage: "Tổng quan",
                    HandlerId: null,
                    AdminReply: null,
                    CreatedAt: now.AddDays(-1).AddHours(-2),
                    UpdatedAt: null,
                    ResolvedAt: null,
                    InternalNote: null),
                new(
                    UserId: user2.Id,
                    Type: FeedbackType.Experience,
                    Status: FeedbackStatus.InProgress,
                    Title: "Trang Tài chính tải hơi chậm khi lọc giao dịch nhiều tháng",
                    Content: "Mình không hài lòng lắm khi chuyển sang xem lịch sử thu chi cả năm vì bảng giao dịch mất gần 3 giây mới hiển thị xong, mong đội ngũ tối ưu thêm.",
                    SourcePage: "Tài chính",
                    HandlerId: supportAdmin.Id,
                    AdminReply: null,
                    CreatedAt: now.AddDays(-2),
                    UpdatedAt: now.AddDays(-1),
                    ResolvedAt: null,
                    InternalNote: "Đã ghi nhận phản ánh hiệu năng ở trang Giao dịch; chuyển team backend kiểm tra index SQL."),
                new(
                    UserId: user1.Id,
                    Type: FeedbackType.BugReport,
                    Status: FeedbackStatus.Resolved,
                    Title: "Lỗi kéo thả thẻ Kanban bị nhảy cột trên màn hình nhỏ",
                    Content: "Trên laptop 13 inch khi kéo thẻ công việc từ cột Đang làm sang Hoàn thành thì đôi lúc bị trả về cột cũ nếu thả gần mép phải.",
                    SourcePage: "Công việc",
                    HandlerId: supportAdmin.Id,
                    AdminReply: "Cảm ơn bạn đã báo lỗi! Đội ngũ kỹ thuật đã mở rộng vùng nhận kéo thả và khắc phục lỗi trên màn hình nhỏ. Bạn vui lòng tải lại trang để kiểm tra nhé.",
                    CreatedAt: now.AddDays(-4),
                    UpdatedAt: now.AddDays(-3),
                    ResolvedAt: now.AddDays(-3),
                    InternalNote: null),
                new(
                    UserId: user3.Id,
                    Type: FeedbackType.Other,
                    Status: FeedbackStatus.Rejected,
                    Title: "Hỏi về giới hạn dung lượng tệp khi tải lên Kiến thức & Tài liệu",
                    Content: "Cho mình hỏi tài khoản thường có thể upload file PDF lớn hơn 20 MB lên mục Tài liệu không?",
                    SourcePage: "Kiến thức & tài liệu",
                    HandlerId: superAdmin.Id,
                    AdminReply: "Giới hạn tải lên qua Google Drive API hiện tại là 20 MB/tệp. Nội dung này đã có trong mục Hướng dẫn sử dụng nên yêu cầu xin được đóng tại đây.",
                    CreatedAt: now.AddDays(-6),
                    UpdatedAt: now.AddDays(-5),
                    ResolvedAt: now.AddDays(-5),
                    InternalNote: "Đóng: câu hỏi trùng với tài liệu Trợ giúp.")
            };

            foreach (var spec in sampleFeedbackSpecs)
            {
                if (existingFeedbackTitles.Contains(spec.Title)) continue;

                var fb = new Feedback
                {
                    UserId = spec.UserId,
                    Type = spec.Type,
                    Status = spec.Status,
                    Title = spec.Title,
                    Content = spec.Content,
                    SourcePage = spec.SourcePage,
                    HandledByUserId = spec.HandlerId,
                    AdminReply = spec.AdminReply,
                    CreatedAt = spec.CreatedAt,
                    UpdatedAt = spec.UpdatedAt,
                    ResolvedAt = spec.ResolvedAt
                };
                fb.Activities.Add(new FeedbackActivity
                {
                    ActorUserId = spec.UserId,
                    Kind = FeedbackActivityKind.Submitted,
                    Message = "Người dùng gửi phản hồi.",
                    CreatedAt = spec.CreatedAt
                });
                if (spec.HandlerId.HasValue)
                {
                    fb.Activities.Add(new FeedbackActivity
                    {
                        ActorUserId = spec.HandlerId,
                        Kind = FeedbackActivityKind.Assigned,
                        Message = "Tiếp nhận xử lý phản hồi.",
                        CreatedAt = spec.UpdatedAt ?? spec.CreatedAt.AddHours(2)
                    });
                }
                if (!string.IsNullOrWhiteSpace(spec.InternalNote))
                {
                    fb.Activities.Add(new FeedbackActivity
                    {
                        ActorUserId = spec.HandlerId ?? superAdmin.Id,
                        Kind = FeedbackActivityKind.Note,
                        Message = spec.InternalNote,
                        CreatedAt = (spec.UpdatedAt ?? spec.CreatedAt).AddMinutes(15)
                    });
                }
                if (!string.IsNullOrWhiteSpace(spec.AdminReply))
                {
                    fb.Activities.Add(new FeedbackActivity
                    {
                        ActorUserId = spec.HandlerId ?? superAdmin.Id,
                        Kind = FeedbackActivityKind.Reply,
                        Message = spec.AdminReply,
                        CreatedAt = spec.ResolvedAt ?? spec.UpdatedAt ?? spec.CreatedAt.AddHours(4)
                    });
                }
                if (spec.Status is FeedbackStatus.Resolved or FeedbackStatus.Rejected)
                {
                    fb.Activities.Add(new FeedbackActivity
                    {
                        ActorUserId = spec.HandlerId ?? superAdmin.Id,
                        Kind = FeedbackActivityKind.Status,
                        Message = spec.Status == FeedbackStatus.Resolved ? "Đánh dấu Đã giải quyết." : "Đóng phản hồi.",
                        CreatedAt = spec.ResolvedAt ?? spec.UpdatedAt ?? now
                    });
                }

                db.Feedbacks.Add(fb);
                if (spec.Status == FeedbackStatus.Resolved) resolvedSampleFeedback = fb;
                changed = true;
            }

            if (changed)
            {
                await db.SaveChangesAsync();
                changed = false;
            }

            // 2. Thông báo mẫu cho Admin và User mẫu
            var targetIds = new[] { superAdmin.Id, user1.Id, user2.Id, user3.Id, user4.Id };
            var existingNotes = await db.Notifications.AsNoTracking()
                .Where(n => targetIds.Contains(n.UserId))
                .Select(n => new { n.UserId, n.Title })
                .ToListAsync();
            var noteKeys = existingNotes.Select(x => $"{x.UserId}::{x.Title}").ToHashSet(StringComparer.Ordinal);

            void AddNoteIfMissing(int uid, string title, string msg, string type, string? link, bool read, int hoursAgo)
            {
                var key = $"{uid}::{title}";
                if (noteKeys.Contains(key)) return;
                noteKeys.Add(key);
                db.Notifications.Add(new Notification
                {
                    UserId = uid,
                    Title = title,
                    Message = msg,
                    NotificationType = type,
                    LinkUrl = link,
                    IsRead = read,
                    CreatedAt = now.AddHours(-hoursAgo)
                });
                changed = true;
            }

            AddNoteIfMissing(superAdmin.Id, "Có phản hồi người dùng mới cần xử lý", "Hiện có góp ý và báo lỗi mới từ người dùng đang chờ kiểm tra trong khu Quản trị.", "system", "/Admin/Feedback?status=pending", false, 2);
            AddNoteIfMissing(superAdmin.Id, "Hệ thống đã sẵn sàng dữ liệu kiểm thử", "Các tài khoản mẫu @gmail.com, góp ý và nhật ký hoạt động đã được khởi tạo.", "system", "/Admin", true, 24);
            AddNoteIfMissing(user3.Id, "Nhắc nhở xác minh địa chỉ email", "Tài khoản của bạn chưa xác minh email. Vui lòng vào Cài đặt → Bảo mật để xác thực qua mã OTP.", "system", "/Settings/Security", false, 5);
            AddNoteIfMissing(user4.Id, "Tài khoản của bạn đã bị tạm khóa", "Lý do khóa tài khoản: Tạm khóa theo yêu cầu của chủ tài khoản. Vui lòng liên hệ quản trị viên nếu cần hỗ trợ mở khóa.", "system", null, false, 48);
            AddNoteIfMissing(user1.Id, "Phản hồi của bạn đã được giải quyết", "LifeHub đã trả lời và xử lý xong báo lỗi “Lỗi kéo thả thẻ Kanban bị nhảy cột trên màn hình nhỏ”.", "feedback", "/Settings/Help", false, 72);

            // 3. Nhật ký hoạt động quản trị mẫu (SystemLogs)
            var hasAdminDemoLogs = await db.SystemLogs.AsNoTracking()
                .AnyAsync(l => l.Target == OpsAdminEmail || (l.Details != null && l.Details.Contains(LockedUserEmail)));
            if (!hasAdminDemoLogs)
            {
                var fbCode = resolvedSampleFeedback != null ? FeedbackLabels.Code(resolvedSampleFeedback.Id) : "FB-0001";
                db.SystemLogs.AddRange(
                    new SystemLog { UserId = superAdmin.Id, Action = ActivityActions.RoleChange, Target = OpsAdminEmail, Details = $"[user:{opsAdmin.Id}] {OpsAdminEmail} · Người dùng → Admin cấp dưới", Result = ActivityResult.Success, IpAddress = "127.0.0.1", CreatedAt = now.AddDays(-18) },
                    new SystemLog { UserId = superAdmin.Id, Action = ActivityActions.RoleChange, Target = SupportAdminEmail, Details = $"[user:{supportAdmin.Id}] {SupportAdminEmail} · Người dùng → Admin cấp dưới", Result = ActivityResult.Success, IpAddress = "127.0.0.1", CreatedAt = now.AddDays(-15) },
                    new SystemLog { UserId = opsAdmin.Id, Action = ActivityActions.UserLock, Target = LockedUserEmail, Details = $"[user:{user4.Id}] {LockedUserEmail} · Lý do: Tạm khóa theo yêu cầu của chủ tài khoản", Result = ActivityResult.Success, IpAddress = "127.0.0.1", CreatedAt = now.AddDays(-3) },
                    new SystemLog { UserId = superAdmin.Id, Action = ActivityActions.UserNotify, Target = UnverifiedUserEmail, Details = $"[user:{user3.Id}] {UnverifiedUserEmail} · Tiêu đề: Nhắc nhở xác minh địa chỉ email", Result = ActivityResult.Success, IpAddress = "127.0.0.1", CreatedAt = now.AddHours(-5) },
                    new SystemLog { UserId = supportAdmin.Id, Action = ActivityActions.AdminFeedback, Target = fbCode, Details = $"Phản hồi người dùng {fbCode} ({DemoUser1Email})", Result = ActivityResult.Success, IpAddress = "127.0.0.1", CreatedAt = now.AddDays(-3) },
                    new SystemLog { UserId = superAdmin.Id, Action = ActivityActions.AdminLogin, Target = superAdminEmail, Details = "Đăng nhập khu vực quản trị thành công.", Result = ActivityResult.Success, IpAddress = "127.0.0.1", CreatedAt = now.AddMinutes(-30) }
                );
                changed = true;
            }

            // 4. Nhật ký kỹ thuật (AppLogs) nếu DB mới chưa có log
            if (!await db.AppLogs.AsNoTracking().AnyAsync())
            {
                db.AppLogs.AddRange(
                    new AppLog { Level = AppLogLevel.Information, Module = "DefaultAccountSeeder", Source = "LifeHub.DataAccessLayer.MockData.DefaultAccountSeeder", Message = "Khởi tạo dữ liệu mẫu và tài khoản mặc định thành công.", RequestPath = "/Admin", CreatedAt = now.AddHours(-3) },
                    new AppLog { Level = AppLogLevel.Warning, Module = "Email", Source = "LifeHub.BusinessLogicLayer.SystemManagement.SmtpEmailService", Message = "Chưa cấu hình SMTP Password — email OTP đang được ghi ra Dev Outbox.", RequestPath = "/Auth/ForgotPassword", CreatedAt = now.AddHours(-1) }
                );
                changed = true;
            }

            if (changed)
            {
                await db.SaveChangesAsync();
                logger.LogInformation("[Seed] Đã khởi tạo dữ liệu mẫu cho Admin (Góp ý, Thông báo, Nhật ký).");
            }
        }
    }
}
