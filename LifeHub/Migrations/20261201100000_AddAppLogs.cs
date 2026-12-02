using System;
using LifeHub.DataAccessLayer;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeHub.Migrations
{
    /// <summary>
    /// Tạo bảng app_logs (Nhật ký hệ thống). Nếu đã có bảng app_logs khác cấu trúc (từ bản thử trước)
    /// thì đổi tên thành app_logs_legacy_yyyyMMddHHmmss để giữ dữ liệu, rồi tạo bảng mới đúng cấu trúc.
    /// </summary>
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261201100000_AddAppLogs")]
    public partial class AddAppLogs : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1) Bảng cũ khác cấu trúc: đổi tên (cả khóa chính) để nhường chỗ
            migrationBuilder.Sql("""
                IF OBJECT_ID(N'[app_logs]', N'U') IS NOT NULL
                   AND NOT (COL_LENGTH(N'app_logs', N'module') IS NOT NULL
                        AND COL_LENGTH(N'app_logs', N'correlation_id') IS NOT NULL
                        AND COL_LENGTH(N'app_logs', N'request_path') IS NOT NULL
                        AND EXISTS (SELECT 1 FROM sys.columns c JOIN sys.types t ON t.user_type_id = c.user_type_id
                                    WHERE c.object_id = OBJECT_ID(N'app_logs') AND c.name = N'level' AND t.name = N'int')
                        AND EXISTS (SELECT 1 FROM sys.columns c JOIN sys.types t ON t.user_type_id = c.user_type_id
                                    WHERE c.object_id = OBJECT_ID(N'app_logs') AND c.name = N'id' AND t.name = N'bigint'))
                BEGIN
                    DECLARE @n nvarchar(128) = N'app_logs_legacy_' + FORMAT(GETDATE(), 'yyyyMMddHHmmss');
                    DECLARE @pk nvarchar(128) = N'PK_' + @n;
                    IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = N'PK_app_logs' AND parent_object_id = OBJECT_ID(N'app_logs'))
                        EXEC sp_rename N'PK_app_logs', @pk, N'OBJECT';
                    EXEC sp_rename N'app_logs', @n;
                END
                """);

            // 2) Tạo bảng nếu chưa có
            migrationBuilder.Sql("""
                IF OBJECT_ID(N'[app_logs]', N'U') IS NULL
                    EXEC(N'CREATE TABLE [app_logs] (
                        [id] bigint IDENTITY(1,1) NOT NULL,
                        [created_at] datetime2 NOT NULL,
                        [level] int NOT NULL,
                        [source] varchar(200) NOT NULL,
                        [module] nvarchar(60) NOT NULL,
                        [message] nvarchar(1000) NOT NULL,
                        [correlation_id] varchar(100) NULL,
                        [request_path] nvarchar(300) NULL,
                        [details] nvarchar(max) NULL,
                        CONSTRAINT [PK_app_logs] PRIMARY KEY ([id]))');
                """);

            // 3) Chỉ mục (bỏ qua nếu đã có)
            migrationBuilder.Sql("""
                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_app_logs_correlation_id' AND object_id = OBJECT_ID(N'app_logs'))
                    EXEC(N'CREATE INDEX [IX_app_logs_correlation_id] ON [app_logs] ([correlation_id])');
                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_app_logs_created_at' AND object_id = OBJECT_ID(N'app_logs'))
                    EXEC(N'CREATE INDEX [IX_app_logs_created_at] ON [app_logs] ([created_at])');
                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_app_logs_level_created_at' AND object_id = OBJECT_ID(N'app_logs'))
                    EXEC(N'CREATE INDEX [IX_app_logs_level_created_at] ON [app_logs] ([level], [created_at])');
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("IF OBJECT_ID(N'[app_logs]', N'U') IS NOT NULL DROP TABLE [app_logs];");
        }
    }
}
