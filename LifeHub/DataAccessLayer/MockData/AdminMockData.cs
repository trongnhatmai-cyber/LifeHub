using System.Globalization;
using System.Text;
using LifeHub.Models;
using LifeHub.Models.SystemManagement;

namespace LifeHub.DataAccessLayer.MockData
{
    /// <summary>Một thao tác quản trị giả lập (khóa, mở khóa, đổi vai trò, gửi thông báo).</summary>
    public sealed class MockEvent
    {
        public string ActorEmail { get; set; } = "";
        public string TargetEmail { get; set; } = "";
        /// <summary>lock | unlock | role | notify</summary>
        public string Kind { get; set; } = "";
        public DateTime At { get; set; }
        /// <summary>Lý do khóa / mô tả đổi vai trò / tiêu đề thông báo.</summary>
        public string Text { get; set; } = "";
        /// <summary>Nội dung thông báo (chỉ dùng cho notify).</summary>
        public string Message { get; set; } = "";
    }

    public sealed class MockPlan
    {
        public List<User> Users { get; } = new();
        public List<MockEvent> Events { get; } = new();
        /// <summary>Nhật ký thao tác riêng của Admin (đổi mật khẩu, cập nhật hồ sơ...).</summary>
        public List<(string ActorEmail, string Action, string Details, DateTime At)> AdminOwnLogs { get; } = new();
    }

    /// <summary>
    /// Bộ sinh dữ liệu mẫu cho khu vực Admin. Thuần C# (không đụng database) nên kiểm thử được.
    /// Dữ liệu cố định theo seed (cùng một kết quả mỗi lần chạy) và tất cả email đều có đuôi <see cref="Suffix"/>
    /// để phân biệt với dữ liệu thật và xóa sạch được.
    /// </summary>
    public static class AdminMockData
    {
        public const string Domain = "mock.lifehub.test";
        public const string Suffix = "@" + Domain;
        public const string DemoPassword = "Mock@12345";
        public const string DemoAdminEmail = "admin" + Suffix;

        private static readonly string[] Last = { "Nguyễn", "Trần", "Lê", "Phạm", "Hoàng", "Huỳnh", "Phan", "Vũ", "Võ", "Đặng", "Bùi", "Đỗ", "Hồ", "Ngô", "Dương", "Lý" };
        private static readonly string[] Middle = { "Văn", "Thị", "Minh", "Quốc", "Thu", "Ngọc", "Gia", "Hải", "Khánh", "Thanh" };
        private static readonly string[] First = { "Anh", "Bảo", "Châu", "Dũng", "Giang", "Hà", "Huy", "Khoa", "Lan", "Linh", "Long", "Mai", "Nam", "Ngân", "Phúc", "Quân", "Thảo", "Trang", "Tùng", "Vy" };
        private static readonly string[] LockReasons =
        {
            "Vi phạm điều khoản sử dụng", "Gửi nội dung quảng cáo hàng loạt", "Nghi ngờ tài khoản bị xâm nhập",
            "Theo yêu cầu của chủ tài khoản", "Nhiều lần đăng nhập sai bất thường", "Sử dụng thông tin giả mạo"
        };
        private static readonly (string Title, string Message)[] Notices =
        {
            ("Chào mừng bạn đến với LifeHub", "Cảm ơn bạn đã đăng ký. Hãy bắt đầu bằng việc tạo công việc đầu tiên và thiết lập lịch học của bạn."),
            ("Cập nhật điều khoản sử dụng", "Chúng tôi vừa cập nhật Điều khoản & Bảo mật. Vui lòng xem nội dung mới trong mục Bảo mật & Điều khoản."),
            ("Bảo trì hệ thống", "LifeHub sẽ bảo trì ngắn vào 23:00 tối nay. Dữ liệu của bạn được giữ nguyên, bạn có thể gặp gián đoạn trong vài phút."),
            ("Xác minh email của bạn", "Tài khoản của bạn chưa xác minh email. Hãy xác minh để nhận đầy đủ thông báo từ hệ thống."),
            ("Tính năng mới: Pomodoro", "Bạn có thể gắn phiên tập trung với công việc hoặc môn học để theo dõi thời gian đã làm việc.")
        };

