using LiberationFleet.Server.Application.Common;
using LiberationFleet.Server.Application.Common.Interfaces;
using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Application.Features.Fleets.Contracts;
using LiberationFleet.Server.Application.Features.Crews;
using LiberationFleet.Server.Application.Features.Proposals;
using LiberationFleet.Server.Application.Services;
using LiberationFleet.Server.Domain.Enums;
using MediatR;

namespace LiberationFleet.Server.Application.Features.Fleets.Commands.UpdateFleet;

public record UpdateFleetCommand(
    string Name,
    string Privacy,
    string Scope,
    string? CountryCode,
    IReadOnlyList<string> AllowedZipCodes,
    bool RequireApprovalForEdits,
    string DuoVoteTimeoutMode,
    bool AutoResolveOverTime,
    int BaseAutoResolveHours,
    bool ChangeAutoResolveTimerOnFirstReject,
    int AutoResolveHoursAfterFirstReject,
    bool LibraryOfThingsEnabled,
    bool AllowCrewmateFileAttachments,
    int MinimumCrewmateTenureDaysForAttachments,
    decimal MinimumContributionForAttachments,
    int MinimumCrewmateTenureDaysForProposals,
    decimal MinimumContributionForProposals,
    string? ImageResourceId = null) : IRequest<FleetOperationResponse>;

public class UpdateFleetCommandHandler(
    ICurrentUserService currentUser,
    ICrewMembershipRepository membershipRepository,
    IFleetRepository fleetRepository,
    IGiftRepository giftRepository,
    ContentTenureService contentTenureService,
    FleetSettingsProposalService fleetSettingsProposalService,
    IUnitOfWork unitOfWork) : IRequestHandler<UpdateFleetCommand, FleetOperationResponse>
{
    public async Task<FleetOperationResponse> Handle(UpdateFleetCommand request, CancellationToken cancellationToken)
    {
        if (!currentUser.UserId.HasValue)
        {
            return new FleetOperationResponse { Success = false, Message = "Unauthorized." };
        }

        var membership = await membershipRepository.GetActiveMembershipAsync(currentUser.UserId.Value, cancellationToken);
        if (membership is null)
        {
            return new FleetOperationResponse { Success = false, Message = "You are not in a crew." };
        }

        var fleet = await fleetRepository.GetFleetForCrewAsync(membership.CrewId, cancellationToken);
        if (fleet is null)
        {
            return new FleetOperationResponse { Success = false, Message = "Your crew is not in a fleet." };
        }

        if (!Enum.TryParse<CrewPrivacy>(request.Privacy, true, out var privacy)
            || !Enum.IsDefined(privacy)
            || privacy == CrewPrivacy.FleetMembersOnly
            || !Enum.TryParse<CrewScope>(request.Scope, true, out var scope)
            || !Enum.IsDefined(scope))
        {
            return new FleetOperationResponse { Success = false, Message = "Invalid privacy or scope." };
        }

        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > TextFieldLimits.OrgName)
        {
            return new FleetOperationResponse
            {
                Success = false,
                Message = $"Fleet name is required (max {TextFieldLimits.OrgName} characters)."
            };
        }

        if (scope == CrewScope.Local)
        {
            if (!ZipCodeList.TryValidateLocalRequired(
                    request.CountryCode, request.AllowedZipCodes, out _, out _, out var zipError))
            {
                return new FleetOperationResponse
                {
                    Success = false,
                    Message = zipError
                };
            }
        }
        else if (ZipCodeList.Normalize(request.AllowedZipCodes).Count > 0
            || !string.IsNullOrWhiteSpace(request.CountryCode))
        {
            return new FleetOperationResponse
            {
                Success = false,
                Message = "Country and allowed zip codes must be empty for online fleets."
            };
        }

        var imageResourceId = FleetSettingsChangeDetector.NormalizeResourceId(request.ImageResourceId);
        if (imageResourceId.Length > 64)
        {
            return new FleetOperationResponse { Success = false, Message = "Fleet image resource id is too long." };
        }

        var autoResolveError = CrewUpdateValidator.ValidateAutoResolveHours(
            request.BaseAutoResolveHours,
            request.AutoResolveHoursAfterFirstReject);
        if (autoResolveError is not null)
        {
            return new FleetOperationResponse { Success = false, Message = autoResolveError };
        }

        var changes = FleetSettingsChangeDetector.DetectChanges(fleet, request, privacy, scope);
        if (changes.Count == 0)
        {
            return new FleetOperationResponse { Success = false, Message = "No changes to save." };
        }

        if (changes.Any(c => c.Field == FleetSettingField.ImageResourceId))
        {
            var giftStats = await giftRepository.GetCrewmateGiftStatsAsync(
                currentUser.UserId.Value,
                membership.CrewId,
                membership.Crew?.CurrentSeasonStartDate,
                cancellationToken);
            var tenureDays = await contentTenureService.GetFleetTenureDaysAsync(
                currentUser.UserId.Value,
                fleet.Id,
                cancellationToken);

            if (!FleetContentPermissionService.CanAttachFilesToFleetContent(
                    fleet,
                    membership,
                    giftStats.LifetimeContributions,
                    tenureDays))
            {
                return new FleetOperationResponse
                {
                    Success = false,
                    Message = "You are not allowed to change the fleet image."
                };
            }
        }

        var crewCount = (await fleetRepository.GetFleetCrewsAsync(fleet.Id, cancellationToken)).Count;

        if (fleet.RequireApprovalForEdits)
        {
            var (canPropose, proposeError) = await ProposalCreationAuthorization.EnsureFleetMemberCanCreateAsync(
                fleet,
                membership,
                membership.Crew,
                giftRepository,
                contentTenureService,
                cancellationToken);
            if (!canPropose)
            {
                return new FleetOperationResponse
                {
                    Success = false,
                    Message = proposeError ?? "You are not allowed to create fleet proposals yet."
                };
            }

            var proposalsCreated = await fleetSettingsProposalService.CreateProposalsAsync(
                fleet,
                currentUser.UserId.Value,
                changes,
                cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            return new FleetOperationResponse
            {
                Success = true,
                Message = proposalsCreated == 1
                    ? "1 proposal submitted for fleet approval."
                    : $"{proposalsCreated} proposals submitted for fleet approval.",
                Fleet = FleetMapper.MapFleet(fleet, crewCount),
                ProposalsSubmitted = true,
                ProposalsCreated = proposalsCreated
            };
        }

        FleetSettingsProposalService.ApplyDirectUpdate(fleet, request, privacy, scope);
        if (changes.Any(c => c.Field == FleetSettingField.ImageResourceId))
        {
            fleet.ImageSetByUserId = fleet.ImageResourceId is null ? null : currentUser.UserId.Value;
        }
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var preview = string.Join(
            " ",
            changes.Select(c => FleetSettingsChangeDescriber.BuildDescription(c)));
        await fleetSettingsProposalService.NotifyFleetSettingChangedAsync(
            fleet.Id,
            currentUser.UserId.Value,
            cancellationToken,
            preview);

        return new FleetOperationResponse
        {
            Success = true,
            Message = "Fleet updated.",
            Fleet = FleetMapper.MapFleet(fleet, crewCount)
        };
    }
}
