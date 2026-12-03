using LiberationFleet.Server.Application.Common;
using LiberationFleet.Server.Application.Features.Fleets.Commands.UpdateFleet;
using LiberationFleet.Server.Domain.Entities;
using LiberationFleet.Server.Domain.Enums;

namespace LiberationFleet.Server.Application.Features.Fleets;

public sealed record FleetSettingChangeItem(
    FleetSettingField Field,
    string? OldValue,
    string NewValue);

public static class FleetSettingsChangeDetector
{
    public static IReadOnlyList<FleetSettingChangeItem> DetectChanges(
        Fleet fleet,
        UpdateFleetCommand request,
        CrewPrivacy privacy,
        CrewScope scope)
    {
        var changes = new List<FleetSettingChangeItem>();
        var trimmedName = request.Name.Trim();

        if (!string.Equals(fleet.Name, trimmedName, StringComparison.Ordinal))
        {
            changes.Add(new FleetSettingChangeItem(FleetSettingField.Name, fleet.Name, trimmedName));
        }

        if (fleet.Privacy != privacy)
        {
            changes.Add(new FleetSettingChangeItem(FleetSettingField.Privacy, fleet.Privacy.ToString(), privacy.ToString()));
        }

        if (fleet.Scope != scope)
        {
            changes.Add(new FleetSettingChangeItem(FleetSettingField.Scope, fleet.Scope.ToString(), scope.ToString()));
        }

        var requestedCountry = scope == CrewScope.Local
            ? CountryCodes.Normalize(request.CountryCode) ?? string.Empty
            : string.Empty;
        var currentCountry = fleet.CountryCode ?? string.Empty;
        if (!string.Equals(currentCountry, requestedCountry, StringComparison.Ordinal))
        {
            changes.Add(new FleetSettingChangeItem(
                FleetSettingField.CountryCode,
                currentCountry,
                requestedCountry));
        }

        var requestedZips = scope == CrewScope.Local
            ? ZipCodeList.Normalize(request.AllowedZipCodes)
            : Array.Empty<string>();
        var currentZips = AllowedZipCodeSync.GetFleetZips(fleet);
        if (!ZipCodeList.SequenceEqual(currentZips, requestedZips))
        {
            changes.Add(new FleetSettingChangeItem(
                FleetSettingField.AllowedZipCodes,
                ZipCodeList.Serialize(currentZips),
                ZipCodeList.Serialize(requestedZips)));
        }

        if (fleet.RequireApprovalForEdits != request.RequireApprovalForEdits)
        {
            changes.Add(new FleetSettingChangeItem(
                FleetSettingField.RequireApprovalForEdits,
                fleet.RequireApprovalForEdits.ToString(),
                request.RequireApprovalForEdits.ToString()));
        }

        var duoMode = Enum.TryParse<DuoVoteTimeoutMode>(request.DuoVoteTimeoutMode, true, out var parsedDuo)
            && Enum.IsDefined(parsedDuo)
            ? parsedDuo
            : DuoVoteTimeoutMode.AutoReject;
        if (fleet.DuoVoteTimeoutMode != duoMode)
        {
            changes.Add(new FleetSettingChangeItem(
                FleetSettingField.DuoVoteTimeoutMode,
                fleet.DuoVoteTimeoutMode.ToString(),
                duoMode.ToString()));
        }

        if (fleet.AutoResolveOverTime != request.AutoResolveOverTime)
        {
            changes.Add(new FleetSettingChangeItem(
                FleetSettingField.AutoResolveOverTime,
                fleet.AutoResolveOverTime.ToString(),
                request.AutoResolveOverTime.ToString()));
        }

        if (fleet.BaseAutoResolveHours != request.BaseAutoResolveHours)
        {
            changes.Add(new FleetSettingChangeItem(
                FleetSettingField.BaseAutoResolveHours,
                fleet.BaseAutoResolveHours.ToString(),
                request.BaseAutoResolveHours.ToString()));
        }

        if (fleet.ChangeAutoResolveTimerOnFirstReject != request.ChangeAutoResolveTimerOnFirstReject)
        {
            changes.Add(new FleetSettingChangeItem(
                FleetSettingField.ChangeAutoResolveTimerOnFirstReject,
                fleet.ChangeAutoResolveTimerOnFirstReject.ToString(),
                request.ChangeAutoResolveTimerOnFirstReject.ToString()));
        }

        if (fleet.AutoResolveHoursAfterFirstReject != request.AutoResolveHoursAfterFirstReject)
        {
            changes.Add(new FleetSettingChangeItem(
                FleetSettingField.AutoResolveHoursAfterFirstReject,
                fleet.AutoResolveHoursAfterFirstReject.ToString(),
                request.AutoResolveHoursAfterFirstReject.ToString()));
        }

        if (fleet.LibraryOfThingsEnabled != request.LibraryOfThingsEnabled)
        {
            changes.Add(new FleetSettingChangeItem(
                FleetSettingField.LibraryOfThingsEnabled,
                fleet.LibraryOfThingsEnabled.ToString(),
                request.LibraryOfThingsEnabled.ToString()));
        }

        if (fleet.AllowCrewmateFileAttachments != request.AllowCrewmateFileAttachments)
        {
            changes.Add(new FleetSettingChangeItem(
                FleetSettingField.AllowCrewmateFileAttachments,
                fleet.AllowCrewmateFileAttachments.ToString(),
                request.AllowCrewmateFileAttachments.ToString()));
        }

        if (fleet.MinimumCrewmateTenureDaysForAttachments != request.MinimumCrewmateTenureDaysForAttachments)
        {
            changes.Add(new FleetSettingChangeItem(
                FleetSettingField.MinimumCrewmateTenureDaysForAttachments,
                fleet.MinimumCrewmateTenureDaysForAttachments.ToString(),
                request.MinimumCrewmateTenureDaysForAttachments.ToString()));
        }

        if (fleet.MinimumContributionForAttachments != request.MinimumContributionForAttachments)
        {
            changes.Add(new FleetSettingChangeItem(
                FleetSettingField.MinimumContributionForAttachments,
                fleet.MinimumContributionForAttachments.ToString("0.##"),
                request.MinimumContributionForAttachments.ToString("0.##")));
        }

        if (fleet.MinimumCrewmateTenureDaysForProposals != request.MinimumCrewmateTenureDaysForProposals)
        {
            changes.Add(new FleetSettingChangeItem(
                FleetSettingField.MinimumCrewmateTenureDaysForProposals,
                fleet.MinimumCrewmateTenureDaysForProposals.ToString(),
                request.MinimumCrewmateTenureDaysForProposals.ToString()));
        }

        if (fleet.MinimumContributionForProposals != request.MinimumContributionForProposals)
        {
            changes.Add(new FleetSettingChangeItem(
                FleetSettingField.MinimumContributionForProposals,
                fleet.MinimumContributionForProposals.ToString("0.##"),
                request.MinimumContributionForProposals.ToString("0.##")));
        }

        var newImageResourceId = NormalizeResourceId(request.ImageResourceId);
        var currentImageResourceId = fleet.ImageResourceId ?? string.Empty;
        if (!string.Equals(currentImageResourceId, newImageResourceId, StringComparison.Ordinal))
        {
            changes.Add(new FleetSettingChangeItem(
                FleetSettingField.ImageResourceId,
                currentImageResourceId,
                newImageResourceId));
        }

        return changes;
    }

