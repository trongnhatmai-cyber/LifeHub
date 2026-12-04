using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeHub.Migrations
{
    /// <inheritdoc />
    public partial class AddLifestylePlanStorage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {


            migrationBuilder.AddColumn<string>(
                name: "activity_category",
                table: "lifestyle_logs",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "activity_location",
                table: "lifestyle_logs",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "activity_notes",
                table: "lifestyle_logs",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<TimeOnly>(
                name: "activity_start_time",
                table: "lifestyle_logs",
                type: "time",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "plan_activity_id",
                table: "lifestyle_logs",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "sleep_notes",
                table: "lifestyle_logs",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: true);



            migrationBuilder.CreateTable(
                name: "lifestyle_plans",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<int>(type: "int", nullable: false),
                    name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    description = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    start_date = table.Column<DateOnly>(type: "date", nullable: false),
                    end_date = table.Column<DateOnly>(type: "date", nullable: true),
                    frequency = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    is_active = table.Column<bool>(type: "bit", nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lifestyle_plans", x => x.id);
                    table.ForeignKey(
                        name: "FK_lifestyle_plans_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });



            migrationBuilder.CreateTable(
                name: "lifestyle_plan_activities",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    plan_id = table.Column<int>(type: "int", nullable: false),
                    name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    time = table.Column<TimeOnly>(type: "time", nullable: false),
                    duration_min = table.Column<int>(type: "int", nullable: false),
                    days_of_week = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    reminder_min = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lifestyle_plan_activities", x => x.id);
                    table.ForeignKey(
                        name: "FK_lifestyle_plan_activities_lifestyle_plans_plan_id",
                        column: x => x.plan_id,
                        principalTable: "lifestyle_plans",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });


            migrationBuilder.CreateIndex(
                name: "IX_lifestyle_logs_plan_activity_id",
                table: "lifestyle_logs",
                column: "plan_activity_id");









            migrationBuilder.CreateIndex(
                name: "IX_lifestyle_plan_activities_plan_id",
                table: "lifestyle_plan_activities",
                column: "plan_id");

            migrationBuilder.CreateIndex(
                name: "IX_lifestyle_plans_user_id",
                table: "lifestyle_plans",
                column: "user_id");

            migrationBuilder.AddForeignKey(
                name: "FK_lifestyle_logs_lifestyle_plan_activities_plan_activity_id",
                table: "lifestyle_logs",
                column: "plan_activity_id",
                principalTable: "lifestyle_plan_activities",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
True         protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_lifestyle_logs_lifestyle_plan_activities_plan_activity_id",
                table: "lifestyle_logs");



            migrationBuilder.DropTable(
                name: "lifestyle_plan_activities");



            migrationBuilder.DropTable(
                name: "lifestyle_plans");





            migrationBuilder.DropColumn(
                name: "activity_category",
                table: "lifestyle_logs");

            migrationBuilder.DropColumn(
                name: "activity_location",
                table: "lifestyle_logs");

            migrationBuilder.DropColumn(
                name: "activity_notes",
                table: "lifestyle_logs");

            migrationBuilder.DropColumn(
                name: "activity_start_time",
                table: "lifestyle_logs");

            migrationBuilder.DropColumn(
                name: "plan_activity_id",
                table: "lifestyle_logs");

            migrationBuilder.DropColumn(
                name: "sleep_notes",
                table: "lifestyle_logs");
        }
    }
}
