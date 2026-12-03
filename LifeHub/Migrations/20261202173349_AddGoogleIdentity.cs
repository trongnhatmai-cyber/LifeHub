using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeHub.Migrations
{
    /// <inheritdoc />
    public partial class AddGoogleIdentity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Baseline SQL and some existing databases may already contain these
            // objects. Keep this migration safe for both schema setup paths.
            migrationBuilder.Sql("""
                IF COL_LENGTH(N'dbo.users', N'google_subject') IS NULL
                    ALTER TABLE [dbo].[users] ADD [google_subject] nvarchar(255) NULL;
                """);

            migrationBuilder.Sql("""
                IF EXISTS (
                    SELECT 1 FROM sys.columns
                    WHERE [object_id] = OBJECT_ID(N'dbo.users')
                      AND [name] = N'email'
                      AND [max_length] < 254
                )
                BEGIN
                    IF EXISTS (
                        SELECT 1 FROM sys.indexes
                        WHERE [name] = N'IX_users_email'
                          AND [object_id] = OBJECT_ID(N'dbo.users')
                    )
                        DROP INDEX [IX_users_email] ON [dbo].[users];

                    ALTER TABLE [dbo].[users] ALTER COLUMN [email] varchar(254) NOT NULL;
                END;

                IF NOT EXISTS (
                    SELECT 1 FROM sys.indexes
                    WHERE [name] = N'IX_users_email'
                      AND [object_id] = OBJECT_ID(N'dbo.users')
                )
                    CREATE UNIQUE INDEX [IX_users_email] ON [dbo].[users] ([email]);
                """);

            migrationBuilder.Sql("""
                IF NOT EXISTS (
                    SELECT 1 FROM sys.indexes
                    WHERE [name] = N'IX_users_google_subject'
                      AND [object_id] = OBJECT_ID(N'dbo.users')
                )
                    CREATE UNIQUE INDEX [IX_users_google_subject]
                        ON [dbo].[users] ([google_subject])
                        WHERE [google_subject] IS NOT NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF EXISTS (
                    SELECT 1 FROM sys.indexes
                    WHERE [name] = N'IX_users_google_subject'
                      AND [object_id] = OBJECT_ID(N'dbo.users')
                )
                    DROP INDEX [IX_users_google_subject] ON [dbo].[users];

                IF COL_LENGTH(N'dbo.users', N'google_subject') IS NOT NULL
                    ALTER TABLE [dbo].[users] DROP COLUMN [google_subject];

                IF EXISTS (
                    SELECT 1 FROM sys.columns
                    WHERE [object_id] = OBJECT_ID(N'dbo.users')
                      AND [name] = N'email'
                      AND [max_length] > 100
                )
                BEGIN
                    IF EXISTS (
                        SELECT 1 FROM sys.indexes
                        WHERE [name] = N'IX_users_email'
                          AND [object_id] = OBJECT_ID(N'dbo.users')
                    )
                        DROP INDEX [IX_users_email] ON [dbo].[users];

                    ALTER TABLE [dbo].[users] ALTER COLUMN [email] varchar(100) NOT NULL;
                END;

                IF NOT EXISTS (
                    SELECT 1 FROM sys.indexes
                    WHERE [name] = N'IX_users_email'
                      AND [object_id] = OBJECT_ID(N'dbo.users')
                )
                    CREATE UNIQUE INDEX [IX_users_email] ON [dbo].[users] ([email]);
                """);
        }
    }
}
