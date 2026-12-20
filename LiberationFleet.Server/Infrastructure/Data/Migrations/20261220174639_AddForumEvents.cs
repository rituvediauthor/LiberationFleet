using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LiberationFleet.Server.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddForumEvents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "EventStartsAt",
                table: "ForumPosts",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ForumEventAttendees",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ForumPostId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ForumEventAttendees", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ForumEventAttendees_ForumPosts_ForumPostId",
                        column: x => x.ForumPostId,
                        principalTable: "ForumPosts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ForumEventAttendees_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ForumEventReminders",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ForumPostId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    MinutesBefore = table.Column<int>(type: "int", nullable: false),
                    RemindAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SentAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ForumEventReminders", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ForumEventReminders_ForumPosts_ForumPostId",
                        column: x => x.ForumPostId,
                        principalTable: "ForumPosts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ForumEventReminders_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ForumPosts_EventStartsAt",
                table: "ForumPosts",
                column: "EventStartsAt",
                filter: "[EventStartsAt] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ForumEventAttendees_ForumPostId_UserId",
                table: "ForumEventAttendees",
                columns: new[] { "ForumPostId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ForumEventAttendees_UserId",
                table: "ForumEventAttendees",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_ForumEventReminders_ForumPostId_UserId",
                table: "ForumEventReminders",
                columns: new[] { "ForumPostId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ForumEventReminders_RemindAt",
                table: "ForumEventReminders",
                column: "RemindAt",
                filter: "[SentAt] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ForumEventReminders_UserId",
                table: "ForumEventReminders",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ForumEventAttendees");

            migrationBuilder.DropTable(
                name: "ForumEventReminders");

            migrationBuilder.DropIndex(
                name: "IX_ForumPosts_EventStartsAt",
                table: "ForumPosts");

            migrationBuilder.DropColumn(
                name: "EventStartsAt",
                table: "ForumPosts");
        }
    }
}
