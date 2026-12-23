using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LiberationFleet.Server.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddImageSetByUserId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ImageSetByUserId",
                table: "Fleets",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ImageSetByUserId",
                table: "Crews",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ImageSetByUserId",
                table: "Fleets");

            migrationBuilder.DropColumn(
                name: "ImageSetByUserId",
                table: "Crews");
        }
    }
}
