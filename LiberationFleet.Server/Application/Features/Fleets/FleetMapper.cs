using LiberationFleet.Server.Application.Common;
using LiberationFleet.Server.Application.Features.Fleets.Contracts;
using LiberationFleet.Server.Domain.Entities;

namespace LiberationFleet.Server.Application.Features.Fleets;

public static class FleetMapper
{
    public static FleetDto MapFleet(
        Fleet fleet,
        int crewCount,
        decimal libraryPriorityAverage = 0m,
        int[]? libraryPriorityTierCounts = null,
        int memberCount = 0,
        decimal givingSeasonContributions = 0m,
        decimal libraryOfThingsContributions = 0m,
        int emergencyMemberCount = 0,
        int emergencyLevelSum = 0) => new()
    {
        Id = fleet.Id,
        Name = fleet.Name,
        CrewCount = crewCount,
        Privacy = fleet.Privacy.ToString(),
        Scope = fleet.Scope.ToString(),
        CountryCode = fleet.CountryCode,
        AllowedZipCodes = AllowedZipCodeSync.GetFleetZips(fleet).ToList(),
        JoinCode = fleet.JoinCode,
        RequireApprovalForEdits = fleet.RequireApprovalForEdits,
        DuoVoteTimeoutMode = fleet.DuoVoteTimeoutMode.ToString(),
        AutoResolveOverTime = fleet.AutoResolveOverTime,
        BaseAutoResolveHours = fleet.BaseAutoResolveHours,
        ChangeAutoResolveTimerOnFirstReject = fleet.ChangeAutoResolveTimerOnFirstReject,
        AutoResolveHoursAfterFirstReject = fleet.AutoResolveHoursAfterFirstReject,
        LibraryOfThingsEnabled = fleet.LibraryOfThingsEnabled,
        AllowCrewmateFileAttachments = fleet.AllowCrewmateFileAttachments,
        MinimumCrewmateTenureDaysForAttachments = fleet.MinimumCrewmateTenureDaysForAttachments,
        MinimumContributionForAttachments = fleet.MinimumContributionForAttachments,
        MinimumCrewmateTenureDaysForProposals = fleet.MinimumCrewmateTenureDaysForProposals,
        MinimumContributionForProposals = fleet.MinimumContributionForProposals,
        ImageResourceId = fleet.ImageResourceId,
        ImageSetByUserId = fleet.ImageSetByUserId,
        LibraryPriorityAverage = libraryPriorityAverage,
        LibraryPriorityTierCounts = libraryPriorityTierCounts ?? [0, 0, 0, 0, 0, 0],
        MemberCount = memberCount,
        GivingSeasonContributions = givingSeasonContributions,
        LibraryOfThingsContributions = libraryOfThingsContributions,
        TotalContributions = givingSeasonContributions + libraryOfThingsContributions,
        EmergencyMemberCount = emergencyMemberCount,
        EmergencyLevelSum = emergencyLevelSum
    };

    public static FleetRuleDto MapRule(FleetRule rule) => new()
    {
        Id = rule.Id,
        CreatedByUserId = rule.CreatedByUserId,
        CreatedByUsername = UserDisplay.Name(rule.CreatedByUser),
        CreatedAt = rule.CreatedAt,
        UpdatedAt = rule.UpdatedAt,
        IsPublic = rule.IsPublic,
        Title = rule.Title ?? string.Empty,
        Description = rule.Description ?? string.Empty
    };
}
