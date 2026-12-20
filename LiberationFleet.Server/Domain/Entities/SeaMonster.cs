using LiberationFleet.Server.Domain.Enums;

namespace LiberationFleet.Server.Domain.Entities;

public class SeaMonster
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public SeaMonsterKind Kind { get; set; } = SeaMonsterKind.SeaMonster;
    /// <summary>Legacy plaintext only; blank once <see cref="HasEncryptedContent"/> (name lives in E2EE envelopes).</summary>
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool HasEncryptedContent { get; set; }
    public decimal AmountNeeded { get; set; }
    public decimal AmountRemaining { get; set; }
    public decimal? MinimumMonthlyPayment { get; set; }
    /// <summary>
    /// Sea monster: monthly amount the combatant will contribute to the crew once vanquished (loot).
    /// Treasure map: potential monthly or per-service value the treasure will bring or save the crew.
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
