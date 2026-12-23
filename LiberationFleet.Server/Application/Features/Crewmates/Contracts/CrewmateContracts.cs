using LiberationFleet.Server.Application.Features.Crews;
using LiberationFleet.Server.Application.Features.Profile.Contracts;
using LiberationFleet.Server.Domain.Enums;

namespace LiberationFleet.Server.Application.Features.Crewmates.Contracts;

public record BlockUserRequest(ContentReportReason? Reason, string? Note);

public class CrewmateGiftStatsDto
{
    public int SacrificeCountLastSeason { get; set; }
    public decimal AverageMonthlyContributions { get; set; }
    public decimal LifetimeContributions { get; set; }
    public decimal ReceptionThisYear { get; set; }
}

public class CrewmatePlatformDisplayDto
{
    public string PlatformName { get; set; } = string.Empty;
    public string Handle { get; set; } = string.Empty;
    public bool IsSharedWithViewer { get; set; }
}

public class CrewmatePaymentPlatformDto
{
    public int PlatformId { get; set; }
    public string PlatformName { get; set; } = string.Empty;
    public string Handle { get; set; } = string.Empty;
    public bool IsPreferred { get; set; }
}

public enum CrewmateFriendshipStateDto
{
    None = 0,
    RequestSent = 1,
    RequestReceived = 2,
    Friends = 3,
    Blocked = 4
}

public class CrewmateListItemDto
{
    public int UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string? AvatarResourceId { get; set; }
    public DateTime? LastLoginAt { get; set; }
    public bool IsSelf { get; set; }
    public bool IsPlaceholderMember { get; set; }
    public bool IsInSeason { get; set; }
    public CrewmatePlatformDisplayDto? PlatformDisplay { get; set; }
    public CrewmateFriendshipStateDto FriendshipState { get; set; }
}

public class CrewmateListResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public IReadOnlyList<CrewmateListItemDto> Items { get; set; } = Array.Empty<CrewmateListItemDto>();
}

public class CrewmateMentionCandidateDto
{
    public int UserId { get; set; }
    public string Username { get; set; } = string.Empty;
}

public class CrewmateMentionSearchResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public IReadOnlyList<CrewmateMentionCandidateDto> Items { get; set; } = Array.Empty<CrewmateMentionCandidateDto>();
}

public class CrewmateProfileDto
{
    public int UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string? AvatarResourceId { get; set; }
    public IReadOnlyList<string> Roles { get; set; } = Array.Empty<string>();
    public IReadOnlyList<CrewmateElectedRoleDto> ElectedRoles { get; set; } = Array.Empty<CrewmateElectedRoleDto>();
    public IReadOnlyList<CrewmatePaymentPlatformDto> PaymentPlatforms { get; set; } = Array.Empty<CrewmatePaymentPlatformDto>();
    public int SacrificeCountLastSeason { get; set; }
    public int SacrificeCountThisSeason { get; set; }
    public int PercentBoost { get; set; }
    public decimal AverageMonthlyContributions { get; set; }
    public bool MembershipStatus { get; set; }
    public decimal LifetimeContributions { get; set; }
    public decimal ReceptionThisYear { get; set; }
    public int PriorityScore { get; set; }
    public bool InNeedOfAid { get; set; }
    public bool NeedsSurvivalAid { get; set; }
    public bool VotesInCrewProposals { get; set; } = true;
    public int EmergencyLevel { get; set; }
    public int PeopleRepresentedCount { get; set; }
    public int DisabilityLevel { get; set; }
    public IReadOnlyList<string> IdentityGroups { get; set; } = Array.Empty<string>();
    public bool IsSurvivalThresholdRecipient { get; set; }
    public CrewmateFriendshipStateDto FriendshipState { get; set; }
    /// <summary>
    /// False when either party has blocked the other (hides friend-request actions without revealing reverse blocks).
    /// </summary>
    public bool CanSocialInteract { get; set; } = true;
    public bool IsSelf { get; set; }
    public bool CanAttachFiles { get; set; }
    public bool AttachmentsDenied { get; set; }
    public bool CanCreateProposals { get; set; }
    public bool CanAttachFilesToCrewContent { get; set; }
    public bool CanCreateCrewProposals { get; set; }
    public bool CanProposeAttachFilesGrant { get; set; }
    public bool CanProposeCreateProposalsGrant { get; set; }
    public int CrewmateTenureDays { get; set; }
    public bool CanToggleCanAttachFiles { get; set; }
    public bool CanModerateAttachments { get; set; }
    public bool CanExportCrewData { get; set; }
    public bool IsPlaceholderMember { get; set; }
    public bool IsInSeason { get; set; }
    public bool CanClaimIdentity { get; set; }
    public bool CanProposeAidStatEdits { get; set; }
    public bool CanManagePlaceholders { get; set; }
    public bool CanImpersonateGiftGiver { get; set; }
    public decimal? EstimatedMonthlyContribution { get; set; }
    public decimal? TotalReceptionAmount { get; set; }
    public decimal? SurvivalThresholdReceived { get; set; }
    public decimal? CycleReceived { get; set; }
    public bool? CycleCompleted { get; set; }
    public bool HasActiveSeasonCycle { get; set; }
    /// <summary>True when an accountant can edit season accounting (live or as a pre-season draft).</summary>
    public bool SeasonStarted { get; set; }
    public bool AutoJoinSeasonOnStart { get; set; }
    public bool HasActiveCycle { get; set; }
    /// <summary>1-based reception order for the primary cycle, when known.</summary>
    public int? ReceptionOrder { get; set; }
    public bool HasAidStatDraft { get; set; }
    public bool IsHonoraryMember { get; set; }
    /// <summary>Any pending crew-role-change proposal targeting this crewmate (blocks honorary promote/demote).</summary>
    public int? PendingRoleChangeProposalId { get; set; }
    public AidSeasonAccountingDto? SeasonAccounting { get; set; }
    public PriorityScoreBreakdownDto? GivingSeasonPriority { get; set; }
    public PriorityScoreBreakdownDto? LibraryOfThingsPriority { get; set; }
    public int LibraryPriorityTier { get; set; } = 1;
    public decimal LibraryPriorityAverage { get; set; }
    public int MonsterCount { get; set; }
    public int VanquishedMonsterCount { get; set; }
    public decimal CaptiveWealth { get; set; }
}

