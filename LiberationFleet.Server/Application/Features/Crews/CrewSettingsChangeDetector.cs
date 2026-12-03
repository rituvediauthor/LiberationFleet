using LiberationFleet.Server.Application.Common;
using LiberationFleet.Server.Application.Features.Crews.Commands.UpdateCrew;
using LiberationFleet.Server.Domain.Entities;
using LiberationFleet.Server.Domain.Enums;

namespace LiberationFleet.Server.Application.Features.Crews;

public sealed record CrewSettingChangeItem(
    CrewSettingField Field,
    string? OldValue,
    string NewValue);

public static class CrewSettingsChangeDetector
{
    public static IReadOnlyList<CrewSettingChangeItem> DetectChanges(
        Crew crew,
        UpdateCrewCommand request,
        CrewPrivacy privacy,
        CrewScope scope)
    {
        var changes = new List<CrewSettingChangeItem>();
        var trimmedName = request.Name.Trim();

        if (!string.Equals(crew.Name, trimmedName, StringComparison.Ordinal))
        {
            changes.Add(new CrewSettingChangeItem(CrewSettingField.Name, crew.Name, trimmedName));
        }

        if (crew.MaxSize != request.MaxSize)
        {
            changes.Add(new CrewSettingChangeItem(
                CrewSettingField.MaxSize,
                crew.MaxSize.ToString(),
                request.MaxSize.ToString()));
        }

        if (crew.Privacy != privacy)
        {
            changes.Add(new CrewSettingChangeItem(
                CrewSettingField.Privacy,
                crew.Privacy.ToString(),
                privacy.ToString()));
        }

        if (crew.Scope != scope)
        {
            changes.Add(new CrewSettingChangeItem(
                CrewSettingField.Scope,
                crew.Scope.ToString(),
                scope.ToString()));
        }

        var requestedCountry = scope == CrewScope.Local
            ? CountryCodes.Normalize(request.CountryCode) ?? string.Empty
            : string.Empty;
        var currentCountry = crew.CountryCode ?? string.Empty;
        if (!string.Equals(currentCountry, requestedCountry, StringComparison.Ordinal))
        {
            changes.Add(new CrewSettingChangeItem(
                CrewSettingField.CountryCode,
                currentCountry,
                requestedCountry));
        }

        var requestedZips = scope == CrewScope.Local
            ? ZipCodeList.Normalize(request.AllowedZipCodes)
            : Array.Empty<string>();
        var currentZips = AllowedZipCodeSync.GetCrewZips(crew);
        if (!ZipCodeList.SequenceEqual(currentZips, requestedZips))
        {
            changes.Add(new CrewSettingChangeItem(
                CrewSettingField.AllowedZipCodes,
                ZipCodeList.Serialize(currentZips),
                ZipCodeList.Serialize(requestedZips)));
        }

        if (crew.AllowSurvivalThresholds != request.AllowSurvivalThresholds)
        {
            changes.Add(new CrewSettingChangeItem(
                CrewSettingField.AllowSurvivalThresholds,
                crew.AllowSurvivalThresholds.ToString(),
                request.AllowSurvivalThresholds.ToString()));
        }

        if (crew.SurvivalThresholdContributionPercent != request.SurvivalThresholdContributionPercent)
        {
            changes.Add(new CrewSettingChangeItem(
                CrewSettingField.SurvivalThresholdContributionPercent,
                crew.SurvivalThresholdContributionPercent.ToString(),
                request.SurvivalThresholdContributionPercent.ToString()));
        }

        if (crew.RequireApprovalForEdits != request.RequireApprovalForEdits)
        {
            changes.Add(new CrewSettingChangeItem(
                CrewSettingField.RequireApprovalForEdits,
                crew.RequireApprovalForEdits.ToString(),
                request.RequireApprovalForEdits.ToString()));
        }

        var duoMode = Enum.TryParse<DuoVoteTimeoutMode>(request.DuoVoteTimeoutMode, true, out var parsedDuo)
            && Enum.IsDefined(parsedDuo)
            ? parsedDuo
            : DuoVoteTimeoutMode.AutoReject;
        if (crew.DuoVoteTimeoutMode != duoMode)
        {
            changes.Add(new CrewSettingChangeItem(
                CrewSettingField.DuoVoteTimeoutMode,
                crew.DuoVoteTimeoutMode.ToString(),
                duoMode.ToString()));
        }

        if (crew.AutoResolveOverTime != request.AutoResolveOverTime)
        {
            changes.Add(new CrewSettingChangeItem(
                CrewSettingField.AutoResolveOverTime,
                crew.AutoResolveOverTime.ToString(),
                request.AutoResolveOverTime.ToString()));
        }

        if (crew.BaseAutoResolveHours != request.BaseAutoResolveHours)
        {
            changes.Add(new CrewSettingChangeItem(
                CrewSettingField.BaseAutoResolveHours,
                crew.BaseAutoResolveHours.ToString(),
                request.BaseAutoResolveHours.ToString()));
        }

        if (crew.ChangeAutoResolveTimerOnFirstReject != request.ChangeAutoResolveTimerOnFirstReject)
        {
            changes.Add(new CrewSettingChangeItem(
                CrewSettingField.ChangeAutoResolveTimerOnFirstReject,
                crew.ChangeAutoResolveTimerOnFirstReject.ToString(),
                request.ChangeAutoResolveTimerOnFirstReject.ToString()));
        }

        if (crew.AutoResolveHoursAfterFirstReject != request.AutoResolveHoursAfterFirstReject)
        {
            changes.Add(new CrewSettingChangeItem(
                CrewSettingField.AutoResolveHoursAfterFirstReject,
                crew.AutoResolveHoursAfterFirstReject.ToString(),
                request.AutoResolveHoursAfterFirstReject.ToString()));
        }

        if (crew.InNeedDefaultThreshold != request.InNeedDefaultThreshold)
        {
            changes.Add(new CrewSettingChangeItem(
                CrewSettingField.InNeedDefaultThreshold,
                crew.InNeedDefaultThreshold.ToString("0.##"),
                request.InNeedDefaultThreshold.ToString("0.##")));
        }

        if (crew.FinancialMembershipContributionFloor != request.FinancialMembershipContributionFloor)
        {
            changes.Add(new CrewSettingChangeItem(
                CrewSettingField.FinancialMembershipContributionFloor,
                crew.FinancialMembershipContributionFloor.ToString("0.##"),
                request.FinancialMembershipContributionFloor.ToString("0.##")));
        }

        if (crew.LibraryOfThingsEnabled != request.LibraryOfThingsEnabled)
        {
            changes.Add(new CrewSettingChangeItem(
                CrewSettingField.LibraryOfThingsEnabled,
                crew.LibraryOfThingsEnabled.ToString(),
                request.LibraryOfThingsEnabled.ToString()));
        }

        var memberCycleCapMode = CrewUpdateValidator.ParseCycleCapMode(request.MemberCycleCapMode);
        if (crew.MemberCycleCapMode != memberCycleCapMode)
        {
            changes.Add(new CrewSettingChangeItem(
                CrewSettingField.MemberCycleCapMode,
                crew.MemberCycleCapMode.ToString(),
                memberCycleCapMode.ToString()));
        }

        if (crew.MemberCycleCapFixedAmount != request.MemberCycleCapFixedAmount)
        {
            changes.Add(new CrewSettingChangeItem(
                CrewSettingField.MemberCycleCapFixedAmount,
                crew.MemberCycleCapFixedAmount.ToString("0.##"),
                request.MemberCycleCapFixedAmount.ToString("0.##")));
        }

        if (crew.MemberCycleCapMultiplier != request.MemberCycleCapMultiplier)
        {
            changes.Add(new CrewSettingChangeItem(
                CrewSettingField.MemberCycleCapMultiplier,
                crew.MemberCycleCapMultiplier.ToString("0.####"),
                request.MemberCycleCapMultiplier.ToString("0.####")));
        }

        var nonMemberCycleCapMode = CrewUpdateValidator.ParseCycleCapMode(request.NonMemberCycleCapMode);
        if (crew.NonMemberCycleCapMode != nonMemberCycleCapMode)
        {
            changes.Add(new CrewSettingChangeItem(
                CrewSettingField.NonMemberCycleCapMode,
                crew.NonMemberCycleCapMode.ToString(),
                nonMemberCycleCapMode.ToString()));
        }

        if (crew.NonMemberCycleCapFixedAmount != request.NonMemberCycleCapFixedAmount)
        {
            changes.Add(new CrewSettingChangeItem(
                CrewSettingField.NonMemberCycleCapFixedAmount,
                crew.NonMemberCycleCapFixedAmount.ToString("0.##"),
                request.NonMemberCycleCapFixedAmount.ToString("0.##")));
        }

        if (crew.NonMemberCycleCapMultiplier != request.NonMemberCycleCapMultiplier)
        {
            changes.Add(new CrewSettingChangeItem(
                CrewSettingField.NonMemberCycleCapMultiplier,
                crew.NonMemberCycleCapMultiplier.ToString("0.####"),
                request.NonMemberCycleCapMultiplier.ToString("0.####")));
        }

        if (crew.AllowCrewmateFileAttachments != request.AllowCrewmateFileAttachments)
        {
            changes.Add(new CrewSettingChangeItem(
                CrewSettingField.AllowCrewmateFileAttachments,
                crew.AllowCrewmateFileAttachments.ToString(),
                request.AllowCrewmateFileAttachments.ToString()));
        }

        if (crew.MinimumCrewmateTenureDaysForAttachments != request.MinimumCrewmateTenureDaysForAttachments)
        {
            changes.Add(new CrewSettingChangeItem(
                CrewSettingField.MinimumCrewmateTenureDaysForAttachments,
                crew.MinimumCrewmateTenureDaysForAttachments.ToString(),
                request.MinimumCrewmateTenureDaysForAttachments.ToString()));
        }

        if (crew.MinimumContributionForAttachments != request.MinimumContributionForAttachments)
        {
            changes.Add(new CrewSettingChangeItem(
                CrewSettingField.MinimumContributionForAttachments,
                crew.MinimumContributionForAttachments.ToString("0.##"),
                request.MinimumContributionForAttachments.ToString("0.##")));
        }

        if (crew.MinimumCrewmateTenureDaysForProposals != request.MinimumCrewmateTenureDaysForProposals)
        {
            changes.Add(new CrewSettingChangeItem(
                CrewSettingField.MinimumCrewmateTenureDaysForProposals,
                crew.MinimumCrewmateTenureDaysForProposals.ToString(),
                request.MinimumCrewmateTenureDaysForProposals.ToString()));
        }

        if (crew.MinimumContributionForProposals != request.MinimumContributionForProposals)
        {
            changes.Add(new CrewSettingChangeItem(
                CrewSettingField.MinimumContributionForProposals,
                crew.MinimumContributionForProposals.ToString("0.##"),
                request.MinimumContributionForProposals.ToString("0.##")));
        }

        if (crew.AllowCrossCrewGiving != request.AllowCrossCrewGiving)
        {
            changes.Add(new CrewSettingChangeItem(
                CrewSettingField.AllowCrossCrewGiving,
                crew.AllowCrossCrewGiving.ToString(),
                request.AllowCrossCrewGiving.ToString()));
        }

        var newImageResourceId = NormalizeResourceId(request.ImageResourceId);
        var currentImageResourceId = crew.ImageResourceId ?? string.Empty;
        if (!string.Equals(currentImageResourceId, newImageResourceId, StringComparison.Ordinal))
        {
            changes.Add(new CrewSettingChangeItem(
                CrewSettingField.ImageResourceId,
                currentImageResourceId,
                newImageResourceId));
        }

        return changes;
    }

