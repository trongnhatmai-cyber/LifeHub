using LifeHub.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LifeHub.DataAccessLayer.MockData
{
    /// <summary>
    /// Đảm bảo luôn có một tài khoản Admin mặc định mỗi lần chạy `dotnet run` (không cần tham số).
    /// Database không đi theo git, nên tài khoản được tạo bằng code: ai clone về, chạy lên là có Admin.
    ///
    /// - Development: tự dùng giá trị mặc định bên dưới (hoặc ghi đè qua cấu hình).
    /// - Môi trường khác (Production...): KHÔNG có mật khẩu mặc định. Chỉ tạo khi bạn khai báo rõ
    ///   DefaultAdmin:Email và DefaultAdmin:Password (biến môi trường DefaultAdmin__Email / DefaultAdmin__Password).
    /// - Idempotent: đã có thì không tạo lại, không đổi mật khẩu.
    ///
    /// Tắt hẳn: DefaultAdmin:Enabled=false.
    /// </summary>
    public static class DefaultAccountSeeder
    {
        public const string DevEmail = "admin@lifehub.mock";
        public const string DevPassword = "Admin@12345";
        public const string DevFullName = "Quản trị viên LifeHub";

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
                using var scope = services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

                var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email);
                if (user == null)
                {
                    user = new User
                    {
                        Email = email,
                        FullName = fullName,
                        Role = UserRole.Admin,
                        Active = true,
                        EmailVerified = true,
                        CreatedAt = DateTime.Now
                    };
                    user.PasswordHash = new PasswordHasher<User>().HashPassword(user, password);
                    db.Users.Add(user);
                    await db.SaveChangesAsync();
                    logger.LogInformation("[Seed] Đã tạo tài khoản Admin mặc định: {Email}", email);
                }
                else if (env.IsDevelopment() && (user.Role != UserRole.Admin || !user.Active))
                {
                    // Ở Development, tài khoản mặc định luôn phải là Admin đang hoạt động
                    // (tránh tự khóa mình khi thử chức năng khóa tài khoản).
                    user.Role = UserRole.Admin;
                    user.Active = true;
                    user.UpdatedAt = DateTime.Now;
                    await db.SaveChangesAsync();
                    logger.LogInformation("[Seed] Đã khôi phục quyền Admin cho {Email}", email);
                }
            }
            catch (Exception ex)
            {
                // Thường do chưa tạo database / chưa chạy migration. Không làm hỏng việc khởi động.
                logger.LogWarning(ex, "[Seed] Không tạo được tài khoản Admin mặc định. " +
                                      "Hãy chắc chắn database đã được tạo (dotnet ef database update).");
            }
        }
    }
}
