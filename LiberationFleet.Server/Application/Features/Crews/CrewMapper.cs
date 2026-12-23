using LiberationFleet.Server.Application.Common;
using LiberationFleet.Server.Application.Features.Crews.Contracts;
using LiberationFleet.Server.Domain.Entities;

namespace LiberationFleet.Server.Application.Features.Crews;

public static class CrewMapper
{
    public static CrewDto MapCrew(
        Crew crew,
        int memberCount,
        decimal monthlyGivingCapacity = 0m,
        decimal libraryPriorityAverage = 0m,
        int[]? libraryPriorityTierCounts = null,
        int[]? homeCrewLibraryPriorityTierCounts = null,
        decimal givingSeasonContributions = 0m,
        decimal libraryOfThingsContributions = 0m,
        decimal crossCrewGiving = 0m,
        int emergencyMemberCount = 0,
        int emergencyLevelSum = 0,
        int survivalThresholdRecipientCount = 0) => new()
    {
        Id = crew.Id,
        Name = crew.Name,
        MaxSize = crew.MaxSize,
        MemberCount = memberCount,
        Privacy = crew.Privacy.ToString(),
        Scope = crew.Scope.ToString(),
        CountryCode = crew.CountryCode,
        AllowedZipCodes = AllowedZipCodeSync.GetCrewZips(crew).ToList(),
        JoinCode = crew.JoinCode,
        AllowSurvivalThresholds = crew.AllowSurvivalThresholds,
        SurvivalThresholdContributionPercent = crew.SurvivalThresholdContributionPercent,
        SurvivalThresholdRecipientCount = survivalThresholdRecipientCount,
        RequireApprovalForEdits = crew.RequireApprovalForEdits,
        DuoVoteTimeoutMode = crew.DuoVoteTimeoutMode.ToString(),
        AutoResolveOverTime = crew.AutoResolveOverTime,
        BaseAutoResolveHours = crew.BaseAutoResolveHours,
        ChangeAutoResolveTimerOnFirstReject = crew.ChangeAutoResolveTimerOnFirstReject,
        AutoResolveHoursAfterFirstReject = crew.AutoResolveHoursAfterFirstReject,
        InNeedDefaultThreshold = crew.InNeedDefaultThreshold,
        FinancialMembershipContributionFloor = crew.FinancialMembershipContributionFloor,
        LibraryOfThingsEnabled = crew.LibraryOfThingsEnabled,
        MemberCycleCapMode = crew.MemberCycleCapMode.ToString(),
        MemberCycleCapFixedAmount = crew.MemberCycleCapFixedAmount,
        MemberCycleCapMultiplier = crew.MemberCycleCapMultiplier,
        NonMemberCycleCapMode = crew.NonMemberCycleCapMode.ToString(),
        NonMemberCycleCapFixedAmount = crew.NonMemberCycleCapFixedAmount,
        NonMemberCycleCapMultiplier = crew.NonMemberCycleCapMultiplier,
        SeasonStarted = crew.SeasonStarted,
        SeasonMemberCycleCap = crew.SeasonMemberCycleCap,
        SeasonNonMemberCycleCap = crew.SeasonNonMemberCycleCap,
        AllowCrewmateFileAttachments = crew.AllowCrewmateFileAttachments,
        MinimumCrewmateTenureDaysForAttachments = crew.MinimumCrewmateTenureDaysForAttachments,
        MinimumContributionForAttachments = crew.MinimumContributionForAttachments,
        MinimumCrewmateTenureDaysForProposals = crew.MinimumCrewmateTenureDaysForProposals,
        MinimumContributionForProposals = crew.MinimumContributionForProposals,
        AllowCrossCrewGiving = crew.AllowCrossCrewGiving,
        MonthlyGivingCapacity = monthlyGivingCapacity,
        ImageResourceId = crew.ImageResourceId,
        ImageSetByUserId = crew.ImageSetByUserId,
        LibraryPriorityAverage = libraryPriorityAverage,
        LibraryPriorityTierCounts = libraryPriorityTierCounts ?? [0, 0, 0, 0, 0, 0],
        HomeCrewLibraryPriorityTierCounts = homeCrewLibraryPriorityTierCounts
            ?? libraryPriorityTierCounts
            ?? [0, 0, 0, 0, 0, 0],
        GivingSeasonContributions = givingSeasonContributions,
        LibraryOfThingsContributions = libraryOfThingsContributions,
        TotalContributions = givingSeasonContributions + libraryOfThingsContributions,
        CrossCrewGiving = crossCrewGiving,
        EmergencyMemberCount = emergencyMemberCount,
        EmergencyLevelSum = emergencyLevelSum
    };
}
