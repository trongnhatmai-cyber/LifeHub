using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeHub.Migrations
{
    /// <inheritdoc />
    public partial class AddTaskCategories : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Kiểm tra an toàn vì Database/Lifehub.sql có thể đã tạo sẵn task_categories và tasks.category_id.
            migrationBuilder.Sql("""
                IF COL_LENGTH(N'tasks', N'category_id') IS NULL
                    EXEC(N'ALTER TABLE [tasks] ADD [category_id] int NULL');

                IF OBJECT_ID(N'[task_categories]', N'U') IS NULL
                    EXEC(N'CREATE TABLE [task_categories] (
                        [id] int NOT NULL IDENTITY(1,1),
                        [user_id] int NOT NULL,
                        [name] nvarchar(100) NOT NULL,
                        [description] nvarchar(500) NULL,
                        [color] varchar(15) NOT NULL,
                        [icon] varchar(30) NOT NULL,
                        CONSTRAINT [PK_task_categories] PRIMARY KEY ([id]),
                        CONSTRAINT [FK_task_categories_users_user_id] FOREIGN KEY ([user_id]) REFERENCES [users] ([id]) ON DELETE NO ACTION
                    )');

                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_tasks_category_id' AND object_id = OBJECT_ID(N'tasks'))
                    EXEC(N'CREATE INDEX [IX_tasks_category_id] ON [tasks] ([category_id])');

                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_task_categories_user_id_name' AND object_id = OBJECT_ID(N'task_categories'))
                    EXEC(N'CREATE UNIQUE INDEX [IX_task_categories_user_id_name] ON [task_categories] ([user_id], [name])');

                IF OBJECT_ID(N'[FK_tasks_task_categories_category_id]', N'F') IS NULL
                    EXEC(N'ALTER TABLE [tasks] ADD CONSTRAINT [FK_tasks_task_categories_category_id] FOREIGN KEY ([category_id]) REFERENCES [task_categories] ([id]) ON DELETE NO ACTION');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF OBJECT_ID(N'[FK_tasks_task_categories_category_id]', N'F') IS NOT NULL
                    EXEC(N'ALTER TABLE [tasks] DROP CONSTRAINT [FK_tasks_task_categories_category_id]');

                IF OBJECT_ID(N'[task_categories]', N'U') IS NOT NULL
                    EXEC(N'DROP TABLE [task_categories]');

                IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_tasks_category_id' AND object_id = OBJECT_ID(N'tasks'))
                    EXEC(N'DROP INDEX [IX_tasks_category_id] ON [tasks]');

                IF COL_LENGTH(N'tasks', N'category_id') IS NOT NULL
                    EXEC(N'ALTER TABLE [tasks] DROP COLUMN [category_id]');
                """);
        }
    }
}
