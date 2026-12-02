using System;
using LifeHub.DataAccessLayer;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeHub.Migrations
{
    /// <summary>
    /// Thêm cột Kết quả (result) và Đối tượng (target) cho system_logs, kèm chỉ mục (action, created_at).
    /// Viết theo kiểu "có rồi thì bỏ qua" vì một số database đã có sẵn các cột này; chạy được ở mọi trạng thái.
    /// </summary>
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261201090000_AddSystemLogResultTarget")]
    public partial class AddSystemLogResultTarget : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // result: chưa có thì thêm (dòng cũ mặc định "success"); có rồi thì vá giá trị rỗng và đặt NOT NULL
            migrationBuilder.Sql("""
                IF COL_LENGTH(N'system_logs', N'result') IS NULL
                    EXEC(N'ALTER TABLE [system_logs] ADD [result] varchar(20) NOT NULL CONSTRAINT [DF_system_logs_result] DEFAULT ''success''');
                ELSE
                BEGIN
                    EXEC(N'UPDATE [system_logs] SET [result] = ''success'' WHERE [result] IS NULL OR [result] = ''''');
                    IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'system_logs') AND name = N'result' AND is_nullable = 1)
                        EXEC(N'ALTER TABLE [system_logs] ALTER COLUMN [result] varchar(20) NOT NULL');
                END
                """);

            migrationBuilder.Sql("""
                IF COL_LENGTH(N'system_logs', N'target') IS NULL
                    EXEC(N'ALTER TABLE [system_logs] ADD [target] nvarchar(200) NULL');
                """);

            migrationBuilder.Sql("""
                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_system_logs_action_created_at' AND object_id = OBJECT_ID(N'system_logs'))
                    EXEC(N'CREATE INDEX [IX_system_logs_action_created_at] ON [system_logs] ([action], [created_at])');
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_system_logs_action_created_at' AND object_id = OBJECT_ID(N'system_logs'))
                    EXEC(N'DROP INDEX [IX_system_logs_action_created_at] ON [system_logs]');
                """);

            migrationBuilder.Sql("""
                DECLARE @df nvarchar(200);
                SELECT @df = dc.name FROM sys.default_constraints dc
                    JOIN sys.columns c ON c.default_object_id = dc.object_id
                    WHERE dc.parent_object_id = OBJECT_ID(N'system_logs') AND c.name = N'result';
                IF @df IS NOT NULL EXEC(N'ALTER TABLE [system_logs] DROP CONSTRAINT [' + @df + N']');
                IF COL_LENGTH(N'system_logs', N'result') IS NOT NULL EXEC(N'ALTER TABLE [system_logs] DROP COLUMN [result]');
                IF COL_LENGTH(N'system_logs', N'target') IS NOT NULL EXEC(N'ALTER TABLE [system_logs] DROP COLUMN [target]');
                """);
        }
    }
}
