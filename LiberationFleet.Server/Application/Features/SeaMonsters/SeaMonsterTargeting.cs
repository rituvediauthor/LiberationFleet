using LiberationFleet.Server.Domain.Entities;

namespace LiberationFleet.Server.Application.Features.SeaMonsters;

/// <summary>
/// Ranks active crew monsters for a Find Target attack amount, then returns only the
/// prefix of that ranking your gift can cover when applied in order.
/// Priority: (1) emergency resolve/progress, (2) loot capacity increase/progress, (3) vanquish count/progress.
/// </summary>
public static class SeaMonsterTargeting
{
    public static IReadOnlyList<SeaMonster> Rank(IEnumerable<SeaMonster> monsters, decimal attackAmount)
    {
        var amount = attackAmount;
        return monsters
            .Where(m => !m.IsVanquished && m.AmountRemaining > 0)
            .Select(m =>
            {
                var applied = Math.Min(amount, m.AmountRemaining);
                var vanquishes = applied >= m.AmountRemaining;
                var emergencyResolved = m.IsEmergency && vanquishes ? 1 : 0;
                var emergencyProgress = m.IsEmergency
                    ? (m.AmountRemaining <= 0 ? 0m : applied / m.AmountRemaining)
                    : 0m;
                var loot = m.MonthlyLootAmount ?? 0m;
                var lootGained = vanquishes ? loot : 0m;
                var lootProgress = !vanquishes && loot > 0 && m.AmountRemaining > 0
                    ? loot * (applied / m.AmountRemaining)
                    : 0m;
                var vanquishCount = vanquishes ? 1 : 0;
                var vanquishProgress = vanquishes
                    ? 1m
                    : (m.AmountRemaining <= 0 ? 0m : applied / m.AmountRemaining);

                return new
                {
                    Monster = m,
                    EmergencyResolved = emergencyResolved,
                    EmergencyProgress = emergencyProgress,
                    LootGained = lootGained,
                    LootProgress = lootProgress,
                    VanquishCount = vanquishCount,
                    VanquishProgress = vanquishProgress
                };
            })
            .OrderByDescending(x => x.EmergencyResolved)
            .ThenByDescending(x => x.EmergencyProgress)
            .ThenByDescending(x => x.LootGained)
            .ThenByDescending(x => x.LootProgress)
            .ThenByDescending(x => x.VanquishCount)
            .ThenByDescending(x => x.VanquishProgress)
            .ThenBy(x => x.Monster.AmountRemaining)
            .ThenBy(x => x.Monster.Id)
            .Select(x => x.Monster)
            .ToList();
    }

    /// <summary>
    /// From a ranked list, keep monsters until the gift is fully allocated against remaining HP
    /// (one pass, no further DB access).
    /// </summary>
    public static IReadOnlyList<SeaMonster> CoverWithGift(IReadOnlyList<SeaMonster> ranked, decimal giftAmount)
    {
        if (giftAmount <= 0 || ranked.Count == 0)
        {
            return Array.Empty<SeaMonster>();
        }

        var selected = new List<SeaMonster>(capacity: ranked.Count);
        var leftover = giftAmount;
        foreach (var monster in ranked)
        {
            if (leftover <= 0)
            {
                break;
            }

            selected.Add(monster);
            leftover -= monster.AmountRemaining;
        }

        return selected;
    }

    /// <summary>Search ranking as if the gift could cover any target (View all).</summary>
    public static IReadOnlyList<SeaMonster> RankUnlimited(IEnumerable<SeaMonster> monsters) =>
        Rank(monsters, decimal.MaxValue);

    public static IReadOnlyList<SeaMonster> RankAndCover(IEnumerable<SeaMonster> monsters, decimal giftAmount) =>
        CoverWithGift(Rank(monsters, giftAmount), giftAmount);
}
