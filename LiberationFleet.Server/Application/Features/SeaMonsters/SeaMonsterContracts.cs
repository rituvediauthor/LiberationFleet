using LiberationFleet.Server.Domain.Enums;

namespace LiberationFleet.Server.Application.Features.SeaMonsters;

public class SeaMonsterDto
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public SeaMonsterKind Kind { get; set; }
    /// <summary>Legacy plaintext only; empty when <see cref="HasEncryptedContent"/>.</summary>
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool HasEncryptedContent { get; set; }
    /// <summary>Crew-key copy, only when it was encrypted for the viewer's current crew.</summary>
    public SeaMonsterEncryptedContentDto? EncryptedContent { get; set; }
    /// <summary>Personal-key copy, only returned to the owner.</summary>
    public SeaMonsterEncryptedContentDto? OwnerEncryptedContent { get; set; }
    /// <summary>Owner only: crew the crew-key copy targets, so the owner's client can re-key after a crew change.</summary>
    public int? CrewCopyCrewId { get; set; }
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

/// <summary>Opaque E2EE payload of <c>{ name, description }</c>. CrewId is null for the owner copy.</summary>
public class SeaMonsterEncryptedContentDto
{
    public int? CrewId { get; set; }
    public int KeyVersion { get; set; }
    public string Nonce { get; set; } = string.Empty;
    public string Ciphertext { get; set; } = string.Empty;
}

public class SeaMonsterEncryptedContentRequest
{
    public SeaMonsterEncryptedContentDto? CrewCopy { get; set; }
    public SeaMonsterEncryptedContentDto? OwnerCopy { get; set; }
}

public class SeaMonsterAttackDto
{
    public int MonsterId { get; set; }
    public SeaMonsterKind Kind { get; set; }
    /// <summary>Legacy plaintext monster name; empty when the monster is encrypted.</summary>
    public string Name { get; set; } = string.Empty;
    public SeaMonsterEncryptedContentDto? EncryptedContent { get; set; }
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
    /// <summary>Viewer's current crew (whose key new crew copies must use).</summary>
    public int? CrewId { get; set; }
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
    public SeaMonsterKind Kind { get; set; } = SeaMonsterKind.SeaMonster;
    public SeaMonsterEncryptedContentRequest? Encrypted { get; set; }
    public decimal AmountNeeded { get; set; }
    public int? Priority { get; set; }
    public decimal? MinimumMonthlyPayment { get; set; }
    public decimal? MonthlyLootAmount { get; set; }
    public bool IsEmergency { get; set; }
}

public record CrewMonsterWealth(int MonsterCount, decimal CaptiveWealth, int VanquishedMonsterCount, decimal LiberatedWealth);