    public static string NormalizeResourceId(string? value) =>
        string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
}

public static class FleetSettingsChangeDescriber
{
    public const string DefaultTitle = "Change fleet setting";

    public static string BuildTitle(FleetSettingChangeItem change) =>
        change.Field switch
        {
            FleetSettingField.ImageResourceId => string.IsNullOrEmpty(change.NewValue)
                ? "Remove fleet image"
                : "Change fleet image",
            _ => $"Change {FormatFieldLabel(change.Field).ToLowerInvariant()}"
        };

    public static string BuildDescription(FleetSettingChangeItem change)
    {
        var label = FormatFieldLabel(change.Field);
        var oldDisplay = FormatDisplayValue(change.Field, change.OldValue);
        var newDisplay = FormatDisplayValue(change.Field, change.NewValue);
        var purpose = BuildPurpose(change.Field);

        return string.IsNullOrEmpty(purpose)
            ? $"{label}\n{oldDisplay} → {newDisplay}"
            : $"{label}\n{oldDisplay} → {newDisplay}\n\n{purpose}";
    }

    public static string FormatFieldLabel(FleetSettingField field) =>
        field switch
        {
            FleetSettingField.Name => "Fleet name",
            FleetSettingField.Privacy => "Fleet privacy",
            FleetSettingField.Scope => "Location type",
            FleetSettingField.CountryCode => "Country",
            FleetSettingField.AllowedZipCodes => "Allowed postal codes",
            FleetSettingField.RadiusMiles => "Distance (legacy)",
            FleetSettingField.RequireApprovalForEdits => "Require approval for fleet edits",
            FleetSettingField.DuoVoteTimeoutMode => "Tied vote timeout",
            FleetSettingField.AutoResolveOverTime => "Auto-resolve over time",
            FleetSettingField.BaseAutoResolveHours => "Base auto-resolve (hours)",
            FleetSettingField.ChangeAutoResolveTimerOnFirstReject =>
                "Change auto-resolve timer on first reject",
            FleetSettingField.AutoResolveHoursAfterFirstReject =>
                "Auto-resolve after first reject (hours)",
            FleetSettingField.LibraryOfThingsEnabled => "Library of Things",
            FleetSettingField.AllowCrewmateFileAttachments =>
                "Allow crewmates to attach files to fleet content",
            FleetSettingField.MinimumCrewmateTenureDaysForAttachments =>
                "Minimum tenure for attachments (days)",
            FleetSettingField.MinimumContributionForAttachments =>
                "Minimum lifetime contribution for attachments",
            FleetSettingField.MinimumCrewmateTenureDaysForProposals =>
                "Minimum tenure to create proposals (days)",
            FleetSettingField.MinimumContributionForProposals =>
                "Minimum lifetime contribution to create proposals",
            FleetSettingField.ImageResourceId => "Fleet image",
            _ => field.ToString()
        };

