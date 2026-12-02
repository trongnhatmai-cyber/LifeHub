using LifeHub.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LifeHub.DataAccessLayer.MockData
{
    /// <summary>
    /// Nạp / xóa dữ liệu mẫu cho khu vực Admin. CHỈ được gọi từ Program.cs khi môi trường là Development.
    /// Chạy bằng tham số dòng lệnh:
    ///   dotnet run -- --MockData:Mode=seed     (tạo dữ liệu mẫu, bỏ qua nếu đã có)
    ///   dotnet run -- --MockData:Mode=reset    (xóa dữ liệu mẫu cũ rồi tạo lại)
    ///   dotnet run -- --MockData:Mode=remove   (chỉ xóa dữ liệu mẫu)
    /// Mọi bản ghi mẫu đều có email đuôi @mock.lifehub.test nên không lẫn với dữ liệu thật.
    /// </summary>
    public static class AdminMockDataSeeder
    {
        public static async Task RunAsync(IServiceProvider services, string mode, ILogger logger)
        {
            mode = mode.Trim().ToLowerInvariant();
            if (mode is not ("seed" or "reset" or "remove"))
            {
                logger.LogWarning("MockData:Mode không hợp lệ: '{Mode}'. Dùng seed, reset hoặc remove.", mode);
                return;
            }

            try
            {
                using var scope = services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

                if (mode is "remove" or "reset")
                {
                    var removed = await RemoveAsync(db);
                    logger.LogInformation("[MockData] Đã xóa {Count} tài khoản mẫu và dữ liệu liên quan.", removed);
                }
                if (mode is "seed" or "reset")
                    await SeedAsync(db, logger);
            }
            catch (Exception ex)
            {
                // Không làm hỏng việc khởi động ứng dụng; thường do tài khoản mẫu đã có dữ liệu khác tham chiếu tới.
                logger.LogError(ex, "[MockData] Thao tác '{Mode}' thất bại.", mode);
            }
        }

        private static async Task SeedAsync(ApplicationDbContext db, ILogger logger)
        {
            if (await db.Users.AnyAsync(u => u.Email.EndsWith(AdminMockData.Suffix)))
            {
                logger.LogInformation("[MockData] Dữ liệu mẫu đã tồn tại, bỏ qua. Dùng --MockData:Mode=reset để tạo lại.");
                return;
            }

            // Một chuỗi băm dùng chung cho mọi tài khoản mẫu (nhanh hơn băm từng tài khoản)
            var hash = new PasswordHasher<User>().HashPassword(new User(), AdminMockData.DemoPassword);
            var plan = AdminMockData.Build(DateTime.Now, hash);

            db.Users.AddRange(plan.Users);
            await db.SaveChangesAsync();

            var idByEmail = plan.Users.ToDictionary(u => u.Email, u => u.Id);
            var (logs, notifications) = AdminMockData.BuildActivity(plan, idByEmail);
            db.SystemLogs.AddRange(logs);
            db.Notifications.AddRange(notifications);
            await db.SaveChangesAsync();

            logger.LogInformation(
                "[MockData] Đã tạo {Users} tài khoản, {Logs} dòng nhật ký, {Notes} thông báo. " +
                "Đăng nhập Admin: {Email} / {Password}",
                plan.Users.Count, logs.Count, notifications.Count, AdminMockData.DemoAdminEmail, AdminMockData.DemoPassword);
        }

        private static async Task<int> RemoveAsync(ApplicationDbContext db)
        {
            var ids = await db.Users
                .Where(u => u.Email.EndsWith(AdminMockData.Suffix))
                .Select(u => u.Id)
                .ToListAsync();
            if (ids.Count == 0) return 0;

            await db.Notifications.Where(n => ids.Contains(n.UserId)).ExecuteDeleteAsync();
            await db.SystemLogs.Where(l => l.UserId.HasValue && ids.Contains(l.UserId.Value)).ExecuteDeleteAsync();
            await db.Users.Where(u => ids.Contains(u.Id)).ExecuteDeleteAsync();
            return ids.Count;
        }
    }
}
