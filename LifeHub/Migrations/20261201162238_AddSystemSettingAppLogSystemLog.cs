using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeHub.Migrations
{
    /// <inheritdoc />
    public partial class AddSystemSettingAppLogSystemLog : Migration
    {
        /// <inheritdoc />
        
        
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. Tạo bảng system_logs
            migrationBuilder.CreateTable(
                name: "system_logs",
                columns: table => new
                {
                    id = table.Column<int>(
                        type: "int",
                        nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),

                    user_id = table.Column<int>(
                        type: "int",
                        nullable: true),

                    action = table.Column<string>(
                        type: "varchar(100)",
                        unicode: false,
                        maxLength: 100,
                        nullable: false),

                    target = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true),

                    result = table.Column<string>(
                        type: "varchar(20)",
                        unicode: false,
                        maxLength: 20,
                        nullable: true,
                        defaultValue: "success"),

                    details = table.Column<string>(
                        type: "nvarchar(max)",
                        nullable: true),

                    ip_address = table.Column<string>(
                        type: "varchar(45)",
                        unicode: false,
                        maxLength: 45,
                        nullable: true),

                    created_at = table.Column<DateTime>(
                        type: "datetime2",
                        nullable: false,
                        defaultValueSql: "GETDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_system_logs", x => x.id);

                    // Nếu ModelSnapshot không có ForeignKey thì không thêm ở đây.
                });

            // 2. Tạo index cho system_logs
            migrationBuilder.CreateIndex(
                name: "IX_system_logs_user_id",
                table: "system_logs",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_system_logs_action_created_at",
                table: "system_logs",
                columns: new[] { "action", "created_at" });

            // 3. Tạo bảng app_logs
            migrationBuilder.CreateTable(
                name: "app_logs",
                columns: table => new
                {
                    id = table.Column<int>(
                        type: "int",
                        nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),

                    source = table.Column<string>(
                        type: "varchar(200)",
                        unicode: false,
                        maxLength: 200,
                        nullable: true),

                    module = table.Column<string>(
                        type: "nvarchar(60)",
                        maxLength: 60,
                        nullable: true),

                    message = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: true),

                    correlation_id = table.Column<string>(
                        type: "varchar(100)",
                        unicode: false,
                        maxLength: 100,
                        nullable: true),

                    request_path = table.Column<string>(
                        type: "nvarchar(300)",
                        maxLength: 300,
                        nullable: true),

                    level = table.Column<string>(
                        type: "nvarchar(450)",
                        nullable: true),

                    created_at = table.Column<DateTime>(
                        type: "datetime2",
                        nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_app_logs", x => x.id);
                });

            // 4. Tạo index cho app_logs
            migrationBuilder.CreateIndex(
                name: "IX_app_logs_correlation_id",
                table: "app_logs",
                column: "correlation_id");

            migrationBuilder.CreateIndex(
                name: "IX_app_logs_created_at",
                table: "app_logs",
                column: "created_at");

            migrationBuilder.CreateIndex(
                name: "IX_app_logs_level_created_at",
                table: "app_logs",
                columns: new[] { "level", "created_at" });
        }


        /// <inheritdoc />
        
        
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "app_logs");

            migrationBuilder.DropTable(
                name: "system_logs");
        }

    }
}