    public static string NormalizeResourceId(string? value) =>
        string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
}

public static class CrewSettingsChangeDescriber
{
    public const string DefaultTitle = "Change crew setting";

    public static string BuildTitle(CrewSettingChangeItem change) =>
        change.Field switch
        {
            CrewSettingField.ImageResourceId => string.IsNullOrEmpty(change.NewValue)
                ? "Remove crew image"
                : "Change crew image",
            _ => $"Change {FormatFieldLabel(change.Field).ToLowerInvariant()}"
        };

    public static string BuildDescription(CrewSettingChangeItem change)
    {
        var label = FormatFieldLabel(change.Field);
        var oldDisplay = FormatDisplayValue(change.Field, change.OldValue);
        var newDisplay = FormatDisplayValue(change.Field, change.NewValue);
        var purpose = BuildPurpose(change.Field);

        if (change.Field == CrewSettingField.ImageResourceId)
        {
            return string.IsNullOrEmpty(purpose)
                ? $"{label}\n{oldDisplay} → {newDisplay}"
                : $"{label}\n{oldDisplay} → {newDisplay}\n\n{purpose}";
        }

        return string.IsNullOrEmpty(purpose)
            ? $"{label}\n{oldDisplay} → {newDisplay}"
            : $"{label}\n{oldDisplay} → {newDisplay}\n\n{purpose}";
    }

