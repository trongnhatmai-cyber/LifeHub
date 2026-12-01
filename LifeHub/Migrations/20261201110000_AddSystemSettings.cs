using System;
using LifeHub.DataAccessLayer;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeHub.Migrations
{
    /// <summary>Tạo bảng system_settings (Cài đặt hệ thống của Admin). Dòng cấu hình được tạo khi Admin mở trang lần đầu.</summary>
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261201110000_AddSystemSettings")]
    public partial class AddSystemSettings : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "system_settings",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false),
                    app_name = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    description = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    registration_open = table.Column<bool>(type: "bit", nullable: false),
                    min_password_length = table.Column<int>(type: "int", nullable: false),
                    system_notifications_enabled = table.Column<bool>(type: "bit", nullable: false),
                    announcement_text = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    maintenance_notice_enabled = table.Column<bool>(type: "bit", nullable: false),
                    maintenance_mode = table.Column<bool>(type: "bit", nullable: false),
                    maintenance_message = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    maintenance_start_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    maintenance_end_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    updated_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    updated_by_user_id = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_system_settings", x => x.id);
                });
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "system_settings");
        }
    }
}
