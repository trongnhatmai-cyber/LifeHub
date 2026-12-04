using LifeHub.DataAccessLayer;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeHub.Migrations
{
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261204060000_AddLifestylePlans")]
    public partial class AddLifestylePlans : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(LifestylePlanSchemaInitializer.EnsureTablesSql);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF OBJECT_ID(N'dbo.lifestyle_plan_logs', N'U') IS NOT NULL
                    DROP TABLE [dbo].[lifestyle_plan_logs];
                IF OBJECT_ID(N'dbo.lifestyle_plan_activities', N'U') IS NOT NULL
                    DROP TABLE [dbo].[lifestyle_plan_activities];
                IF OBJECT_ID(N'dbo.lifestyle_plans', N'U') IS NOT NULL
                    DROP TABLE [dbo].[lifestyle_plans];
                """);
        }
    }
}
