using LiberationFleet.Server.Domain.Enums;

namespace LiberationFleet.Server.Domain.Entities;

public class User
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
    /// <summary>
    /// Human-facing label shown in UI via <c>UserDisplay.Name</c>.
    /// For real accounts this matches <see cref="Username"/>; for unclaimed placeholders it is
    /// the organizer-chosen name while <see cref="Username"/> stays a synthetic unique id.
    /// </summary>
    public string? DisplayName { get; set; }
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    /// <summary>
    /// Last sign-in or authenticated product activity (presence). Used by crewmate/friend
    /// "Active now" / last-active displays.
    /// </summary>
    public DateTime? LastLoginAt { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsUnclaimedPlaceholder { get; set; }
    public bool IsCrewGiftRecipient { get; set; }
    public bool InNeedOfAid { get; set; } = true;
    public int EmergencyLevel { get; set; }
    public int PeopleRepresentedCount { get; set; } = 1;
    public int DisabilityLevel { get; set; }
    /// <summary>
    /// Comma-separated <see cref="IdentityGroupKeys"/> values (e.g. Bipoc,Woman).
    /// </summary>
    public string? IdentityGroups { get; set; }
    public bool NeedsSurvivalAid { get; set; }
    /// <summary>
    /// When false, this user is omitted from eligible-voter counts for crew proposals
    /// and cannot cast crew-proposal votes. Defaults to true. Users offline 30+ days
    /// are also excluded from voting eligibility without changing this preference.
    /// </summary>
    public bool VotesInCrewProposals { get; set; } = true;
    /// <summary>
    /// Legacy user-level boost. Mutual-aid priority now uses
    /// <see cref="CrewMembership.PercentBonus"/> so boosts stay crew-specific.
    /// Kept for migration compatibility; no longer written by season rollover.
    /// </summary>
    public int PercentBonus { get; set; }
    public AdultContentPreference AdultContentPreference { get; set; } = AdultContentPreference.Block;
    public bool TwoFactorEnabled { get; set; }
    /// <summary>Changed on password reset/change to invalidate existing JWTs.</summary>
    public string SecurityStamp { get; set; } = string.Empty;
    public bool LockSettingsWithPassword { get; set; }
    public string? SettingsLockPasswordHash { get; set; }
    public int FailedLoginAttempts { get; set; }
    public DateTime? LastFailedLoginAt { get; set; }
    public DateTime? LastDonationCampaignPromptAt { get; set; }
    public int DonationCampaignUrgencyPhase { get; set; }
    public int DonationCampaignPhaseTarget { get; set; }
    public int DonationCampaignPhaseShownCount { get; set; }
    public string? AvatarResourceId { get; set; }
    /// <summary>
    /// Client-encrypted personal location ({ countryCode, zipCode }) under the user content key.
    /// Server never stores plaintext location; Local matching uses ephemeral request values.
    /// </summary>
    public string? LocationNonce { get; set; }
    public string? LocationCiphertext { get; set; }
    public int? LocationKeyVersion { get; set; }

    public ICollection<PasswordResetToken> PasswordResetTokens { get; set; } = new List<PasswordResetToken>();
    public ICollection<EmailMfaChallenge> EmailMfaChallenges { get; set; } = new List<EmailMfaChallenge>();
    public ICollection<CrewMembership> CrewMemberships { get; set; } = new List<CrewMembership>();
    public ICollection<UserPaymentPlatform> PaymentPlatforms { get; set; } = new List<UserPaymentPlatform>();
    public ICollection<UserRegisteredDevice> RegisteredDevices { get; set; } = new List<UserRegisteredDevice>();
    public ICollection<SecurityAlert> SecurityAlerts { get; set; } = new List<SecurityAlert>();
    public ICollection<AppDonation> AppDonations { get; set; } = new List<AppDonation>();
}
