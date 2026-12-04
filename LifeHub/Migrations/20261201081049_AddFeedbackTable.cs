using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeHub.Migrations
{
    /// <inheritdoc />
    public partial class AddFeedbackTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF OBJECT_ID(N'[Feedbacks]', N'U') IS NULL
                    EXEC(N'CREATE TABLE [Feedbacks] (
                        [id] int NOT NULL IDENTITY(1,1),
                        [user_id] int NOT NULL,
                        [type] int NOT NULL,
                        [title] nvarchar(150) NOT NULL,
                        [content] nvarchar(max) NOT NULL,
                        [status] int NOT NULL,
                        [admin_reply] nvarchar(max) NULL,
                        [handled_by_user_id] int NULL,
                        [created_at] datetime2 NOT NULL,
                        [updated_at] datetime2 NULL,
                        [resolved_at] datetime2 NULL,
                        CONSTRAINT [PK_Feedbacks] PRIMARY KEY ([id]),
                        CONSTRAINT [FK_Feedbacks_users_handled_by_user_id] FOREIGN KEY ([handled_by_user_id]) REFERENCES [users] ([id]) ON DELETE NO ACTION,
                        CONSTRAINT [FK_Feedbacks_users_user_id] FOREIGN KEY ([user_id]) REFERENCES [users] ([id]) ON DELETE NO ACTION
                    )');

                IF OBJECT_ID(N'[google_drive_connections]', N'U') IS NULL
                    EXEC(N'CREATE TABLE [google_drive_connections] (
                        [id] int NOT NULL IDENTITY(1,1),
                        [user_id] int NOT NULL,
                        [encrypted_refresh_token] nvarchar(2048) NOT NULL,
                        [connected_at] datetime2 NOT NULL,
                        [updated_at] datetime2 NOT NULL,
                        CONSTRAINT [PK_google_drive_connections] PRIMARY KEY ([id]),
                        CONSTRAINT [FK_google_drive_connections_users_user_id] FOREIGN KEY ([user_id]) REFERENCES [users] ([id]) ON DELETE NO ACTION
                    )');

                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Feedbacks_handled_by_user_id' AND object_id = OBJECT_ID(N'Feedbacks'))
                    EXEC(N'CREATE INDEX [IX_Feedbacks_handled_by_user_id] ON [Feedbacks] ([handled_by_user_id])');

                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Feedbacks_user_id' AND object_id = OBJECT_ID(N'Feedbacks'))
                    EXEC(N'CREATE INDEX [IX_Feedbacks_user_id] ON [Feedbacks] ([user_id])');

                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_google_drive_connections_user_id' AND object_id = OBJECT_ID(N'google_drive_connections'))
                    EXEC(N'CREATE UNIQUE INDEX [IX_google_drive_connections_user_id] ON [google_drive_connections] ([user_id])');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF OBJECT_ID(N'[Feedbacks]', N'U') IS NOT NULL
                    EXEC(N'DROP TABLE [Feedbacks]');
                IF OBJECT_ID(N'[google_drive_connections]', N'U') IS NOT NULL
                    EXEC(N'DROP TABLE [google_drive_connections]');
                """);
        }
    }
}
