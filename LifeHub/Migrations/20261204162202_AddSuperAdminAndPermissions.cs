using LifeHub.DataAccessLayer;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeHub.Migrations
{
    /// <inheritdoc />
    public partial class AddSuperAdminAndPermissions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(AdminPermissionSchemaInitializer.EnsureColumnsSql);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF COL_LENGTH(N'dbo.users', N'admin_permissions') IS NOT NULL
                    ALTER TABLE [dbo].[users] DROP COLUMN [admin_permissions];
                IF COL_LENGTH(N'dbo.users', N'is_super_admin') IS NOT NULL
                BEGIN
                    IF OBJECT_ID(N'dbo.DF_users_is_super_admin', N'D') IS NOT NULL
                        ALTER TABLE [dbo].[users] DROP CONSTRAINT [DF_users_is_super_admin];
                    ALTER TABLE [dbo].[users] DROP COLUMN [is_super_admin];
                END;
                """);
        }
    }
}
