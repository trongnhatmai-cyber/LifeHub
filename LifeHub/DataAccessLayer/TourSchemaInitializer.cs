using Microsoft.EntityFrameworkCore;

namespace LifeHub.DataAccessLayer;

/// <summary>
/// Tự động bổ sung 2 cột lưu trạng thái hướng dẫn lần đầu &amp; tiến độ các phần Tour
/// vào bảng <c>dbo.user_settings</c> nếu database hiện tại chưa có (an toàn, chạy lặp lại được).
/// </summary>
public static class TourSchemaInitializer
{
    public const string EnsureColumnsSql = """
        IF COL_LENGTH(N'dbo.user_settings', N'tour_completed_parts') IS NULL
        BEGIN
            ALTER TABLE [dbo].[user_settings]
            ADD [tour_completed_parts] nvarchar(500) NULL;
        END;

        IF COL_LENGTH(N'dbo.user_settings', N'admin_tour_completed_parts') IS NULL
        BEGIN
            ALTER TABLE [dbo].[user_settings]
            ADD [admin_tour_completed_parts] nvarchar(500) NULL;
        END;
        """;

    public static async Task EnsureAsync(IServiceProvider services, ILogger logger)
    {
        try
        {
            using var scope = services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.Database.ExecuteSqlRawAsync(EnsureColumnsSql);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không thể tự động khởi tạo cột hướng dẫn người dùng trong bảng user_settings.");
        }
    }
}