    public static string FormatFieldLabel(CrewSettingField field) =>
        field switch
        {
            CrewSettingField.Name => "Crew name",
            CrewSettingField.MaxSize => "Crew size limit",
            CrewSettingField.Privacy => "Crew privacy",
            CrewSettingField.Scope => "Location type",
            CrewSettingField.CountryCode => "Country",
            CrewSettingField.AllowedZipCodes => "Allowed postal codes",
            CrewSettingField.RadiusMiles => "Distance (legacy)",
            CrewSettingField.AllowSurvivalThresholds => "Allow survival thresholds",
            CrewSettingField.SurvivalThresholdContributionPercent =>
                "Percent of monthly contributions for survival thresholds",
            CrewSettingField.RequireApprovalForEdits => "Require approval for crew edits",
            CrewSettingField.DuoVoteTimeoutMode => "Tied vote timeout",
            CrewSettingField.AutoResolveOverTime => "Auto-resolve over time",
            CrewSettingField.BaseAutoResolveHours => "Base auto-resolve (hours)",
            CrewSettingField.ChangeAutoResolveTimerOnFirstReject =>
                "Change auto-resolve timer on first reject",
            CrewSettingField.AutoResolveHoursAfterFirstReject =>
                "Auto-resolve after first reject (hours)",
            CrewSettingField.InNeedDefaultThreshold => "In-need threshold",
            CrewSettingField.FinancialMembershipContributionFloor =>
                "Financial membership contribution floor",
            CrewSettingField.LibraryOfThingsEnabled => "Library of Things",
            CrewSettingField.MemberCycleCapMode => "Member cycle cap mode",
            CrewSettingField.MemberCycleCapFixedAmount => "Member cycle cap amount",
            CrewSettingField.MemberCycleCapMultiplier => "Member cycle cap multiplier",
            CrewSettingField.NonMemberCycleCapMode => "Non-member cycle cap mode",
            CrewSettingField.NonMemberCycleCapFixedAmount => "Non-member cycle cap amount",
            CrewSettingField.NonMemberCycleCapMultiplier => "Non-member cycle cap multiplier",
            CrewSettingField.AllowCrewmateFileAttachments =>
                "Allow crewmates to attach files to crew content",
            CrewSettingField.MinimumCrewmateTenureDaysForAttachments =>
                "Minimum crewmate tenure for attachments (days)",
            CrewSettingField.MinimumContributionForAttachments =>
                "Minimum lifetime contribution for attachments",
            CrewSettingField.MinimumCrewmateTenureDaysForProposals =>
                "Minimum crewmate tenure to create proposals (days)",
            CrewSettingField.MinimumContributionForProposals =>
                "Minimum lifetime contribution to create proposals",
            CrewSettingField.AllowCrossCrewGiving => "Allow cross-crew giving",
            CrewSettingField.ImageResourceId => "Crew image",
            _ => field.ToString()
        };

