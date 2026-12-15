namespace LiberationFleet.Server.Application.Features.SeaMonsters;

public class SeaMonsterDto
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal AmountNeeded { get; set; }
    public decimal AmountRemaining { get; set; }
    public decimal? MinimumMonthlyPayment { get; set; }
    public decimal? MonthlyLootAmount { get; set; }
    public bool IsEmergency { get; set; }
    public int Priority { get; set; }
    public bool IsVanquished { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? VanquishedAt { get; set; }
    /// <summary>Display name of the combatant who reported the monster.</summary>
    public string? CombatantDisplayName { get; set; }
}

public class SeaMonsterAttackDto
{
    public int MonsterId { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Amount { get; set; }
}

public class SeaMonsterResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public SeaMonsterDto? Monster { get; set; }
}

public class SeaMonsterListResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public IReadOnlyList<SeaMonsterDto> Items { get; set; } = Array.Empty<SeaMonsterDto>();
}

public class SeaMonsterAttackResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public SeaMonsterDto? Monster { get; set; }
    public SeaMonsterAttackDto? Attack { get; set; }
    public int? GiftId { get; set; }
}

public class AttackMonsterRequest
{
    public decimal Amount { get; set; }
    public int? CrewPaymentPlatformId { get; set; }
}

public class FindSeaMonsterTargetsRequest
{
    public decimal Amount { get; set; }
}

public class CreateSeaMonsterRequest
{
    public string? Name { get; set; }
    public string? Description { get; set; }
    public decimal AmountNeeded { get; set; }
    public int? Priority { get; set; }
    public decimal? MinimumMonthlyPayment { get; set; }
    public decimal? MonthlyLootAmount { get; set; }
    public bool IsEmergency { get; set; }
}

public record CrewMonsterWealth(int MonsterCount, decimal CaptiveWealth, int VanquishedMonsterCount, decimal LiberatedWealth);
