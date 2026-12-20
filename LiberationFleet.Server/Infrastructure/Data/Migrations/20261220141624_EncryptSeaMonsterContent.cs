using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LiberationFleet.Server.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class EncryptSeaMonsterContent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "HasEncryptedContent",
                table: "SeaMonsters",
                type: "bit",
                nullable: false,
                defaultValue: false);

            // Attack rows snapshotted the monster name in plaintext; names now resolve from the monster's E2EE envelope.
            migrationBuilder.Sql("UPDATE [SeaMonsterAttacks] SET [Name] = N''");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "HasEncryptedContent",
                table: "SeaMonsters");
        }
    }
}
