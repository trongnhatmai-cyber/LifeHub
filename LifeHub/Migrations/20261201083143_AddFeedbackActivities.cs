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
            migrationBuilder.AddColumn<string>(
                name: "source_page",
                table: "Feedbacks",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "feedback_activities",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    feedback_id = table.Column<int>(type: "int", nullable: false),
                    actor_user_id = table.Column<int>(type: "int", nullable: true),
                    kind = table.Column<int>(type: "int", nullable: false),
                    message = table.Column<string>(type: "nvarchar(max)", maxLength: 5000, nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_feedback_activities", x => x.id);
                    table.ForeignKey(
                        name: "FK_feedback_activities_Feedbacks_feedback_id",
                        column: x => x.feedback_id,
                        principalTable: "Feedbacks",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_feedback_activities_users_actor_user_id",
                        column: x => x.actor_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Feedbacks_status_created_at",
                table: "Feedbacks",
                columns: new[] { "status", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_feedback_activities_actor_user_id",
                table: "feedback_activities",
                column: "actor_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_feedback_activities_feedback_id_created_at",
                table: "feedback_activities",
                columns: new[] { "feedback_id", "created_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "feedback_activities");

            migrationBuilder.DropIndex(
                name: "IX_Feedbacks_status_created_at",
                table: "Feedbacks");

            migrationBuilder.DropColumn(
                name: "source_page",
                table: "Feedbacks");
        }
    }
}
