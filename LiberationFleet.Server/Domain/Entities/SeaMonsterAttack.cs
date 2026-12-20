namespace LiberationFleet.Server.Domain.Entities;

public class SeaMonsterAttack
{
    public int Id { get; set; }
    public int GiftId { get; set; }
    public int MonsterId { get; set; }
    /// <summary>Unused (always blank): names are E2EE on the monster and resolved client-side.</summary>
    public string Name { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTime CreatedAt { get; set; }

    public Gift Gift { get; set; } = null!;
    public SeaMonster Monster { get; set; } = null!;
}
