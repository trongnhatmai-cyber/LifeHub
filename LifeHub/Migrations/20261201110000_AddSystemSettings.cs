using System;
using LifeHub.DataAccessLayer;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeHub.Migrations
{
    /// <summary>Tạo bảng system_settings (Cài đặt hệ thống). Bỏ qua nếu bảng đã có. Dòng cấu hình được tạo khi Admin mở trang lần đầu.</summary>
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261201110000_AddSystemSettings")]
    public partial class AddSystemSettings : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF OBJECT_ID(N'[system_settings]', N'U') IS NULL
                    EXEC(N'CREATE TABLE [system_settings] (
                        [id] int NOT NULL,
                        [app_name] nvarchar(60) NOT NULL,
                        [description] nvarchar(300) NOT NULL,
                        [registration_open] bit NOT NULL,
                        [min_password_length] int NOT NULL,
                        [system_notifications_enabled] bit NOT NULL,
                        [announcement_text] nvarchar(300) NULL,
                        [maintenance_notice_enabled] bit NOT NULL,
                        [maintenance_mode] bit NOT NULL,
                        [maintenance_message] nvarchar(500) NULL,
                        [maintenance_start_at] datetime2 NULL,
                        [maintenance_end_at] datetime2 NULL,
                        [updated_at] datetime2 NULL,
                        [updated_by_user_id] int NULL,
                        CONSTRAINT [PK_system_settings] PRIMARY KEY ([id]))');
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("IF OBJECT_ID(N'[system_settings]', N'U') IS NOT NULL DROP TABLE [system_settings];");
        }
    }
}
