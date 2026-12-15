using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using LiberationFleet.Server.Infrastructure.Data;

#nullable disable

namespace LiberationFleet.Server.Infrastructure.Data.Migrations
{
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261215180000_BattleQuartersSeaMonsterFields")]
    public partial class BattleQuartersSeaMonsterFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "CountsTowardGivingCapacity",
                table: "Gifts",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "SeaMonsters",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsEmergency",
                table: "SeaMonsters",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "MonthlyLootAmount",
                table: "SeaMonsters",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CountsTowardGivingCapacity",
                table: "Gifts");

            migrationBuilder.DropColumn(
                name: "Description",
                table: "SeaMonsters");

            migrationBuilder.DropColumn(
                name: "IsEmergency",
                table: "SeaMonsters");

            migrationBuilder.DropColumn(
                name: "MonthlyLootAmount",
                table: "SeaMonsters");
        }
    }
}