public class ProposeCrewmateAidStatChangeItemDto
{
    public string Field { get; set; } = string.Empty;
    public string NewValue { get; set; } = string.Empty;
}

public class ProposeCrewmateAidStatChangeRequest
{
    public List<ProposeCrewmateAidStatChangeItemDto> Changes { get; set; } = [];
}

public class MergePlaceholderIntoUserRequest
{
    public int TargetUserId { get; set; }
}

public class CrewmateElectedRoleDto
{
    public string Role { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
}

public class CrewRoleDefinitionDto
{
    public string Role { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool RequiresTermDates { get; set; }
}

public class CrewRoleDefinitionsResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public IReadOnlyList<CrewRoleDefinitionDto> Roles { get; set; } = Array.Empty<CrewRoleDefinitionDto>();
}

public class CrewRoleChangeRequest
{
    public List<string> Roles { get; set; } = [];
    public DateTime? RepresentativeTermStartUtc { get; set; }
    public DateTime? RepresentativeTermEndUtc { get; set; }
}

public class CrewRoleChangeResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public int ProposalId { get; set; }
}

public class ProposeCrewmatePermissionGrantRequest
{
    public string GrantType { get; set; } = string.Empty;
}

public class ToggleCanAttachFilesRequest
{
    public bool CanAttachFiles { get; set; }
}

public class CrewmateStateExportItemDto
{
    public int UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public decimal LifetimeContributions { get; set; }
    public decimal ReceptionThisYear { get; set; }
    public int PriorityScore { get; set; }
    public int EmergencyLevel { get; set; }
    public int PeopleRepresentedCount { get; set; }
    public int DisabilityLevel { get; set; }
    public IReadOnlyList<string> IdentityGroups { get; set; } = Array.Empty<string>();
    public int SacrificeCountLastSeason { get; set; }
    public int SacrificeCountThisSeason { get; set; }
    public bool IsSurvivalThresholdRecipient { get; set; }
    public decimal? EstimatedMonthlyContribution { get; set; }
    public IReadOnlyList<CrewmatePaymentPlatformDto> PaymentPlatforms { get; set; } = Array.Empty<CrewmatePaymentPlatformDto>();
    public IReadOnlyList<string> Roles { get; set; } = Array.Empty<string>();
}

public class CrewmateStatesExportResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public DateTime ExportedAt { get; set; }
    public IReadOnlyList<CrewmateStateExportItemDto> Items { get; set; } = Array.Empty<CrewmateStateExportItemDto>();
}

public class CrewmateProfileResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public CrewmateProfileDto? Profile { get; set; }
}

public class KickedCrewmateListItemDto
{
    public int UserId { get; set; }
    public string Username { get; set; } = string.Empty;
}

public class KickedCrewmateListResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public IReadOnlyList<KickedCrewmateListItemDto> Items { get; set; } = Array.Empty<KickedCrewmateListItemDto>();
}

public class CrewmateOperationResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public CrewmateFriendshipStateDto FriendshipState { get; set; }
}

public class CrewmateKickResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public int ProposalId { get; set; }
}

public class KickCrewmateRequest
{
    public string Reason { get; set; } = string.Empty;
}

public class AddPlaceholderCrewmateRequest
{
    public string Name { get; set; } = string.Empty;
    public int EmergencyLevel { get; set; }
    public int PeopleRepresentedCount { get; set; } = 1;
    public int DisabilityLevel { get; set; }
    public List<string> IdentityGroups { get; set; } = [];
    public List<PaymentPlatformAccountDto> PaymentPlatforms { get; set; } = [];
    public bool? InNeedOfAid { get; set; }
    public bool? NeedsSurvivalAid { get; set; }
    /// <summary>When true, placeholder is treated as a financial member (honorary).</summary>
    public bool? IsFinancialMember { get; set; }
    public decimal? EstimatedMonthlyContribution { get; set; }
    public int? PercentBoost { get; set; }
    public decimal? LifetimeContributionOverride { get; set; }
    public decimal? ReceptionThisYearOverride { get; set; }
    public AidSeasonAccountingDto? SeasonAccounting { get; set; }
}

public class AddPlaceholderCrewmateResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public int UserId { get; set; }
}
