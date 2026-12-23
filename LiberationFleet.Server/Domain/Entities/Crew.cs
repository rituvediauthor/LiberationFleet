using LiberationFleet.Server.Domain;
using LiberationFleet.Server.Domain.Enums;

namespace LiberationFleet.Server.Domain.Entities;

public class Crew
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int MaxSize { get; set; }
    public CrewPrivacy Privacy { get; set; }
    public CrewScope Scope { get; set; }
    /// <summary>ISO 3166-1 alpha-2 country for Local postal-code matching.</summary>
    public string? CountryCode { get; set; }
    public string JoinCode { get; set; } = string.Empty;
    public int CreatedByUserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public bool SeasonStarted { get; set; }
    public DateTime? CurrentSeasonStartDate { get; set; }
    /// <summary>Placeholder start date for the pre-created next-season cycle queue.</summary>
    public DateTime? NextSeasonStartDate { get; set; }
    /// <summary>Placeholder start date for the season after next (keeps ≥2 incomplete cycles when current is done).</summary>
    public DateTime? FollowingSeasonStartDate { get; set; }
    public decimal SeasonMemberCycleCap { get; set; }
    public decimal SeasonNonMemberCycleCap { get; set; }
    /// <summary>UTC calendar year of the last catch-up visibility snapshot.</summary>
    public int CatchUpSnapshotYear { get; set; }
    /// <summary>UTC calendar month of the last catch-up visibility snapshot.</summary>
    public int CatchUpSnapshotMonth { get; set; }
    /// <summary>
    /// UTC calendar year of the last survival-threshold monthly refresh announcement
    /// (gift log + crew notification). Sync may still run later in the month without re-announcing.
    /// </summary>
    public int SurvivalThresholdRefreshYear { get; set; }
    /// <summary>UTC calendar month of the last survival-threshold monthly refresh announcement.</summary>
    public int SurvivalThresholdRefreshMonth { get; set; }
    public bool AllowSurvivalThresholds { get; set; } = true;
    /// <summary>
    /// Percent of monthly giving capacity dedicated to survival thresholds (1–100). Default 50.
    /// </summary>
    public int SurvivalThresholdContributionPercent { get; set; } = 50;
    public bool RequireApprovalForEdits { get; set; } = true;
    /// <summary>
    /// When the approval timer expires with equal approve/reject counts (any tie),
    /// and early settlement when exactly two eligible voters can vote.
    /// </summary>
    public DuoVoteTimeoutMode DuoVoteTimeoutMode { get; set; } = DuoVoteTimeoutMode.AutoReject;
    public bool AutoResolveOverTime { get; set; } = true;
    public int BaseAutoResolveHours { get; set; } = 24;
    public bool ChangeAutoResolveTimerOnFirstReject { get; set; } = true;
    public int AutoResolveHoursAfterFirstReject { get; set; } = 168;
    /// <summary>
    /// Minimum 3-month average contribution (including LoT) to retain financial membership (roles exempt).
    /// </summary>
    public decimal FinancialMembershipContributionFloor { get; set; }
    /// <summary>
    /// LoT-excluded 3-month average must exceed this to allow opting out of in-need; at or below forces in-need.
    /// </summary>
    public decimal InNeedDefaultThreshold { get; set; } = 20m;
    public bool LibraryOfThingsEnabled { get; set; } = true;
    public CycleCapMode MemberCycleCapMode { get; set; } = CycleCapMode.CapacityBased;
    public decimal MemberCycleCapFixedAmount { get; set; }
    public decimal MemberCycleCapMultiplier { get; set; } = 2m;
    public CycleCapMode NonMemberCycleCapMode { get; set; } = CycleCapMode.CapacityBased;
    public decimal NonMemberCycleCapFixedAmount { get; set; }
    public decimal NonMemberCycleCapMultiplier { get; set; } = 0.5m;
    public bool AllowCrewmateFileAttachments { get; set; } = ContentPermissionDefaults.AllowCrewmateFileAttachments;
    public int MinimumCrewmateTenureDaysForAttachments { get; set; } = ContentPermissionDefaults.MinimumCrewmateTenureDaysForAttachments;
    public decimal MinimumContributionForAttachments { get; set; } = ContentPermissionDefaults.MinimumContributionForAttachments;
    public int MinimumCrewmateTenureDaysForProposals { get; set; }
    public decimal MinimumContributionForProposals { get; set; }
    public bool AllowCrossCrewGiving { get; set; }
    public string? ImageResourceId { get; set; }

    /// <summary>Who proposed (or directly set) the current image, so members can report/block them.</summary>
    public int? ImageSetByUserId { get; set; }

    public User CreatedByUser { get; set; } = null!;
    public ICollection<CrewMembership> Memberships { get; set; } = new List<CrewMembership>();
    public ICollection<CrewAllowedZipCode> AllowedZipCodes { get; set; } = new List<CrewAllowedZipCode>();
}
