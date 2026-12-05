using Microsoft.EntityFrameworkCore;

namespace LifeHub.DataAccessLayer;

/// <summary>
/// Bổ sung cột is_super_admin và admin_permissions cho bảng users nếu CSDL hiện có chưa chạy migration mới.
/// </summary>
public static class AdminPermissionSchemaInitializer
{
    public const string EnsureColumnsSql = """
        IF COL_LENGTH(N'dbo.users', N'is_super_admin') IS NULL
        BEGIN
            ALTER TABLE [dbo].[users]
            ADD [is_super_admin] bit NOT NULL CONSTRAINT [DF_users_is_super_admin] DEFAULT (0);
        END;

        IF COL_LENGTH(N'dbo.users', N'admin_permissions') IS NULL
        BEGIN
            ALTER TABLE [dbo].[users]
            ADD [admin_permissions] varchar(255) NULL;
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
            logger.LogWarning(ex, "Không thể tự động khởi tạo cột phân quyền Admin trong bảng users.");
        }
    }
}