        /// <summary>Phase 1: tạo tài khoản và kế hoạch các thao tác. <paramref name="passwordHash"/> dùng chung cho mọi tài khoản.</summary>
        public static MockPlan Build(DateTime now, string passwordHash)
        {
            var rnd = new Random(20261201);
            var plan = new MockPlan();
            var usedEmails = new HashSet<string>();

            User Make(string email, string fullName, UserRole role, DateTime created, bool active, bool verified, DateTime? lastLogin, DateTime? updated)
            {
                var u = new User
                {
                    Email = email, FullName = fullName, Role = role, PasswordHash = passwordHash,
                    Active = active, EmailVerified = verified, CreatedAt = created, UpdatedAt = updated, LastLoginAt = lastLogin
                };
                plan.Users.Add(u);
                usedEmails.Add(email);
                return u;
            }

            // ---- Quản trị viên ----
            var admin = Make(DemoAdminEmail, "Quản trị viên LifeHub", UserRole.Admin, now.AddDays(-450), true, true, now.AddMinutes(-6), now.AddDays(-5));
            var ops = Make("ops" + Suffix, "Trần Hoài Nam", UserRole.Admin, now.AddDays(-330), true, true, now.AddHours(-9), now.AddDays(-60));
            var support = Make("support" + Suffix, "Lê Thu Hà", UserRole.Admin, now.AddDays(-200), true, true, now.AddDays(-1).AddHours(-3), now.AddDays(-40));
            plan.Events.Add(new MockEvent { ActorEmail = admin.Email, TargetEmail = support.Email, Kind = "role", At = now.AddDays(-40), Text = "Người dùng → Quản trị viên" });

            // ---- Người dùng: số tài khoản đăng ký theo từng khoảng, tăng dần về gần đây ----
            var daysAgo = new List<int>();
            daysAgo.AddRange(new[] { 0, 0, 1, 2, 4, 6 });                                   // 7 ngày gần nhất
            for (var i = 0; i < 4; i++) daysAgo.Add(rnd.Next(7, 14));                       // 7 ngày trước đó
            for (var i = 0; i < 8; i++) daysAgo.Add(rnd.Next(14, 30));                      // còn lại của 30 ngày
            var perMonth = new[] { 12, 10, 9, 8, 6, 6, 5, 4, 4, 3, 2 };                     // 1..11 tháng trước
            for (var k = 0; k < perMonth.Length; k++)
                for (var i = 0; i < perMonth[k]; i++) daysAgo.Add(rnd.Next(30 * (k + 1), 30 * (k + 2)));
            daysAgo.Sort();                                                                    // mới nhất trước

            var idx = 0;
            foreach (var d in daysAgo)
            {
                idx++;
                var fullName = $"{Pick(rnd, Last)} {Pick(rnd, Middle)} {Pick(rnd, First)}";
                var email = Slug(fullName) + idx.ToString("00") + Suffix;
                if (usedEmails.Contains(email)) email = Slug(fullName) + idx + "x" + Suffix;

                var created = now.Date.AddDays(-d).AddHours(rnd.Next(7, 23)).AddMinutes(rnd.Next(0, 60));
                if (created > now) created = now.AddMinutes(-rnd.Next(5, 90));

                var roll = rnd.NextDouble();
                var locked = roll < 0.08 && d > 1;
                var unverified = !locked && (roll < 0.22 || (d <= 2 && roll < 0.5));

                DateTime? lastLogin; DateTime? updated = null;
                if (locked)
                {
                    var lockAt = created + TimeSpan.FromTicks((long)((now - created).Ticks * (0.4 + 0.5 * rnd.NextDouble())));
                    updated = lockAt;
                    lastLogin = rnd.NextDouble() < 0.8 ? created + TimeSpan.FromTicks((long)((lockAt - created).Ticks * (0.2 + 0.7 * rnd.NextDouble()))) : null;
                    var actor = rnd.NextDouble() < 0.7 ? admin : ops;
                    var user = Make(email, fullName, UserRole.User, created, false, true, lastLogin, updated);
                    plan.Events.Add(new MockEvent { ActorEmail = actor.Email, TargetEmail = user.Email, Kind = "lock", At = lockAt, Text = Pick(rnd, LockReasons) });
                }
                else if (unverified)
                {
                    lastLogin = rnd.NextDouble() < 0.4 ? Min(created.AddMinutes(rnd.Next(2, 60)), now) : null;
                    Make(email, fullName, UserRole.User, created, true, false, lastLogin, null);
                }
                else
                {
                    var p = rnd.NextDouble();
                    var delta = p < 0.5 ? TimeSpan.FromHours(rnd.Next(1, 48)) : p < 0.8 ? TimeSpan.FromDays(rnd.Next(2, 14)) : TimeSpan.FromDays(rnd.Next(14, 60));
                    lastLogin = rnd.NextDouble() < 0.05 ? null : Min(Max(created.AddMinutes(10), now - delta), now);
                    var user = Make(email, fullName, UserRole.User, created, true, true, lastLogin, null);

                    // Một số tài khoản từng bị khóa rồi được mở khóa lại
                    if (idx % 13 == 0 && d >= 10)
                    {
                        var lockAt = Max(created.AddHours(1), now.AddDays(-rnd.Next(3, 9)).AddHours(-rnd.Next(0, 10)));
                        var unlockAt = Min(lockAt.AddHours(rnd.Next(2, 30)), now.AddMinutes(-5));
                        user.UpdatedAt = unlockAt;
                        plan.Events.Add(new MockEvent { ActorEmail = ops.Email, TargetEmail = user.Email, Kind = "lock", At = lockAt, Text = "Theo yêu cầu của chủ tài khoản" });
                        plan.Events.Add(new MockEvent { ActorEmail = ops.Email, TargetEmail = user.Email, Kind = "unlock", At = unlockAt });
                    }
                    // Một số tài khoản nhận thông báo hệ thống
                    else if (idx % 7 == 0 && d >= 3)
                    {
                        var n = Notices[idx % Notices.Length];
                        // Gửi sau khi tài khoản được tạo, tại một thời điểm bất kỳ giữa lúc đó và hiện tại
                        var sentAt = created + TimeSpan.FromTicks((long)((now - created).Ticks * (0.15 + 0.8 * rnd.NextDouble())));
                        plan.Events.Add(new MockEvent { ActorEmail = admin.Email, TargetEmail = user.Email, Kind = "notify", At = sentAt, Text = n.Title, Message = n.Message });
                    }
                }
            }

            // Một người từng là Admin, đã bị thu hồi quyền (hiển thị trong lịch sử thao tác)
            var ex = plan.Users.First(u => u.Role == UserRole.User && u.Active && u.EmailVerified && u.CreatedAt < now.AddDays(-120));
            plan.Events.Add(new MockEvent { ActorEmail = admin.Email, TargetEmail = ex.Email, Kind = "role", At = now.AddDays(-25), Text = "Quản trị viên → Người dùng" });

            // Nhật ký riêng của Admin
            plan.AdminOwnLogs.Add((admin.Email, "security", "Đổi mật khẩu", now.AddDays(-9)));
            plan.AdminOwnLogs.Add((admin.Email, "update", "Cập nhật hồ sơ cá nhân", now.AddDays(-6).AddHours(-2)));
            plan.AdminOwnLogs.Add((admin.Email, "update", "Thay đổi cài đặt giao diện", now.AddDays(-5)));
            plan.AdminOwnLogs.Add((ops.Email, "update", "Thay đổi cài đặt thông báo", now.AddDays(-2).AddHours(-4)));

            plan.Events.Sort((a, b) => a.At.CompareTo(b.At));
            return plan;
        }

