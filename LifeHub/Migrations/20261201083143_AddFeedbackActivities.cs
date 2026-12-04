using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeHub.Migrations
{
    /// <inheritdoc />
    public partial class AddFeedbackActivities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF COL_LENGTH(N'Feedbacks', N'source_page') IS NULL
                    EXEC(N'ALTER TABLE [Feedbacks] ADD [source_page] nvarchar(100) NULL');

                IF OBJECT_ID(N'[feedback_activities]', N'U') IS NULL
                    EXEC(N'CREATE TABLE [feedback_activities] (
                        [id] int NOT NULL IDENTITY(1,1),
                        [feedback_id] int NOT NULL,
                        [actor_user_id] int NULL,
                        [kind] int NOT NULL,
                        [message] nvarchar(max) NOT NULL,
                        [created_at] datetime2 NOT NULL,
                        CONSTRAINT [PK_feedback_activities] PRIMARY KEY ([id]),
                        CONSTRAINT [FK_feedback_activities_Feedbacks_feedback_id] FOREIGN KEY ([feedback_id]) REFERENCES [Feedbacks] ([id]) ON DELETE CASCADE,
                        CONSTRAINT [FK_feedback_activities_users_actor_user_id] FOREIGN KEY ([actor_user_id]) REFERENCES [users] ([id]) ON DELETE NO ACTION
                    )');

                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Feedbacks_status_created_at' AND object_id = OBJECT_ID(N'Feedbacks'))
                    EXEC(N'CREATE INDEX [IX_Feedbacks_status_created_at] ON [Feedbacks] ([status], [created_at])');

                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_feedback_activities_actor_user_id' AND object_id = OBJECT_ID(N'feedback_activities'))
                    EXEC(N'CREATE INDEX [IX_feedback_activities_actor_user_id] ON [feedback_activities] ([actor_user_id])');

                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_feedback_activities_feedback_id_created_at' AND object_id = OBJECT_ID(N'feedback_activities'))
                    EXEC(N'CREATE INDEX [IX_feedback_activities_feedback_id_created_at] ON [feedback_activities] ([feedback_id], [created_at])');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF OBJECT_ID(N'[feedback_activities]', N'U') IS NOT NULL
                    EXEC(N'DROP TABLE [feedback_activities]');

                IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Feedbacks_status_created_at' AND object_id = OBJECT_ID(N'Feedbacks'))
                    EXEC(N'DROP INDEX [IX_Feedbacks_status_created_at] ON [Feedbacks]');

                IF COL_LENGTH(N'Feedbacks', N'source_page') IS NOT NULL
                    EXEC(N'ALTER TABLE [Feedbacks] DROP COLUMN [source_page]');
                """);
        }
    }
}
