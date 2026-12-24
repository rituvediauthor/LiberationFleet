using LiberationFleet.Server.Application.Features.Crewmates.Contracts;

namespace LiberationFleet.Server.Application.Features.Fleets.Contracts;

public class FleetDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int CrewCount { get; set; }
    public string Privacy { get; set; } = string.Empty;
    public string Scope { get; set; } = string.Empty;
    public string? CountryCode { get; set; }
    public List<string> AllowedZipCodes { get; set; } = [];
    public string JoinCode { get; set; } = string.Empty;
    public bool RequireApprovalForEdits { get; set; } = true;
    public string DuoVoteTimeoutMode { get; set; } = "AutoReject";
    public bool AutoResolveOverTime { get; set; } = true;
    public int BaseAutoResolveHours { get; set; } = 24;
    public bool ChangeAutoResolveTimerOnFirstReject { get; set; } = true;
    public int AutoResolveHoursAfterFirstReject { get; set; } = 168;
    public bool LibraryOfThingsEnabled { get; set; } = true;
    public bool AllowCrewmateFileAttachments { get; set; }
    public int MinimumCrewmateTenureDaysForAttachments { get; set; }
    public decimal MinimumContributionForAttachments { get; set; }
    public int MinimumCrewmateTenureDaysForProposals { get; set; }
    public decimal MinimumContributionForProposals { get; set; }
    public string? ImageResourceId { get; set; }
    public int? ImageSetByUserId { get; set; }
    public decimal LibraryPriorityAverage { get; set; }
    public int[] LibraryPriorityTierCounts { get; set; } = [0, 0, 0, 0, 0, 0];
    /// <summary>Active crewmate count across the fleet (crew members + no-crew), including placeholders.</summary>
    public int MemberCount { get; set; }
    public decimal GivingSeasonContributions { get; set; }
    public decimal LibraryOfThingsContributions { get; set; }
    public decimal TotalContributions { get; set; }
    public int EmergencyMemberCount { get; set; }
    public int EmergencyLevelSum { get; set; }
}

public class UpdateFleetRequest
{
    public string Name { get; set; } = string.Empty;
    public string Privacy { get; set; } = "Public";
    public string Scope { get; set; } = "Online";
    public string? CountryCode { get; set; }
    public List<string> AllowedZipCodes { get; set; } = [];
    public bool RequireApprovalForEdits { get; set; } = true;
    public string DuoVoteTimeoutMode { get; set; } = "AutoReject";
    public bool AutoResolveOverTime { get; set; } = true;
    public int BaseAutoResolveHours { get; set; } = 24;
    public bool ChangeAutoResolveTimerOnFirstReject { get; set; } = true;
    public int AutoResolveHoursAfterFirstReject { get; set; } = 168;
    public bool LibraryOfThingsEnabled { get; set; } = true;
    public bool AllowCrewmateFileAttachments { get; set; }
    public int MinimumCrewmateTenureDaysForAttachments { get; set; }
    public decimal MinimumContributionForAttachments { get; set; }
    public int MinimumCrewmateTenureDaysForProposals { get; set; }
    public decimal MinimumContributionForProposals { get; set; }
    public string? ImageResourceId { get; set; }
}

public class CreateFleetRequest
{
    public string Name { get; set; } = string.Empty;
    public string Privacy { get; set; } = "Public";
    public string Scope { get; set; } = "Online";
    public string? CountryCode { get; set; }
    public List<string> AllowedZipCodes { get; set; } = [];
}

public class FleetMembershipStatusDto
{
    public bool HasFleet { get; set; }
    public int? FleetId { get; set; }
    public string? FleetName { get; set; }
    public bool AllowCrossCrewGiving { get; set; }
    public string? JoinCode { get; set; }
    public bool LibraryOfThingsEnabled { get; set; } = true;
    public bool NeedsRuleAcceptance { get; set; }
    public string? ImageResourceId { get; set; }
    /// <summary>True when the viewer is in the fleet without a crew (No-Crew).</summary>
    public bool IsNoCrewMember { get; set; }
}

public class InviteCrewToFleetRequest
{
    public string JoinCode { get; set; } = string.Empty;
}

public class InviteCrewToFleetResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public int ProposalId { get; set; }
    public int CrewId { get; set; }
    public string CrewName { get; set; } = string.Empty;
}

public class CrewLookupDto
{
    public int CrewId { get; set; }
    public string CrewName { get; set; } = string.Empty;
    public int MemberCount { get; set; }
    public bool AlreadyInFleet { get; set; }
    public bool IsOwnCrew { get; set; }
}

