using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeHub.Migrations
{
    /// <inheritdoc />
    public partial class AddSavingsGoalColor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF COL_LENGTH(N'savings_goals', N'color') IS NULL
                    EXEC(N'ALTER TABLE [savings_goals] ADD [color] varchar(15) NULL');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF COL_LENGTH(N'savings_goals', N'color') IS NOT NULL
                    EXEC(N'ALTER TABLE [savings_goals] DROP COLUMN [color]');
                """);
        }
    }
}
