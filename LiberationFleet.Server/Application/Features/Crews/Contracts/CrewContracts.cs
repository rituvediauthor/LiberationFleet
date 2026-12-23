namespace LiberationFleet.Server.Application.Features.Crews.Contracts;

public class CrewDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int MaxSize { get; set; }
    public int MemberCount { get; set; }
    public string Privacy { get; set; } = string.Empty;
    public string Scope { get; set; } = string.Empty;
    public string? CountryCode { get; set; }
    public List<string> AllowedZipCodes { get; set; } = [];
    public string JoinCode { get; set; } = string.Empty;
    public bool AllowSurvivalThresholds { get; set; } = true;
    /// <summary>Percent of monthly giving capacity dedicated to survival thresholds (1–100).</summary>
    public int SurvivalThresholdContributionPercent { get; set; } = 50;
    /// <summary>Season participants currently needing survival aid (for threshold amount preview).</summary>
    public int SurvivalThresholdRecipientCount { get; set; }
    public bool RequireApprovalForEdits { get; set; } = true;
    /// <summary>AutoApprove | AutoReject | ResolveOnFirstVote (UI: Resolve on next vote)</summary>
    public string DuoVoteTimeoutMode { get; set; } = "AutoReject";
    public bool AutoResolveOverTime { get; set; } = true;
    public int BaseAutoResolveHours { get; set; } = 24;
    public bool ChangeAutoResolveTimerOnFirstReject { get; set; } = true;
    public int AutoResolveHoursAfterFirstReject { get; set; } = 168;
    public decimal InNeedDefaultThreshold { get; set; } = 20m;
    public decimal FinancialMembershipContributionFloor { get; set; }
    public bool LibraryOfThingsEnabled { get; set; } = true;
    public string MemberCycleCapMode { get; set; } = "CapacityBased";
    public decimal MemberCycleCapFixedAmount { get; set; }
    public decimal MemberCycleCapMultiplier { get; set; } = 2m;
    public string NonMemberCycleCapMode { get; set; } = "CapacityBased";
    public decimal NonMemberCycleCapFixedAmount { get; set; }
    public decimal NonMemberCycleCapMultiplier { get; set; } = 0.5m;
    /// <summary>True when a mutual-aid season is active; cycle caps below are frozen for that season.</summary>
    public bool SeasonStarted { get; set; }
    /// <summary>Member cycle cap frozen at current season start (0 when no season).</summary>
    public decimal SeasonMemberCycleCap { get; set; }
    /// <summary>Non-member cycle cap frozen at current season start (0 when no season).</summary>
    public decimal SeasonNonMemberCycleCap { get; set; }
    public bool AllowCrewmateFileAttachments { get; set; }
    public int MinimumCrewmateTenureDaysForAttachments { get; set; }
    public decimal MinimumContributionForAttachments { get; set; }
    public int MinimumCrewmateTenureDaysForProposals { get; set; }
    public decimal MinimumContributionForProposals { get; set; }
    public bool AllowCrossCrewGiving { get; set; }
    public decimal MonthlyGivingCapacity { get; set; }
    public string? ImageResourceId { get; set; }
    public int? ImageSetByUserId { get; set; }
    public decimal LibraryPriorityAverage { get; set; }
    public int[] LibraryPriorityTierCounts { get; set; } = [0, 0, 0, 0, 0, 0];
    /// <summary>
    /// Home-crew members only, using the same LoT average as <see cref="LibraryPriorityTierCounts"/>.
    /// </summary>
    public int[] HomeCrewLibraryPriorityTierCounts { get; set; } = [0, 0, 0, 0, 0, 0];
    /// <summary>Lifetime verified Giving Season (non-LoT) contributions recorded on this crew.</summary>
    public decimal GivingSeasonContributions { get; set; }
    /// <summary>Lifetime verified Library of Things contributions recorded on this crew.</summary>
    public decimal LibraryOfThingsContributions { get; set; }
    /// <summary>Giving Season + LoT contributions.</summary>
    public decimal TotalContributions { get; set; }
    /// <summary>Verified gifts given by this crew's members to other crews.</summary>
    public decimal CrossCrewGiving { get; set; }
    /// <summary>Active crewmate count used for emergency-tier math (includes placeholders).</summary>
    public int EmergencyMemberCount { get; set; }
    /// <summary>Sum of active crewmates' EmergencyLevel values.</summary>
    public int EmergencyLevelSum { get; set; }
    public int MonsterCount { get; set; }
    public decimal CaptiveWealth { get; set; }
    public int VanquishedMonsterCount { get; set; }
    public decimal LiberatedWealth { get; set; }
}