    public static string BuildPurpose(CrewSettingField field) =>
        field switch
        {
            CrewSettingField.AllowSurvivalThresholds =>
                "Survival thresholds are small monthly gifts for crewmates who opt into “Needs survival aid.” "
                + "Each month the crew sets aside a chosen percent of monthly giving capacity and splits that pool "
                + "evenly among those crewmates (rounded up). Turn this off if your crew only wants concentrated-cycle "
                + "and emergency aid.",
            CrewSettingField.SurvivalThresholdContributionPercent =>
                "When survival thresholds are allowed, this chooses what percent of the crew’s monthly giving capacity "
                + "is dedicated to them (1–100, default 50%). That pool is split evenly among crewmates who need "
                + "survival aid and rounded up to the next whole dollar for each recipient.",
            CrewSettingField.RequireApprovalForEdits =>
                "When enabled, changes made to crew settings go through the proposal approval process.",
            CrewSettingField.AutoResolveOverTime =>
                "When enabled, pending proposals resolve automatically when the approval timer expires. "
                + "The side with more votes wins; equal counts use tied vote timeout.",
            CrewSettingField.DuoVoteTimeoutMode =>
                "Proposals can settle early once approve or reject reaches a majority of eligible voters "
                + "(half, rounded up). When the timer expires instead, whichever side has more votes wins. "
                + "Equal approve/reject counts follow this tied-vote timeout setting.",
            CrewSettingField.BaseAutoResolveHours =>
                "Initial approval window before a pending proposal auto-resolves. If a reject vote is cast and "
                + "“Change auto-resolve timer on first reject” is on, the timer switches to the post-reject duration instead.",
            CrewSettingField.ChangeAutoResolveTimerOnFirstReject =>
                "After the first reject vote, replace the remaining base timer with the post-reject duration.",
            CrewSettingField.AutoResolveHoursAfterFirstReject =>
                "When the first reject vote is cast, the approval timer resets to this duration.",
            CrewSettingField.InNeedDefaultThreshold =>
                "Crewmates whose 3-month average (excluding Library of Things) is at or below this cannot opt out of in-need.",
            CrewSettingField.FinancialMembershipContributionFloor =>
                "Average monthly contribution floor for financial membership. Average includes Library of Things gifts.",
            CrewSettingField.AllowCrewmateFileAttachments =>
                "Applies to chats, posts, comments, and library offerings. Does not affect friend DMs.",
            CrewSettingField.AllowCrossCrewGiving =>
                "When on, crewmates can contribute financially to other crews in the fleet. When off, they can only give "
                + "within this crew (others may still give to this crew).",
            CrewSettingField.MemberCycleCapMode =>
                "Whether the member cycle cap is a fixed dollar amount or derived from monthly giving capacity × multiplier.",
            CrewSettingField.NonMemberCycleCapMode =>
                "Whether the non-member cycle cap is a fixed dollar amount or derived from monthly giving capacity × multiplier.",
            CrewSettingField.MemberCycleCapMultiplier =>
                "Current crew-wide monthly giving capacity (3-month gift average excluding Library of Things) × multiplier.",
            CrewSettingField.NonMemberCycleCapMultiplier =>
                "Current crew-wide monthly giving capacity (3-month gift average excluding Library of Things) × multiplier.",
            CrewSettingField.ImageResourceId =>
                "The image shown on the crew ID card and related crew surfaces.",
            CrewSettingField.RadiusMiles =>
                "Legacy distance setting; no longer applied.",
            _ => string.Empty
        };