    public static string BuildPurpose(FleetSettingField field) =>
        field switch
        {
            FleetSettingField.RequireApprovalForEdits =>
                "When enabled, changes made to fleet settings go through the proposal approval process.",
            FleetSettingField.AutoResolveOverTime =>
                "When enabled, pending proposals resolve automatically when the approval timer expires. "
                + "The side with more votes wins; equal counts use tied vote timeout.",
            FleetSettingField.DuoVoteTimeoutMode =>
                "Proposals can settle early once approve or reject reaches a majority of eligible voters "
                + "(half, rounded up). When the timer expires instead, whichever side has more votes wins. "
                + "Equal approve/reject counts follow this tied-vote timeout setting.",
            FleetSettingField.BaseAutoResolveHours =>
                "Initial approval window before a pending proposal auto-resolves. If a reject vote is cast and "
                + "“Change auto-resolve timer on first reject” is on, the timer switches to the post-reject duration instead.",
            FleetSettingField.ChangeAutoResolveTimerOnFirstReject =>
                "After the first reject vote, replace the remaining base timer with the post-reject duration.",
            FleetSettingField.AutoResolveHoursAfterFirstReject =>
                "When the first reject vote is cast, the approval timer resets to this duration.",
            FleetSettingField.AllowCrewmateFileAttachments =>
                "Applies to fleet chats, forums, comments, and library offerings.",
            FleetSettingField.ImageResourceId =>
                "The image shown on the fleet ID card and related fleet surfaces.",
            FleetSettingField.RadiusMiles =>
                "Legacy distance setting; no longer applied.",
            _ => string.Empty
        };

    private static string FormatDisplayValue(FleetSettingField field, string? value) =>
        field switch
        {
            FleetSettingField.RequireApprovalForEdits
                or FleetSettingField.AutoResolveOverTime
                or FleetSettingField.ChangeAutoResolveTimerOnFirstReject
                or FleetSettingField.LibraryOfThingsEnabled
                or FleetSettingField.AllowCrewmateFileAttachments =>
                FormatBool(value),
            FleetSettingField.CountryCode =>
                $"\"{FormatCountry(value)}\"",
            FleetSettingField.AllowedZipCodes =>
                $"\"{ZipCodeList.FormatDisplay(ZipCodeList.Deserialize(value))}\"",
            FleetSettingField.DuoVoteTimeoutMode =>
                FormatDuoMode(value),
            FleetSettingField.MinimumContributionForAttachments
                or FleetSettingField.MinimumContributionForProposals =>
                $"${value}",
            FleetSettingField.BaseAutoResolveHours
                or FleetSettingField.AutoResolveHoursAfterFirstReject =>
                $"{value} hours",
            FleetSettingField.MinimumCrewmateTenureDaysForAttachments
                or FleetSettingField.MinimumCrewmateTenureDaysForProposals =>
                $"{value} days",
            FleetSettingField.RadiusMiles =>
                $"{value} miles",
            FleetSettingField.Name =>
                $"\"{value}\"",
            FleetSettingField.ImageResourceId =>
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