        /// <summary>Phase 2: sau khi người dùng đã có Id, đổi các thao tác thành SystemLog và Notification.</summary>
        public static (List<SystemLog> Logs, List<Notification> Notifications) BuildActivity(MockPlan plan, IReadOnlyDictionary<string, int> idByEmail)
        {
            var logs = new List<SystemLog>();
            var notes = new List<Notification>();
            var ip = "127.0.0.1";

            foreach (var e in plan.Events)
            {
                var target = idByEmail[e.TargetEmail];
                var token = $"[user:{target}] {e.TargetEmail}";
                var (action, details) = e.Kind switch
                {
                    "lock" => ("admin.user.lock", $"{token} · Lý do: {e.Text}"),
                    "unlock" => ("admin.user.unlock", token),
                    "role" => ("admin.user.role", $"{token} · {e.Text}"),
                    _ => ("admin.user.notify", $"{token} · Tiêu đề: {e.Text}")
                };
                logs.Add(new SystemLog { UserId = idByEmail[e.ActorEmail], Action = action, Details = details, IpAddress = ip, CreatedAt = e.At });

                if (e.Kind == "notify")
                    notes.Add(new Notification
                    {
                        UserId = target, Title = e.Text, Message = e.Message, NotificationType = "system",
                        IsRead = target % 2 == 0, CreatedAt = e.At
                    });
            }

            foreach (var (actor, action, details, at) in plan.AdminOwnLogs)
                logs.Add(new SystemLog { UserId = idByEmail[actor], Action = action, Details = details, IpAddress = ip, CreatedAt = at });

            logs.Sort((a, b) => a.CreatedAt.CompareTo(b.CreatedAt));
            return (logs, notes);
        }

        private static T Pick<T>(Random rnd, T[] items) => items[rnd.Next(items.Length)];
        private static DateTime Max(DateTime a, DateTime b) => a > b ? a : b;
        private static DateTime Min(DateTime a, DateTime b) => a < b ? a : b;

        /// <summary>"Nguyễn Minh Anh" → "nguyen.minh.anh" (bỏ dấu, chỉ giữ a-z).</summary>
        public static string Slug(string name)
        {
            var sb = new StringBuilder();
            foreach (var ch in name.Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
                var c = char.ToLowerInvariant(ch);
                if (c == 'đ') c = 'd';
                if (c is >= 'a' and <= 'z') sb.Append(c);
                else if (c == ' ') sb.Append('.');
            }
            return sb.ToString().Trim('.');
        }
    }
}
