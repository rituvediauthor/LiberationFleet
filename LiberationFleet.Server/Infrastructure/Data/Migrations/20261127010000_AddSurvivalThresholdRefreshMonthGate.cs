using LiberationFleet.Server.Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LiberationFleet.Server.Infrastructure.Data.Migrations;

/// <summary>
/// Gates the "survival thresholds refreshed" celebration to once per crew per UTC month.
/// Backfills from the latest SurvivalThresholdsRefreshed gift log entry when present.
/// </summary>
[DbContext(typeof(ApplicationDbContext))]
[Migration("20261127010000_AddSurvivalThresholdRefreshMonthGate")]
public partial class AddSurvivalThresholdRefreshMonthGate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "SurvivalThresholdRefreshMonth",
            table: "Crews",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "SurvivalThresholdRefreshYear",
            table: "Crews",
            type: "int",
            nullable: false,
            defaultValue: 0);

        // GiftType.SurvivalThresholdsRefreshed = 5
        migrationBuilder.Sql("""
            UPDATE c
            SET c.SurvivalThresholdRefreshYear = DATEPART(year, latest.CreatedAt),
                c.SurvivalThresholdRefreshMonth = DATEPART(month, latest.CreatedAt)
            FROM Crews c
            INNER JOIN (
                SELECT g.CrewId, MAX(g.CreatedAt) AS CreatedAt
                FROM Gifts g
                WHERE g.Type = 5
                GROUP BY g.CrewId
            ) latest ON latest.CrewId = c.Id;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "SurvivalThresholdRefreshMonth",
            table: "Crews");

        migrationBuilder.DropColumn(
            name: "SurvivalThresholdRefreshYear",
            table: "Crews");
    }
}
