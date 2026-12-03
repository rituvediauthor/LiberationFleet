using LiberationFleet.Server.Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LiberationFleet.Server.Infrastructure.Data.Migrations;

/// <summary>
/// Adds configurable percent of monthly giving capacity dedicated to survival thresholds.
/// </summary>
[DbContext(typeof(ApplicationDbContext))]
[Migration("20261203130000_AddSurvivalThresholdContributionPercent")]
public partial class AddSurvivalThresholdContributionPercent : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "SurvivalThresholdContributionPercent",
            table: "Crews",
            type: "int",
            nullable: false,
            defaultValue: 50);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "SurvivalThresholdContributionPercent",
            table: "Crews");
    }
}
