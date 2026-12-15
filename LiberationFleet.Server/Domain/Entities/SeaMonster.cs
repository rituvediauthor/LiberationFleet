namespace LiberationFleet.Server.Domain.Entities;

public class SeaMonster
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal AmountNeeded { get; set; }
    public decimal AmountRemaining { get; set; }
    public decimal? MinimumMonthlyPayment { get; set; }
    /// <summary>
    /// Monthly amount the combatant will contribute to the crew once this monster is vanquished (loot).
    /// </summary>
    public decimal? MonthlyLootAmount { get; set; }
    public bool IsEmergency { get; set; }
    public int Priority { get; set; }
    public bool IsVanquished { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? VanquishedAt { get; set; }

    public User User { get; set; } = null!;
    public ICollection<SeaMonsterAttack> Attacks { get; set; } = new List<SeaMonsterAttack>();
}
