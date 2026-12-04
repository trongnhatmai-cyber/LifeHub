using Microsoft.EntityFrameworkCore;

namespace LifeHub.DataAccessLayer;

/// <summary>
/// Tự động tạo các bảng kế hoạch sinh hoạt (lifestyle_plans, lifestyle_plan_activities, lifestyle_plan_logs)
/// nếu CSDL hiện có chưa chạy migration mới, đảm bảo trang Lifestyle/Plan hoạt động ngay lập tức.
/// </summary>
public static class LifestylePlanSchemaInitializer
{
    public const string EnsureTablesSql = """
        IF OBJECT_ID(N'dbo.lifestyle_plans', N'U') IS NULL
        BEGIN
            CREATE TABLE [dbo].[lifestyle_plans] (
                [id] int IDENTITY(1,1) NOT NULL,
                [user_id] int NOT NULL,
                [name] nvarchar(120) NOT NULL,
                [description] nvarchar(255) NULL,
                [start_date] date NOT NULL,
                [end_date] date NULL,
                [frequency] varchar(20) NOT NULL CONSTRAINT [DF_lifestyle_plans_frequency] DEFAULT ('daily'),
                [is_active] bit NOT NULL CONSTRAINT [DF_lifestyle_plans_is_active] DEFAULT (1),
                [created_at] datetime2 NOT NULL CONSTRAINT [DF_lifestyle_plans_created_at] DEFAULT (GETDATE()),
                [updated_at] datetime2 NULL,
                CONSTRAINT [PK_lifestyle_plans] PRIMARY KEY ([id]),
                CONSTRAINT [FK_lifestyle_plans_users_user_id] FOREIGN KEY ([user_id]) REFERENCES [dbo].[users]([id])
            );
            CREATE INDEX [IX_lifestyle_plans_user_id_is_active] ON [dbo].[lifestyle_plans] ([user_id], [is_active]);
        END;

        IF OBJECT_ID(N'dbo.lifestyle_plan_activities', N'U') IS NULL
        BEGIN
            CREATE TABLE [dbo].[lifestyle_plan_activities] (
                [id] int IDENTITY(1,1) NOT NULL,
                [plan_id] int NOT NULL,
                [name] nvarchar(100) NOT NULL,
                [scheduled_time] time NOT NULL,
                [duration_minutes] int NOT NULL CONSTRAINT [DF_lifestyle_plan_activities_duration] DEFAULT (15),
                [days_of_week] varchar(20) NOT NULL CONSTRAINT [DF_lifestyle_plan_activities_days] DEFAULT ('1,2,3,4,5,6,0'),
                [reminder_minutes] int NOT NULL CONSTRAINT [DF_lifestyle_plan_activities_reminder] DEFAULT (0),
                [sort_order] int NOT NULL CONSTRAINT [DF_lifestyle_plan_activities_sort] DEFAULT (0),
                CONSTRAINT [PK_lifestyle_plan_activities] PRIMARY KEY ([id]),
                CONSTRAINT [FK_lifestyle_plan_activities_lifestyle_plans_plan_id] FOREIGN KEY ([plan_id]) REFERENCES [dbo].[lifestyle_plans]([id]) ON DELETE CASCADE
            );
            CREATE INDEX [IX_lifestyle_plan_activities_plan_id_sort_order] ON [dbo].[lifestyle_plan_activities] ([plan_id], [sort_order]);
        END;

        IF OBJECT_ID(N'dbo.lifestyle_plan_logs', N'U') IS NULL
        BEGIN
            CREATE TABLE [dbo].[lifestyle_plan_logs] (
                [id] int IDENTITY(1,1) NOT NULL,
                [plan_activity_id] int NOT NULL,
                [user_id] int NOT NULL,
                [check_date] date NOT NULL,
                [is_completed] bit NOT NULL CONSTRAINT [DF_lifestyle_plan_logs_is_completed] DEFAULT (1),
                [completed_at] datetime2 NOT NULL CONSTRAINT [DF_lifestyle_plan_logs_completed_at] DEFAULT (GETDATE()),
                CONSTRAINT [PK_lifestyle_plan_logs] PRIMARY KEY ([id]),
                CONSTRAINT [FK_lifestyle_plan_logs_lifestyle_plan_activities_plan_activity_id] FOREIGN KEY ([plan_activity_id]) REFERENCES [dbo].[lifestyle_plan_activities]([id]) ON DELETE CASCADE,
                CONSTRAINT [FK_lifestyle_plan_logs_users_user_id] FOREIGN KEY ([user_id]) REFERENCES [dbo].[users]([id])
            );
            CREATE UNIQUE INDEX [IX_lifestyle_plan_logs_plan_activity_id_check_date] ON [dbo].[lifestyle_plan_logs] ([plan_activity_id], [check_date]);
            CREATE INDEX [IX_lifestyle_plan_logs_user_id_check_date] ON [dbo].[lifestyle_plan_logs] ([user_id], [check_date]);
        END;

        IF COL_LENGTH(N'dbo.lifestyle_logs', N'activity_category') IS NULL
            ALTER TABLE [dbo].[lifestyle_logs] ADD [activity_category] nvarchar(20) NULL;
        IF COL_LENGTH(N'dbo.lifestyle_logs', N'activity_start_time') IS NULL
            ALTER TABLE [dbo].[lifestyle_logs] ADD [activity_start_time] time NULL;
        IF COL_LENGTH(N'dbo.lifestyle_logs', N'activity_location') IS NULL
            ALTER TABLE [dbo].[lifestyle_logs] ADD [activity_location] nvarchar(150) NULL;
        IF COL_LENGTH(N'dbo.lifestyle_logs', N'plan_activity_id') IS NULL
        BEGIN
            ALTER TABLE [dbo].[lifestyle_logs] ADD [plan_activity_id] int NULL;
            CREATE INDEX [IX_lifestyle_logs_plan_activity_id] ON [dbo].[lifestyle_logs] ([plan_activity_id]);
            ALTER TABLE [dbo].[lifestyle_logs] ADD CONSTRAINT [FK_lifestyle_logs_lifestyle_plan_activities_plan_activity_id]
                FOREIGN KEY ([plan_activity_id]) REFERENCES [dbo].[lifestyle_plan_activities]([id]) ON DELETE SET NULL;
        END;
        IF COL_LENGTH(N'dbo.lifestyle_logs', N'sleep_notes') IS NULL
            ALTER TABLE [dbo].[lifestyle_logs] ADD [sleep_notes] nvarchar(255) NULL;
        IF COL_LENGTH(N'dbo.lifestyle_logs', N'activity_notes') IS NULL
            ALTER TABLE [dbo].[lifestyle_logs] ADD [activity_notes] nvarchar(255) NULL;
        """;

    public static async Task EnsureAsync(IServiceProvider services, ILogger logger)
    {
        try
        {
            using var scope = services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.Database.ExecuteSqlRawAsync(EnsureTablesSql);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không thể tự động khởi tạo bảng Kế hoạch sinh hoạt.");
        }
    }
}
