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
            // Các migration trước (InitialCreate, AddSystemLogResultTarget, AddAppLogs, AddSystemSettings)
            // đã tạo sẵn system_logs, app_logs và system_settings. Migration này chỉ kiểm tra bổ sung
            // an toàn nếu bảng/cột chưa tồn tại để tránh lỗi trùng tên object khi chạy Update-Database.
            migrationBuilder.Sql("""
                IF COL_LENGTH(N'system_logs', N'result') IS NULL
                    EXEC(N'ALTER TABLE [system_logs] ADD [result] varchar(20) NOT NULL CONSTRAINT [DF_system_logs_result] DEFAULT ''success''');

                IF COL_LENGTH(N'system_logs', N'target') IS NULL
                    EXEC(N'ALTER TABLE [system_logs] ADD [target] nvarchar(200) NULL');

                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_system_logs_user_id' AND object_id = OBJECT_ID(N'system_logs'))
                    EXEC(N'CREATE INDEX [IX_system_logs_user_id] ON [system_logs] ([user_id])');

                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_system_logs_action_created_at' AND object_id = OBJECT_ID(N'system_logs'))
                    EXEC(N'CREATE INDEX [IX_system_logs_action_created_at] ON [system_logs] ([action], [created_at])');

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
                        CONSTRAINT [PK_app_logs] PRIMARY KEY ([id])
                    )');

                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_app_logs_correlation_id' AND object_id = OBJECT_ID(N'app_logs'))
                    EXEC(N'CREATE INDEX [IX_app_logs_correlation_id] ON [app_logs] ([correlation_id])');

                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_app_logs_created_at' AND object_id = OBJECT_ID(N'app_logs'))
                    EXEC(N'CREATE INDEX [IX_app_logs_created_at] ON [app_logs] ([created_at])');

                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_app_logs_level_created_at' AND object_id = OBJECT_ID(N'app_logs'))
                    EXEC(N'CREATE INDEX [IX_app_logs_level_created_at] ON [app_logs] ([level], [created_at])');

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
                        CONSTRAINT [PK_system_settings] PRIMARY KEY ([id])
                    )');
                """);
        }


        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Giữ an toàn: không xóa system_logs/app_logs do các migration gốc quản lý.
        }

    }
}
