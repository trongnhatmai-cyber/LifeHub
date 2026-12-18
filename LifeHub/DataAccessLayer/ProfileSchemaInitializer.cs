using Microsoft.EntityFrameworkCore;

namespace LifeHub.DataAccessLayer;

/// <summary>
/// Tự động bổ sung cột hồ sơ cộng tác (<c>users.bio</c>, <c>users.avatar_url</c> và <c>user_settings.public_profile_options</c>)
/// nếu database hiện tại chưa có (an toàn, chạy lặp lại được, không tăng số bảng).
/// </summary>
public static class ProfileSchemaInitializer
{
    public const string EnsureColumnsSql = """
        IF COL_LENGTH(N'dbo.users', N'avatar_url') IS NULL
        BEGIN
            ALTER TABLE [dbo].[users]
            ADD [avatar_url] nvarchar(255) NULL;
        END;

        IF COL_LENGTH(N'dbo.users', N'bio') IS NULL
        BEGIN
            ALTER TABLE [dbo].[users]
            ADD [bio] nvarchar(300) NULL;
        END;

        IF COL_LENGTH(N'dbo.user_settings', N'public_profile_options') IS NULL
        BEGIN
            ALTER TABLE [dbo].[user_settings]
            ADD [public_profile_options] nvarchar(300) NULL;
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
            logger.LogWarning(ex, "Không thể tự động khởi tạo cột hồ sơ cộng tác trong users / user_settings.");
        }
    }
}
