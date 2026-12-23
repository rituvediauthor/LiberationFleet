using LiberationFleet.Server.Domain;
using LiberationFleet.Server.Domain.Enums;

namespace LiberationFleet.Server.Domain.Entities;

public class Fleet
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public CrewPrivacy Privacy { get; set; }
    public CrewScope Scope { get; set; }
    /// <summary>ISO 3166-1 alpha-2 country for Local postal-code matching.</summary>
    public string? CountryCode { get; set; }
    public string JoinCode { get; set; } = string.Empty;
    public int CreatedByUserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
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
    public bool LibraryOfThingsEnabled { get; set; } = true;
    public bool AllowCrewmateFileAttachments { get; set; } = ContentPermissionDefaults.AllowCrewmateFileAttachments;
    public int MinimumCrewmateTenureDaysForAttachments { get; set; } = ContentPermissionDefaults.MinimumCrewmateTenureDaysForAttachments;
    public decimal MinimumContributionForAttachments { get; set; } = ContentPermissionDefaults.MinimumContributionForAttachments;
    public int MinimumCrewmateTenureDaysForProposals { get; set; }
    public decimal MinimumContributionForProposals { get; set; }
    public string? ImageResourceId { get; set; }

    /// <summary>Who proposed (or directly set) the current image, so members can report/block them.</summary>
    public int? ImageSetByUserId { get; set; }

    public User CreatedByUser { get; set; } = null!;
    public ICollection<FleetCrew> Crews { get; set; } = new List<FleetCrew>();
    public ICollection<FleetAllowedZipCode> AllowedZipCodes { get; set; } = new List<FleetAllowedZipCode>();
}
