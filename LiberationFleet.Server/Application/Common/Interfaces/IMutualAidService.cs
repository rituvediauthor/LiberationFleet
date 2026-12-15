using LiberationFleet.Server.Application.Features.Crews;
using LiberationFleet.Server.Application.Features.Gifts.Contracts;
using LiberationFleet.Server.Application.Services;
using LiberationFleet.Server.Domain.Entities;
using LiberationFleet.Server.Domain.Enums;

namespace LiberationFleet.Server.Application.Common.Interfaces;

public interface IMutualAidService
{
    Task<SeasonStatusDto> GetSeasonStatusAsync(int userId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ReceptionOrderEntryDto>> GetReceptionOrderAsync(
        int userId,
        int limit = 30,
        bool requireGiverInSeason = true,
        bool excludeSelfAsRecipient = true,
        bool forRecordGift = false,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ReceptionOrderEntryDto>> GetReceptionOrderForCrewAsGiverAsync(
        int targetCrewId,
        int giverUserId,
        bool forRecordGift = false,
        bool excludeSelfAsRecipient = true,
        IReadOnlyList<CrewMemberPlatforms>? additionalMembersForMiddlemen = null,
        int? maxEntries = null,
        CancellationToken cancellationToken = default);
    Task<NextAidDto?> GetNextAidAsync(int userId, CancellationToken cancellationToken = default);
    Task<SeasonReadyResultDto> MarkSeasonReadyAsync(int userId, CancellationToken cancellationToken = default);
    Task<SeasonSetupSaveResultDto> SaveSeasonSetupAsync(int userId, decimal estimatedMonthlyContribution, CancellationToken cancellationToken = default);
    Task<SeasonSetupSaveResultDto> ClearSeasonReadyAsync(int userId, CancellationToken cancellationToken = default);
    /// <summary>
    /// Starts the first season for a crew from ready + auto-join (primed) members. Requires at least 3 participants.
    /// </summary>
    Task<bool> StartSeasonFromReadyAndPrimedAsync(int crewId, CancellationToken cancellationToken = default);
    Task ApplyGiftReceptionAsync(Gift gift, CancellationToken cancellationToken = default);
    Task ApplyGiftReceptionForUserAsync(Gift gift, int recipientUserId, CancellationToken cancellationToken = default);
    /// <summary>
    /// When a gift newly counts toward lifetime contributions and the giver has a
    /// <c>LifetimeContributionOverride</c>, bump that override by the gift amount so
    /// confirmed gifts keep increasing lifetime totals.
    /// </summary>
    Task CreditLifetimeContributionForGiftAsync(Gift gift, CancellationToken cancellationToken = default);
    Task OnCrewmatePriorityChangedAsync(int userId, CancellationToken cancellationToken = default);
    Task OnInNeedOfAidChangedAsync(int userId, bool isInNeedOfAid, CancellationToken cancellationToken = default);
    Task EnsureCurrentMonthSurvivalThresholdsAsync(int userId, CancellationToken cancellationToken = default);
    /// <summary>
    /// Recalculates priority scores including contributions and reorders unlocked cycle units.
    /// </summary>
    Task OnCrewContributionsChangedAsync(int crewId, CancellationToken cancellationToken = default);
    /// <summary>
    /// Ends the current season when all in-need cycles are satisfied (production rollover).
    /// </summary>
    Task TryEndSeasonIfCompleteAsync(int crewId, CancellationToken cancellationToken = default);
    /// <summary>
    /// Ensures current-season participants each have a next-season primary cycle.
    /// </summary>
    Task EnsureNextSeasonCyclesAsync(int crewId, CancellationToken cancellationToken = default);
    Task RecalculateCapsAfterMembershipChangeAsync(int crewId, CancellationToken cancellationToken = default);
    Task<decimal> GetPriorityScoreForUserAsync(
        int userId,
        int crewId,
        CancellationToken cancellationToken = default,
        bool excludeActiveSeasonContributions = false,
        bool assumeInNeedNonOrganizerForLot = false,
        DateTime? seasonStartAnchor = null);
    Task<PriorityScoreBreakdown> GetPriorityScoreBreakdownForUserAsync(
        int userId,
        int crewId,
        CancellationToken cancellationToken = default,
        bool excludeActiveSeasonContributions = false,
        bool assumeInNeedNonOrganizerForLot = false,
        DateTime? seasonStartAnchor = null);
    /// <summary>
    /// Giving-season and Library of Things breakdowns for one crewmate, sharing the crew-wide reads.
    /// </summary>
    Task<(PriorityScoreBreakdown GivingSeason, PriorityScoreBreakdown Library)> GetProfilePriorityBreakdownsAsync(
        int userId,
        int crewId,
        CancellationToken cancellationToken = default);
    /// <summary>
    /// Library of Things priority scores for many memberships. Crew-wide reads run once per crew.
    /// </summary>
    Task<IReadOnlyDictionary<int, decimal>> GetLibraryPriorityScoresForMembersAsync(
        IReadOnlyList<CrewMembership> members,
        CancellationToken cancellationToken = default);
    /// <summary>
    /// Giving-season priority scores for many memberships. Crew-wide reads run once per crew.
    /// </summary>
    Task<IReadOnlyDictionary<int, decimal>> GetGivingPriorityScoresForMembersAsync(
        IReadOnlyList<CrewMembership> members,
        DateTime? seasonStartAnchor = null,
        CancellationToken cancellationToken = default);
    Task<decimal> GetCrewMonthlyGivingCapacityAsync(int crewId, CancellationToken cancellationToken = default);
    Task<decimal> GetMonthlyContributionExcludingLotAsync(int userId, int crewId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<int>> GetLockedCycleUserIdsAsync(int crewId, CancellationToken cancellationToken = default);
    Task<bool> IsFinancialMemberAsync(
        int userId,
        int crewId,
        CrewMembership membership,
        CancellationToken cancellationToken = default,
        bool excludeActiveSeasonContributions = false,
        bool ignoreOrganizerRole = false);
    Task EnsureMemberInActiveSeasonAsync(
        int crewId,
        CrewMembership membership,
        CancellationToken cancellationToken = default);
    /// <summary>
    /// If the member already has current-season cycle entries but IsInSeason is false,
    /// flips the membership flags. Does not create new season rows or auto-join.
    /// </summary>
    Task<bool> TryMarkInSeasonFromExistingEntriesAsync(
        int crewId,
        CrewMembership membership,
        CancellationToken cancellationToken = default);
    /// <summary>
    /// Ensures a primary season cycle exists for the member in the current season (correct reception order).
    /// </summary>
    Task EnsurePrimarySeasonCycleExistsAsync(
        int crewId,
        CrewMembership membership,
        CancellationToken cancellationToken = default);
    /// <summary>
    /// Applies season accounting (cycle reception/lock/order + survival thresholds) for a crewmate.
    /// When no season is active, persists a draft on the membership instead.
    /// </summary>
    Task ApplyAidSeasonAccountingAsync(
        int crewId,
        CrewMembership membership,
        AidSeasonAccountingDto accounting,
        bool persistAsDraftWhenNoSeason,
        CancellationToken cancellationToken = default);
    /// <summary>Organizer/accountant editor: all active thresholds + season cycles.</summary>
    Task<ReceptionOrderEditorResponse> GetReceptionOrderEditorAsync(
        int userId,
        CancellationToken cancellationToken = default);
    /// <summary>Applies threshold/cycle edits immediately (no proposal).</summary>
    Task<SaveReceptionOrderEditorResponse> SaveReceptionOrderEditorAsync(
        int userId,
        SaveReceptionOrderEditorRequest request,
        CancellationToken cancellationToken = default);
    Task RemoveMemberFromSeasonAsync(int crewId, int userId, CancellationToken cancellationToken = default);
    Task RecordEmergencySacrificeAsync(int crewId, int sacrificerUserId, CancellationToken cancellationToken = default);
    Task RecordIntermediaryFailureAsync(int crewId, int intermediaryUserId, CancellationToken cancellationToken = default);
    /// <summary>Clears the consecutive intermediary failure streak after a successful completion.</summary>
    Task RecordIntermediarySuccessAsync(int crewId, int intermediaryUserId, CancellationToken cancellationToken = default);
    IReadOnlyList<int> FindMiddlemen(int giverUserId, int recipientUserId, IReadOnlyList<CrewMemberPlatforms> members);
}

public class SeasonStatusDto
{
    public bool SeasonStarted { get; set; }
    public bool UserInSeason { get; set; }
    public bool UserSeasonReady { get; set; }
    public int ReadyCount { get; set; }
    /// <summary>True when at least 3 members are ready and no start-season proposal is pending.</summary>
    public bool CanStartSeason { get; set; }
    public bool HasPendingStartSeasonProposal { get; set; }
    public int? PendingStartSeasonProposalId { get; set; }
    public decimal? EstimatedMonthlyContribution { get; set; }
}

public class SeasonSetupSaveResultDto
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public SeasonStatusDto? Status { get; set; }
}

public class SeasonReadyResultDto
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public bool SeasonStarted { get; set; }
    public SeasonStatusDto? Status { get; set; }
}

public class ReceptionOrderEntryDto
{
    public int UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public decimal AmountNeeded { get; set; }
    public string EntryType { get; set; } = string.Empty;
    public int? ThresholdId { get; set; }
    /// <summary>Calendar year for survival-threshold entries (with <see cref="Month"/>).</summary>
    public int? Year { get; set; }
    /// <summary>Calendar month 1–12 for survival-threshold entries (with <see cref="Year"/>).</summary>
    public int? Month { get; set; }
    public int? CycleUserId { get; set; }
    public int? SeasonCycleId { get; set; }
    public IReadOnlyList<MiddlemanOptionDto> MiddlemanOptions { get; set; } = Array.Empty<MiddlemanOptionDto>();
    public int? DefaultMiddlemanId { get; set; }
    public bool NoSuitableMiddleman { get; set; }
    public IReadOnlyList<int> GiverPlatformIds { get; set; } = Array.Empty<int>();
    public IReadOnlyList<int> RecipientPlatformIds { get; set; } = Array.Empty<int>();
    public IReadOnlyList<int> CommonPlatformIds { get; set; } = Array.Empty<int>();
    public string? RecipientPreferredPlatformName { get; set; }
    public string? RecipientPreferredPlatformHandle { get; set; }
    public IReadOnlyList<PlatformAccountDto> RecipientPlatformAccounts { get; set; } = Array.Empty<PlatformAccountDto>();
    /// <summary>Pending unverified gifts already counted in AmountNeeded (optimistic).</summary>
    public bool HasUnverifiedPending { get; set; }
    public decimal PendingUnverifiedAmount { get; set; }
    /// <summary>True for Representative entries: no cap; AmountNeeded is not a remaining-need figure.</summary>
    public bool IsUnlimitedNeed { get; set; }
    /// <summary>Split segment that funds the emergency requester.</summary>
    public bool IsEmergencyCycle { get; set; }
    /// <summary>Split payback segment for the offerer who sacrificed cycle capacity.</summary>
    public bool IsPaybackCycle { get; set; }
}

public class PlatformAccountDto
{
    public int PlatformId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Handle { get; set; } = string.Empty;
}

public class MiddlemanOptionDto
{
    public int UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public IReadOnlyList<int> CommonPlatformIds { get; set; } = Array.Empty<int>();
    public IReadOnlyList<PlatformAccountDto> PlatformAccounts { get; set; } = Array.Empty<PlatformAccountDto>();
}

public class NextAidDto
{
    public string RecipientName { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public bool IsCurrentUserRecipient { get; set; }
    /// <summary>True when the next-aid recipient is in the viewer's crew (always true for crew next-aid).</summary>
    public bool IsSameCrew { get; set; }
    public int? RecipientUserId { get; set; }
    public int? RecipientCrewId { get; set; }
    public string PlatformDisplayKind { get; set; } = NextAidPlatformDisplayKind.None;
    public string? PlatformName { get; set; }
    public string? PlatformHandle { get; set; }
    public bool HasUnverifiedPending { get; set; }
    public bool IsUnlimitedNeed { get; set; }
    public string? MonsterName { get; set; }
    public decimal? MonsterMinimumMonthlyPayment { get; set; }
    public decimal? MonsterAmountNeeded { get; set; }
    public decimal? MonsterAmountRemaining { get; set; }
}

public static class NextAidPlatformDisplayKind
{
    public const string None = "none";
    public const string Preferred = "preferred";
    public const string Common = "common";
    public const string MiddlemanNeeded = "intermediaryNeeded";
    public const string Unavailable = "unavailable";
}

public class CrewMemberPlatforms
{
    public int UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public bool IsIntermediary { get; set; }
    public IReadOnlyList<int> PlatformIds { get; set; } = Array.Empty<int>();
    public IReadOnlyList<PlatformAccountDto> PlatformAccounts { get; set; } = Array.Empty<PlatformAccountDto>();
    public int? PreferredPlatformId { get; set; }
    public string? PreferredPlatformName { get; set; }
    public string? PreferredPlatformHandle { get; set; }
}
