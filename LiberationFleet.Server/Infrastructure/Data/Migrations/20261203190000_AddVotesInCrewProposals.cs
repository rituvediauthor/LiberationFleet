using LiberationFleet.Server.Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LiberationFleet.Server.Infrastructure.Data.Migrations;

/// <summary>
/// Adds per-user preference to count as an eligible voter on crew proposals.
/// </summary>
[DbContext(typeof(ApplicationDbContext))]
[Migration("20261203190000_AddVotesInCrewProposals")]
public partial class AddVotesInCrewProposals : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "VotesInCrewProposals",
            table: "Users",
            type: "bit",
            nullable: false,
            defaultValue: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "VotesInCrewProposals",
            table: "Users");
    }
}
