using LiberationFleet.Server.Application.Common;
using LiberationFleet.Server.Application.Features.Crews.Commands.UpdateCrew;
using LiberationFleet.Server.Application.Features.Crews.Contracts;
using LiberationFleet.Server.Application.Features.Proposals;
using LiberationFleet.Server.Domain.Enums;

namespace LiberationFleet.Server.Application.Features.Crews;

public static class CrewUpdateValidator
{
    public static CrewOperationResponse? Validate(
        UpdateCrewCommand request,
        int memberCount,
        out CrewPrivacy privacy,
        out CrewScope scope)
    {
        privacy = CrewPrivacy.Public;
        scope = CrewScope.Online;

        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return Failure("Crew name is required.");
        }

        if (request.Name.Trim().Length > TextFieldLimits.OrgName)
        {
            return Failure($"Crew name must be {TextFieldLimits.OrgName} characters or fewer.");
        }

        if (request.MaxSize < 2 || request.MaxSize > 50)
        {
            return Failure("Crew size must be between 2 and 50.");
        }

        if (request.MaxSize < memberCount)
        {
            return Failure($"Crew size cannot be less than the current member count ({memberCount}).");
        }

        if (request.SurvivalThresholdContributionPercent is < 1 or > 100)
        {
            return Failure("Survival threshold contribution percent must be between 1 and 100.");
        }

        if (request.InNeedDefaultThreshold < 0)
        {
            return Failure("In-need threshold cannot be negative.");
        }

        if (request.FinancialMembershipContributionFloor < 0)
        {
            return Failure("Financial membership contribution floor cannot be negative.");
        }

        if (request.MemberCycleCapFixedAmount < 0 || request.NonMemberCycleCapFixedAmount < 0)
        {
            return Failure("Cycle cap amounts cannot be negative.");
        }

        if (request.MemberCycleCapMultiplier < 0 || request.NonMemberCycleCapMultiplier < 0)
        {
            return Failure("Cycle cap multipliers cannot be negative.");
        }

        if (request.MinimumCrewmateTenureDaysForAttachments < 0
            || request.MinimumCrewmateTenureDaysForProposals < 0)
        {
            return Failure("Minimum crewmate tenure cannot be negative.");
        }

        if (request.MinimumContributionForAttachments < 0 || request.MinimumContributionForProposals < 0)
        {
            return Failure("Minimum contribution amounts cannot be negative.");
        }

        var autoResolveError = ValidateAutoResolveHours(
            request.BaseAutoResolveHours,
            request.AutoResolveHoursAfterFirstReject);
        if (autoResolveError is not null)
        {
            return Failure(autoResolveError);
        }

        try
        {
            privacy = Enum.Parse<CrewPrivacy>(request.Privacy, ignoreCase: true);
            scope = Enum.Parse<CrewScope>(request.Scope, ignoreCase: true);
            if (!Enum.IsDefined(privacy) || !Enum.IsDefined(scope))
            {
                return Failure("Invalid privacy, location type, or cycle cap mode.");
            }

            _ = ParseCycleCapMode(request.MemberCycleCapMode);
            _ = ParseCycleCapMode(request.NonMemberCycleCapMode);
        }
        catch (ArgumentException)
        {
            return Failure("Invalid privacy, location type, or cycle cap mode.");
        }

        if (scope == CrewScope.Local)
        {
            if (!ZipCodeList.TryValidateLocalRequired(
                    request.CountryCode, request.AllowedZipCodes, out _, out _, out var zipError))
            {
                return Failure(zipError);
            }
        }
        else if (ZipCodeList.Normalize(request.AllowedZipCodes).Count > 0
            || !string.IsNullOrWhiteSpace(request.CountryCode))
        {
            return Failure("Country and allowed zip codes must be empty for online crews.");
        }

        return null;
    }

    public static CycleCapMode ParseCycleCapMode(string value) =>
        Enum.Parse<CycleCapMode>(value, ignoreCase: true);

    public static string? ValidateAutoResolveHours(int baseHours, int afterFirstRejectHours)
    {
        if (baseHours is < ProposalAutoResolveSettings.MinHours or > ProposalAutoResolveSettings.MaxHours)
        {
            return $"Base auto-resolve must be between {ProposalAutoResolveSettings.MinHours} and {ProposalAutoResolveSettings.MaxHours} hours.";
        }

        if (afterFirstRejectHours is < ProposalAutoResolveSettings.MinHours or > ProposalAutoResolveSettings.MaxHours)
        {
            return $"Auto-resolve after first reject must be between {ProposalAutoResolveSettings.MinHours} and {ProposalAutoResolveSettings.MaxHours} hours.";
        }

        return null;
    }

    private static CrewOperationResponse Failure(string message) =>
        new() { Success = false, Message = message };
}
