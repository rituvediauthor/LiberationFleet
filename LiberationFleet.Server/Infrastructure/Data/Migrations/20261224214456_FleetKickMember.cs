using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LiberationFleet.Server.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class FleetKickMember : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<int>(
                name: "TargetCrewId",
                table: "ProposalFleetKickCrews",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<int>(
                name: "TargetUserId",
                table: "ProposalFleetKickCrews",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProposalFleetKickCrews_TargetUserId",
                table: "ProposalFleetKickCrews",
                column: "TargetUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_ProposalFleetKickCrews_Users_TargetUserId",
                table: "ProposalFleetKickCrews",
                column: "TargetUserId",
                principalTable: "Users",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ProposalFleetKickCrews_Users_TargetUserId",
                table: "ProposalFleetKickCrews");

            migrationBuilder.DropIndex(
                name: "IX_ProposalFleetKickCrews_TargetUserId",
                table: "ProposalFleetKickCrews");

            migrationBuilder.DropColumn(
                name: "TargetUserId",
                table: "ProposalFleetKickCrews");

            migrationBuilder.AlterColumn<int>(
                name: "TargetCrewId",
                table: "ProposalFleetKickCrews",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);
        }
    }
}
