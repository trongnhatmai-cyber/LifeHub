using Microsoft.EntityFrameworkCore;

namespace LifeHub.DataAccessLayer;

/// <summary>
/// Sửa cột events.event_type sang nvarchar(50) để hỗ trợ đầy đủ tiếng Việt có dấu,
/// khôi phục các nhãn event_type bị lỗi '?' và khởi tạo bảng pomodoro_goals cho mục tiêu Pomodoro.
/// </summary>
public static class TimeSchemaInitializer
{
    public const string EnsureSchemaSql = """
        IF EXISTS (
            SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS
            WHERE TABLE_NAME = N'events' AND COLUMN_NAME = N'event_type' AND DATA_TYPE = N'varchar'
        )
        BEGIN
            ALTER TABLE [dbo].[events] ALTER COLUMN [event_type] nvarchar(50) NOT NULL;
        END;

        UPDATE [dbo].[events]
        SET [event_type] = CASE
            WHEN [event_type] IN (N'H?p', N'meeting') THEN N'Họp'
            WHEN [event_type] IN (N'S?c kh?e', N'health') THEN N'Sức khỏe'
            WHEN [event_type] IN (N'S? ki?n') THEN N'Sự kiện'
            WHEN [event_type] IN (N'Du l?ch') THEN N'Du lịch'
            WHEN [event_type] IN (N'Gi?i trí') THEN N'Giải trí'
            WHEN [event_type] IN (N'L?p h?c') THEN N'Lớp học'
            WHEN [event_type] IN (N'H?c t?p', N'study') THEN N'Học tập'
            WHEN [event_type] IN (N'Công vi?c', N'work') THEN N'Công việc'
            WHEN [event_type] IN (N'D? án', N'project') THEN N'Dự án'
            WHEN [event_type] IN (N'Sinh ho?t', N'life') THEN N'Sinh hoạt'
            WHEN [event_type] IN (N'Cá nhân', N'personal') THEN N'Cá nhân'
            WHEN [event_type] IN (N'K? thi') THEN N'Kỳ thi'
            WHEN [event_type] IN (N'H?n n?p') THEN N'Hạn nộp'
            WHEN [event_type] IN (N'H?n công vi?c') THEN N'Hạn công việc'
            WHEN [event_type] IN (N'C?t m?c d? án') THEN N'Cột mốc dự án'
            WHEN [event_type] IN (N'Khác', N'other') THEN N'Khác'
            ELSE [event_type]
        END
        WHERE [event_type] LIKE N'%?%'
           OR [event_type] IN (N'meeting', N'health', N'study', N'work', N'project', N'life', N'personal', N'other');

        IF OBJECT_ID(N'dbo.pomodoro_goals', N'U') IS NULL
        BEGIN
            CREATE TABLE [dbo].[pomodoro_goals] (
                [id] int IDENTITY(1,1) NOT NULL,
                [user_id] int NOT NULL,
                [title] nvarchar(150) NOT NULL,
                [task_id] int NULL,
                [goal_id] int NULL,
                [course_id] int NULL,
                [target_minutes] int NOT NULL CONSTRAINT [DF_pomodoro_goals_target_minutes] DEFAULT (25),
                [target_sessions] int NOT NULL CONSTRAINT [DF_pomodoro_goals_target_sessions] DEFAULT (4),
                [completed_sessions] int NOT NULL CONSTRAINT [DF_pomodoro_goals_completed_sessions] DEFAULT (0),
                [notes] nvarchar(500) NULL,
                [is_completed] bit NOT NULL CONSTRAINT [DF_pomodoro_goals_is_completed] DEFAULT (0),
                [created_at] datetime2 NOT NULL CONSTRAINT [DF_pomodoro_goals_created_at] DEFAULT (GETDATE()),
                [updated_at] datetime2 NULL,
                CONSTRAINT [PK_pomodoro_goals] PRIMARY KEY ([id]),
                CONSTRAINT [FK_pomodoro_goals_users_user_id] FOREIGN KEY ([user_id]) REFERENCES [dbo].[users]([id])
            );
            CREATE INDEX [IX_pomodoro_goals_user_id_is_completed] ON [dbo].[pomodoro_goals] ([user_id], [is_completed]);
        END;

        IF COL_LENGTH(N'dbo.habit_logs', N'checked_at') IS NULL
            ALTER TABLE [dbo].[habit_logs] ADD [checked_at] datetime2 NULL;

        IF OBJECT_ID(N'dbo.user_checkins', N'U') IS NULL
        BEGIN
            CREATE TABLE [dbo].[user_checkins] (
                [id] int IDENTITY(1,1) NOT NULL,
                [user_id] int NOT NULL,
                [check_date] date NOT NULL,
                [points_earned] int NOT NULL CONSTRAINT [DF_user_checkins_points] DEFAULT (10),
                [created_at] datetime2 NOT NULL CONSTRAINT [DF_user_checkins_created_at] DEFAULT (GETDATE()),
                CONSTRAINT [PK_user_checkins] PRIMARY KEY ([id]),
                CONSTRAINT [FK_user_checkins_users_user_id] FOREIGN KEY ([user_id]) REFERENCES [dbo].[users]([id])
            );
            CREATE UNIQUE INDEX [IX_user_checkins_user_id_check_date] ON [dbo].[user_checkins] ([user_id], [check_date]);
        END;
        """;

    public static async Task EnsureAsync(IServiceProvider services, ILogger logger)
    {
        try
        {
            using var scope = services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.Database.ExecuteSqlRawAsync(EnsureSchemaSql);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không thể tự động khởi tạo schema Quản lý thời gian.");
        }
    }
}
