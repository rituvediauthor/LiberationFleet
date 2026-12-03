namespace LiberationFleet.Server.Domain;

/// <summary>
/// Crew-proposal voters must opt in and have been active within the inactivity window.
/// The stored preference is never cleared for time away.
/// </summary>
public static class CrewProposalVotingEligibility
{
    public static readonly TimeSpan ActiveWindow = TimeSpan.FromDays(30);

    public static DateTime ActiveSinceUtc(DateTime? utcNow = null) =>
        (utcNow ?? DateTime.UtcNow) - ActiveWindow;

    public static bool IsRecentlyActive(DateTime? lastLoginAt, DateTime? utcNow = null) =>
        lastLoginAt.HasValue && lastLoginAt.Value >= ActiveSinceUtc(utcNow);

    public static bool IsEligible(bool votesInCrewProposals, DateTime? lastLoginAt, DateTime? utcNow = null) =>
        votesInCrewProposals && IsRecentlyActive(lastLoginAt, utcNow);
}
