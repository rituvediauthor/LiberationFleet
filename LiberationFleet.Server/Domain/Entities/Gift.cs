using LiberationFleet.Server.Domain.Enums;

namespace LiberationFleet.Server.Domain.Entities;

public class Gift
{
    public int Id { get; set; }
    public int CrewId { get; set; }
    public int GiverUserId { get; set; }
    public int RecipientUserId { get; set; }
    public int? MiddlemanUserId { get; set; }
    /// <summary>
    /// When set, an organizer/accountant recorded this gift while impersonating
    /// <see cref="GiverUserId"/>. Kept on claim-merge for transparency.
    /// </summary>
    public int? ImpersonatedByUserId { get; set; }
    /// <summary>
    /// User who confirmed this gift as received (recipient or organizer/accountant).
    /// Set when <see cref="VerificationStatus"/> becomes <see cref="GiftVerificationStatus.Verified"/>.
    /// </summary>
    public int? VerifiedByUserId { get; set; }
    public GiftType Type { get; set; }
    public decimal Amount { get; set; }
    public int? CrewPaymentPlatformId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public int? InitiatedGiftId { get; set; }
    public bool IsSurvivalThreshold { get; set; }
    public bool IsRepresentativeGift { get; set; }
    public bool CountsTowardReception { get; set; } = true;
    public bool IsCustomGift { get; set; }
    public CustomGiftCategory? CustomGiftCategory { get; set; }
    public bool CountsTowardContribution { get; set; } = true;
    /// <summary>
    /// When true, included in 3-month giving-capacity averages used for cycle caps.
    /// Sea Monster attack gifts set this false so bonuses do not inflate capacity.
    /// </summary>
    public bool CountsTowardGivingCapacity { get; set; } = true;
    public bool ReceptionApplied { get; set; }
    public GiftVerificationStatus VerificationStatus { get; set; } = GiftVerificationStatus.Pending;
    public int? EmergencyRequestId { get; set; }
    public int? SeasonCycleId { get; set; }
    /// <summary>
    /// When set, a survival-threshold gift applies only to this monthly threshold row
    /// (rollover months for the same crewmate burn down independently).
    /// </summary>
    public int? MonthlySurvivalThresholdId { get; set; }
    /// <summary>
    /// Plaintext good/service title for Library of Things contribution gifts (gift history display).
    /// Encrypted gift-log messages still carry the title separately for the crew gift log.
    /// </summary>
    public string? LibraryItemTitle { get; set; }

    public Crew Crew { get; set; } = null!;
    public User GiverUser { get; set; } = null!;
    public User RecipientUser { get; set; } = null!;
    public User? MiddlemanUser { get; set; }
    public User? ImpersonatedByUser { get; set; }
    public User? VerifiedByUser { get; set; }
    public Gift? InitiatedGift { get; set; }
    public CrewPaymentPlatform? CrewPaymentPlatform { get; set; }
    public SeasonCycle? SeasonCycle { get; set; }
    public MonthlySurvivalThreshold? MonthlySurvivalThreshold { get; set; }
    public ICollection<GiftComment> Comments { get; set; } = new List<GiftComment>();
    public ICollection<GiftLike> Likes { get; set; } = new List<GiftLike>();
}