public class UpdateCrewRequest
{
    public string Name { get; set; } = string.Empty;
    public int MaxSize { get; set; }
    public string Privacy { get; set; } = "Public";
    public string Scope { get; set; } = "Online";
    public string? CountryCode { get; set; }
    public List<string> AllowedZipCodes { get; set; } = [];
    public bool AllowSurvivalThresholds { get; set; } = true;
    public int SurvivalThresholdContributionPercent { get; set; } = 50;
    public bool RequireApprovalForEdits { get; set; } = true;
    public string DuoVoteTimeoutMode { get; set; } = "AutoReject";
    public bool AutoResolveOverTime { get; set; } = true;
    public int BaseAutoResolveHours { get; set; } = 24;
    public bool ChangeAutoResolveTimerOnFirstReject { get; set; } = true;
    public int AutoResolveHoursAfterFirstReject { get; set; } = 168;
    public decimal InNeedDefaultThreshold { get; set; } = 20m;
    public decimal FinancialMembershipContributionFloor { get; set; }
    public bool LibraryOfThingsEnabled { get; set; } = true;
    public string MemberCycleCapMode { get; set; } = "CapacityBased";
    public decimal MemberCycleCapFixedAmount { get; set; }
    public decimal MemberCycleCapMultiplier { get; set; } = 2m;
    public string NonMemberCycleCapMode { get; set; } = "CapacityBased";
    public decimal NonMemberCycleCapFixedAmount { get; set; }
    public decimal NonMemberCycleCapMultiplier { get; set; } = 0.5m;
    public bool AllowCrewmateFileAttachments { get; set; }
    public int MinimumCrewmateTenureDaysForAttachments { get; set; }
    public decimal MinimumContributionForAttachments { get; set; }
    public int MinimumCrewmateTenureDaysForProposals { get; set; }
    public decimal MinimumContributionForProposals { get; set; }
    public bool AllowCrossCrewGiving { get; set; }
    public string? ImageResourceId { get; set; }
}

public class CrewMembershipStatusDto
{
    public bool HasCrew { get; set; }
    public int? CrewId { get; set; }
    public string? CrewName { get; set; }
    public string? JoinCode { get; set; }
    public bool LibraryOfThingsEnabled { get; set; } = true;
    public bool SeasonStarted { get; set; }
    public bool IsInSeason { get; set; }
    public bool IsOrganizer { get; set; }
    public string? ImageResourceId { get; set; }
    public bool CanAttachFilesToCrewContent { get; set; }
    public bool CanCreateProposals { get; set; }
    public bool CanCreateFleetProposals { get; set; }
    public bool CanAttachFilesToFleetContent { get; set; }
    public bool CanModerateChat { get; set; }
    public string? CrewAttachmentBlockReason { get; set; }
    public int CrewAttachmentMinTenureDays { get; set; }
    public decimal CrewAttachmentMinContribution { get; set; }
    public string? FleetAttachmentBlockReason { get; set; }
    public int FleetAttachmentMinTenureDays { get; set; }
    public decimal FleetAttachmentMinContribution { get; set; }
    public bool CanExportCrewData { get; set; }
    public bool CanManagePlaceholders { get; set; }
    public bool CanImpersonateGiftGiver { get; set; }
    public bool CanEditReceptionOrder { get; set; }
    public int CrewTenureDays { get; set; }
    public int FleetTenureDays { get; set; }
    public int CrewProposalDaysRemaining { get; set; }
    public decimal CrewProposalContributionShortfall { get; set; }
    public int FleetProposalDaysRemaining { get; set; }
    public decimal FleetProposalContributionShortfall { get; set; }
    /// <summary>Cycle-completed gift log entry awaiting an optional thank-you comment from this user.</summary>
    public int? PendingCycleThankYouGiftId { get; set; }
}

public class CrewOperationResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public CrewDto? Crew { get; set; }
    public bool ProposalsSubmitted { get; set; }
    public int ProposalsCreated { get; set; }
}

public class CrewSearchResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public IReadOnlyList<CrewDto> Items { get; set; } = Array.Empty<CrewDto>();
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }
    public int TotalPages { get; set; }
}
