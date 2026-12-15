using LiberationFleet.Server.Domain.Entities;

namespace LiberationFleet.Server.Application.Features.SeaMonsters;

public static class SeaMonsterMapper
{
    public static SeaMonsterDto ToDto(SeaMonster monster, string? combatantDisplayName = null) => new()
    {
        Id = monster.Id,
        UserId = monster.UserId,
        Name = monster.Name,
        Description = monster.Description,
        AmountNeeded = monster.AmountNeeded,
        AmountRemaining = monster.AmountRemaining,
        MinimumMonthlyPayment = monster.MinimumMonthlyPayment,
        MonthlyLootAmount = monster.MonthlyLootAmount,
        IsEmergency = monster.IsEmergency,
        Priority = monster.Priority,
        IsVanquished = monster.IsVanquished,
        CreatedAt = monster.CreatedAt,
        VanquishedAt = monster.VanquishedAt,
        CombatantDisplayName = combatantDisplayName
            ?? monster.User?.DisplayName
            ?? monster.User?.Username
    };

    public static IReadOnlyList<SeaMonsterDto> InListOrder(IEnumerable<SeaMonster> monsters)
    {
        var active = monsters
            .Where(m => !m.IsVanquished)
            .OrderBy(m => m.AmountRemaining)
            .ThenBy(m => m.Priority);
        var vanquished = monsters
            .Where(m => m.IsVanquished)
            .OrderByDescending(m => m.VanquishedAt)
            .ThenBy(m => m.Id);
        return active.Concat(vanquished).Select(m => ToDto(m)).ToList();
    }
}