    private static string FormatDisplayValue(CrewSettingField field, string? value) =>
        field switch
        {
            CrewSettingField.AllowSurvivalThresholds
                or CrewSettingField.RequireApprovalForEdits
                or CrewSettingField.AutoResolveOverTime
                or CrewSettingField.ChangeAutoResolveTimerOnFirstReject
                or CrewSettingField.LibraryOfThingsEnabled
                or CrewSettingField.AllowCrewmateFileAttachments
                or CrewSettingField.AllowCrossCrewGiving =>
                FormatBool(value),
            CrewSettingField.CountryCode =>
                $"\"{FormatCountry(value)}\"",
            CrewSettingField.AllowedZipCodes =>
                $"\"{ZipCodeList.FormatDisplay(ZipCodeList.Deserialize(value))}\"",
            CrewSettingField.DuoVoteTimeoutMode =>
                FormatDuoMode(value),
            CrewSettingField.SurvivalThresholdContributionPercent =>
                $"{value}%",
            CrewSettingField.InNeedDefaultThreshold
                or CrewSettingField.FinancialMembershipContributionFloor
                or CrewSettingField.MemberCycleCapFixedAmount
                or CrewSettingField.NonMemberCycleCapFixedAmount
                or CrewSettingField.MinimumContributionForAttachments
                or CrewSettingField.MinimumContributionForProposals =>
                $"${value}",
            CrewSettingField.BaseAutoResolveHours
                or CrewSettingField.AutoResolveHoursAfterFirstReject =>
                $"{value} hours",
            CrewSettingField.MinimumCrewmateTenureDaysForAttachments
                or CrewSettingField.MinimumCrewmateTenureDaysForProposals =>
                $"{value} days",
            CrewSettingField.MaxSize =>
                $"{value} members",
            CrewSettingField.RadiusMiles =>
                $"{value} miles",
            CrewSettingField.Name =>
                $"\"{value}\"",
            CrewSettingField.ImageResourceId =>
                string.IsNullOrWhiteSpace(value) ? "(none)" : "(image set)",
            _ => string.IsNullOrWhiteSpace(value) ? "(none)" : value!
        };

    private static string FormatBool(string? value) =>
        bool.TryParse(value, out var parsed) && parsed ? "Yes" : "No";

    private static string FormatCountry(string? value) =>
        string.IsNullOrWhiteSpace(value) ? "(none)" : value.Trim().ToUpperInvariant();

    private static string FormatDuoMode(string? value) =>
        value switch
        {
            nameof(DuoVoteTimeoutMode.AutoApprove) => "Auto approve",
            nameof(DuoVoteTimeoutMode.ResolveOnFirstVote) => "Resolve on next vote",
            _ => "Auto reject"
        };
}
