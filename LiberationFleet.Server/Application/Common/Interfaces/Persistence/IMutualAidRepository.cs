using LiberationFleet.Server.Domain.Entities;

namespace LiberationFleet.Server.Application.Common.Interfaces.Persistence;

public interface IMutualAidRepository
{
    Task<Crew?> GetCrewAsync(int crewId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CrewMembership>> GetSeasonParticipantsAsync(int crewId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CrewMembership>> GetSeasonReadyMembersAsync(int crewId, CancellationToken cancellationToken = default);
    /// <summary>Active members flagged to join when the season starts (tracked).</summary>
    Task<IReadOnlyList<CrewMembership>> GetAutoJoinSeasonMembersAsync(int crewId, CancellationToken cancellationToken = default);
    /// <summary>Cheap ready-count for season status polls (no User/platform graph).</summary>
    Task<int> CountSeasonReadyMembersAsync(int crewId, CancellationToken cancellationToken = default);
    /// <summary>Count of in-season members with NeedsSurvivalAid (no payment-platform graph).</summary>
    Task<int> CountSeasonParticipantsNeedingSurvivalAidAsync(int crewId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CrewMembership>> GetActiveMembersWithUsersAsync(int crewId, CancellationToken cancellationToken = default);
    /// <summary>Single membership + user for priority scoring (avoids loading the full crew graph).</summary>
    Task<CrewMembership?> GetMembershipWithUserAsync(int userId, int crewId, CancellationToken cancellationToken = default);
    /// <summary>In-season (or ready) memberships without User/platform graph — for capacity math.</summary>
    Task<IReadOnlyList<CrewMembership>> GetSeasonContributionMembersAsync(int crewId, CancellationToken cancellationToken = default);
    Task<SeasonCycle?> GetSeasonCycleAsync(int crewId, int userId, DateTime seasonStartDate, CancellationToken cancellationToken = default);
    /// <summary>
    /// Primary cycle only (no emergency request / split-offer binding), ordered by reception position.
    /// </summary>
    Task<SeasonCycle?> GetPrimarySeasonCycleAsync(int crewId, int userId, DateTime seasonStartDate, CancellationToken cancellationToken = default);
    Task<SeasonCycle?> GetSeasonCycleByIdAsync(int cycleId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SeasonCycle>> GetSeasonCyclesAsync(int crewId, DateTime seasonStartDate, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DateTime>> GetSeasonStartDatesOnOrAfterAsync(int crewId, DateTime onOrAfter, CancellationToken cancellationToken = default);
    Task AddSeasonCycleAsync(SeasonCycle cycle, CancellationToken cancellationToken = default);
    /// <summary>
    /// Removes season cycles, monthly survival thresholds, and crew emergency requests/splits
    /// for a full dev season reset. Clears <c>Gift.SeasonCycleId</c> FKs first.
    /// </summary>
    Task ClearSeasonDataAsync(int crewId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<MonthlySurvivalThreshold>> GetUnsatisfiedThresholdsAsync(int crewId, CancellationToken cancellationToken = default);
    Task<MonthlySurvivalThreshold?> GetThresholdByIdAsync(int thresholdId, CancellationToken cancellationToken = default);
    Task AddThresholdAsync(MonthlySurvivalThreshold threshold, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<MonthlySurvivalThreshold>> GetThresholdsForMonthAsync(
        int crewId,
        int year,
        int month,
        CancellationToken cancellationToken = default);
    /// <summary>All survival threshold rows for one crewmate (any month), ordered by reception position.</summary>
    Task<IReadOnlyList<MonthlySurvivalThreshold>> GetThresholdsForUserAsync(
        int crewId,
        int userId,
        CancellationToken cancellationToken = default);
    void RemoveThreshold(MonthlySurvivalThreshold threshold);
    void RemoveSeasonCycle(SeasonCycle cycle);
    Task<bool> HasGiftsForSeasonCycleAsync(int seasonCycleId, CancellationToken cancellationToken = default);
    Task<bool> HasGiftsForThresholdAsync(int thresholdId, CancellationToken cancellationToken = default);
    Task<bool> HasThresholdForMonthAsync(int crewId, int userId, int year, int month, CancellationToken cancellationToken = default);
    Task<IReadOnlyDictionary<(int Year, int Month), decimal>> GetFinancialContributionsByMonthAsync(
        int userId,
        int crewId,
        DateTime rangeStartUtc,
        DateTime rangeEndExclusiveUtc,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyDictionary<(int Year, int Month), decimal>> GetContributionsByMonthAsync(
        int userId,
        int crewId,
        DateTime rangeStartUtc,
        DateTime rangeEndExclusiveUtc,
        bool includeLibraryOfThings,
        DateTime? createdBeforeUtc = null,
        CancellationToken cancellationToken = default);
    /// <summary>
    /// One query for all givers in a crew over a date range (avoids N+1 on capacity / membership checks).
    /// </summary>
    Task<IReadOnlyDictionary<int, IReadOnlyDictionary<(int Year, int Month), decimal>>> GetContributionsByMonthForCrewAsync(
        int crewId,
        DateTime rangeStartUtc,
        DateTime rangeEndExclusiveUtc,
        bool includeLibraryOfThings,
        DateTime? createdBeforeUtc = null,
        CancellationToken cancellationToken = default);
    Task<decimal> GetLifetimeContributionsAsync(int userId, int crewId, DateTime? before = null, CancellationToken cancellationToken = default);
    /// <summary>Lifetime totals for many users in one pass (overrides + gift sums).</summary>
    Task<IReadOnlyDictionary<int, decimal>> GetLifetimeContributionsForUsersAsync(
        int crewId,
        IReadOnlyCollection<int> userIds,
        DateTime? before = null,
        CancellationToken cancellationToken = default);
    Task<decimal> GetCrewLifetimeContributionsAsync(int crewId, DateTime? before = null, CancellationToken cancellationToken = default);
    /// <summary>
    /// Lifetime verified gift totals for a crew, split into Giving Season (non-LoT), LoT, and cross-crew giving by home members.
    /// </summary>
    Task<(decimal GivingSeasonContributions, decimal LibraryOfThingsContributions, decimal CrossCrewGiving)> GetCrewIdCardContributionStatsAsync(
        int crewId,
        CancellationToken cancellationToken = default);
    /// <summary>Sum of EmergencyLevel for active (non-banned) members of a crew, including placeholders.</summary>
    Task<(int MemberCount, int EmergencyLevelSum)> GetCrewEmergencyAggregateAsync(
        int crewId,
        CancellationToken cancellationToken = default);
    /// <summary>Fleet-wide aggregates across all crews in the fleet (plus no-crew members for emergency/count).</summary>
    Task<(int MemberCount, int EmergencyLevelSum, decimal GivingSeasonContributions, decimal LibraryOfThingsContributions)> GetFleetIdCardStatsAsync(
        int fleetId,
        CancellationToken cancellationToken = default);
    Task<bool> HasContributedSinceAsync(int userId, int crewId, DateTime since, DateTime? until = null, CancellationToken cancellationToken = default);
    Task<DateTime?> GetPreviousSeasonStartDateAsync(int crewId, DateTime currentSeasonStart, CancellationToken cancellationToken = default);
    Task<int> GetNextThresholdOrderPositionAsync(int crewId, CancellationToken cancellationToken = default);
    Task<(int Year, int Month)?> GetLatestThresholdMonthAsync(int crewId, CancellationToken cancellationToken = default);
    /// <summary>
    /// Atomically marks the crew's survival-threshold refresh month. Returns true only for the
    /// caller that wins the race — used so the monthly celebration fires at most once.
    /// </summary>
    Task<bool> TryClaimSurvivalThresholdRefreshMonthAsync(
        int crewId,
        int year,
        int month,
        CancellationToken cancellationToken = default);
    Task MergePlaceholderIdentityDataAsync(
        int crewId,
        int placeholderUserId,
        int claimantUserId,
        CancellationToken cancellationToken = default);
}