public class CrewLookupResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public CrewLookupDto? Crew { get; set; }
}

public class AcceptFleetRulesBody
{
    public IReadOnlyList<int> AcceptedRuleIds { get; set; } = Array.Empty<int>();
}

public class FleetOperationResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public FleetDto? Fleet { get; set; }
    public bool ProposalsSubmitted { get; set; }
    public int ProposalsCreated { get; set; }
}

public class FleetSearchResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public IReadOnlyList<FleetDto> Items { get; set; } = Array.Empty<FleetDto>();
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }
    public int TotalPages { get; set; }
}

public class PublicFleetRuleDto
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
}

public class PublicFleetRulesResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public int FleetId { get; set; }
    public string FleetName { get; set; } = string.Empty;
    public IReadOnlyList<PublicFleetRuleDto> Items { get; set; } = Array.Empty<PublicFleetRuleDto>();
}

public class SubmitFleetJoinRequestBody
{
    public int? FleetId { get; set; }
    public string? JoinCode { get; set; }
    public IReadOnlyList<int> AcceptedRuleIds { get; set; } = Array.Empty<int>();
}

public class FleetJoinRequestListItemDto
{
    public int ProposalId { get; set; }
    public int FleetId { get; set; }
    public string FleetName { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int ApproveCount { get; set; }
    public int DisapproveCount { get; set; }
    public DateTime? ApprovalTimerEndsAt { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class FleetJoinRequestListResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public IReadOnlyList<FleetJoinRequestListItemDto> Items { get; set; } = Array.Empty<FleetJoinRequestListItemDto>();
}

public class FleetJoinRequestOperationResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public int ProposalId { get; set; }
}

public class FleetCrewListItemDto
{
    public int CrewId { get; set; }
    public string CrewName { get; set; } = string.Empty;
    public int MemberCount { get; set; }
    public DateTime JoinedAt { get; set; }
    public bool IsOwnCrew { get; set; }
    public bool IsNoCrew { get; set; }
}

public class FleetCrewListResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public IReadOnlyList<FleetCrewListItemDto> Items { get; set; } = Array.Empty<FleetCrewListItemDto>();
}

public class FleetCrewmateDto
{
    public int UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string? AvatarResourceId { get; set; }
}

public class FleetCrewmateProfileDto
{
    public int UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string? AvatarResourceId { get; set; }
    public IReadOnlyList<CrewmatePaymentPlatformDto> PaymentPlatforms { get; set; } = Array.Empty<CrewmatePaymentPlatformDto>();
    public int PriorityScore { get; set; }
    public int LibraryPriorityTier { get; set; } = 1;
    public decimal LibraryPriorityAverage { get; set; }
    public CrewmateFriendshipStateDto FriendshipState { get; set; }
    public bool CanSocialInteract { get; set; } = true;
    public bool IsSelf { get; set; }
    public int? HomeCrewId { get; set; }
    public string? HomeCrewName { get; set; }
    public int MonsterCount { get; set; }
    public int VanquishedMonsterCount { get; set; }
    public decimal CaptiveWealth { get; set; }
    /// <summary>True when the member is in the fleet without a crew (No-Crew).</summary>
    public bool IsNoCrewMember { get; set; }
    /// <summary>True when the viewer may propose removing this No-Crew member from the fleet.</summary>
    public bool CanProposeFleetKick { get; set; }
    public int? PendingFleetKickProposalId { get; set; }
}

public class FleetCrewmateProfileResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public FleetCrewmateProfileDto? Profile { get; set; }
}

public class FleetCrewDetailResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public FleetCrewDetailDto? Crew { get; set; }
}

public class FleetCrewDetailDto
{
    public int CrewId { get; set; }
    public string CrewName { get; set; } = string.Empty;
    public int MemberCount { get; set; }
    public int? MaxSize { get; set; }
    public bool IsOwnCrew { get; set; }
    public bool IsNoCrew { get; set; }
    public bool CanKick { get; set; }
    public bool CanJoin { get; set; }
    public IReadOnlyList<FleetCrewmateDto> Crewmates { get; set; } = Array.Empty<FleetCrewmateDto>();
}

public class ProposeFleetKickCrewBody
{
    public string? Reason { get; set; }
}

public class FleetLibraryStatusDto
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public bool LibraryOfThingsEnabled { get; set; }
    public int? FleetId { get; set; }
}
