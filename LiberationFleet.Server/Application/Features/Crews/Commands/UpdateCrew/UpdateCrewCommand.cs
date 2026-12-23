using LiberationFleet.Server.Application.Common;
using LiberationFleet.Server.Application.Common.Interfaces;
using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Application.Features.Crews;
using LiberationFleet.Server.Application.Features.Crews.Contracts;
using LiberationFleet.Server.Application.Features.Notifications;
using LiberationFleet.Server.Application.Features.Proposals;
using LiberationFleet.Server.Application.Services;
using LiberationFleet.Server.Domain.Entities;
using LiberationFleet.Server.Domain.Enums;
using MediatR;

namespace LiberationFleet.Server.Application.Features.Crews.Commands.UpdateCrew;

public record UpdateCrewCommand(
    string Name,
    int MaxSize,
    string Privacy,
    string Scope,
    string? CountryCode,
    IReadOnlyList<string> AllowedZipCodes,
    bool AllowSurvivalThresholds,
    int SurvivalThresholdContributionPercent,
    bool RequireApprovalForEdits,
    string DuoVoteTimeoutMode,
    bool AutoResolveOverTime,
    int BaseAutoResolveHours,
    bool ChangeAutoResolveTimerOnFirstReject,
    int AutoResolveHoursAfterFirstReject,
    decimal InNeedDefaultThreshold,
    decimal FinancialMembershipContributionFloor,
    bool LibraryOfThingsEnabled,
    string MemberCycleCapMode,
    decimal MemberCycleCapFixedAmount,
    decimal MemberCycleCapMultiplier,
    string NonMemberCycleCapMode,
    decimal NonMemberCycleCapFixedAmount,
    decimal NonMemberCycleCapMultiplier,
    bool AllowCrewmateFileAttachments,
    int MinimumCrewmateTenureDaysForAttachments,
    decimal MinimumContributionForAttachments,
    int MinimumCrewmateTenureDaysForProposals,
    decimal MinimumContributionForProposals,
    bool AllowCrossCrewGiving,
    string? ImageResourceId = null) : IRequest<CrewOperationResponse>;

public class UpdateCrewCommandHandler(
    ICurrentUserService currentUser,
    ICrewMembershipRepository membershipRepository,
    ICrewRepository crewRepository,
    IFleetRepository fleetRepository,
    IGiftRepository giftRepository,
    IMutualAidService mutualAidService,
    IMutualAidRepository mutualAidRepository,
    ContentTenureService contentTenureService,
    CrewSettingsProposalService crewSettingsProposalService,
    CrewInNeedReevaluationService crewInNeedReevaluationService,
    NotificationService notificationService,
    IUnitOfWork unitOfWork) : IRequestHandler<UpdateCrewCommand, CrewOperationResponse>
{
    public async Task<CrewOperationResponse> Handle(UpdateCrewCommand request, CancellationToken cancellationToken)
    {
        if (!currentUser.UserId.HasValue)
        {
            return new CrewOperationResponse { Success = false, Message = "Unauthorized." };
        }

        var membership = await membershipRepository.GetActiveMembershipAsync(currentUser.UserId.Value, cancellationToken);
        if (membership is null)
        {
            return new CrewOperationResponse { Success = false, Message = "You are not in a crew." };
        }

        var crew = await crewRepository.GetByIdAsync(membership.CrewId, cancellationToken);
        if (crew is null)
        {
            return new CrewOperationResponse { Success = false, Message = "Crew not found." };
        }

        var memberCount = await crewRepository.CountMembersAsync(crew.Id, cancellationToken);
        var validationError = CrewUpdateValidator.Validate(request, memberCount, out var privacy, out var scope);
        if (validationError is not null)
        {
            return validationError;
        }

        if (privacy == CrewPrivacy.FleetMembersOnly
            && await fleetRepository.GetFleetForCrewAsync(crew.Id, cancellationToken) is null)
        {
            return new CrewOperationResponse
            {
                Success = false,
                Message = "Fleet members only privacy requires your crew to belong to a fleet."
            };
        }

        var imageResourceId = CrewSettingsChangeDetector.NormalizeResourceId(request.ImageResourceId);
        if (imageResourceId.Length > 64)
        {
            return new CrewOperationResponse { Success = false, Message = "Crew image resource id is too long." };
        }

        var changes = CrewSettingsChangeDetector.DetectChanges(crew, request, privacy, scope);
        if (changes.Count == 0)
        {
            return new CrewOperationResponse { Success = false, Message = "No changes to save." };
        }

        if (changes.Any(c => c.Field == CrewSettingField.ImageResourceId))
        {
            var giftStats = await giftRepository.GetCrewmateGiftStatsAsync(
                currentUser.UserId.Value,
                membership.CrewId,
                crew.CurrentSeasonStartDate,
                cancellationToken);
            var tenureDays = await contentTenureService.GetCrewTenureDaysAsync(
                currentUser.UserId.Value,
                membership.CrewId,
                cancellationToken);

            if (!CrewContentPermissionService.CanAttachFilesToCrewContent(
                    crew,
                    membership,
                    giftStats.LifetimeContributions,
                    tenureDays))
            {
                return new CrewOperationResponse
                {
                    Success = false,
                    Message = "You are not allowed to change the crew image."
                };
            }
        }

        if (crew.RequireApprovalForEdits)
        {
            var (canPropose, proposeError) = await ProposalCreationAuthorization.EnsureCrewMemberCanCreateAsync(
                crew,
                membership,
                giftRepository,
                contentTenureService,
                cancellationToken);
            if (!canPropose)
            {
                return new CrewOperationResponse
                {
                    Success = false,
                    Message = proposeError ?? "You are not allowed to create proposals yet."
                };
            }

            var proposalsCreated = await crewSettingsProposalService.CreateProposalsAsync(
                crew,
                currentUser.UserId.Value,
                changes,
                cancellationToken);

            await unitOfWork.SaveChangesAsync(cancellationToken);

            var capacityWhenProposing = await mutualAidService.GetCrewMonthlyGivingCapacityAsync(
                crew.Id,
                cancellationToken);
            var recipientCountWhenProposing = await CountSurvivalThresholdRecipientsAsync(
                crew,
                cancellationToken);
            return new CrewOperationResponse
            {
                Success = true,
                Message = proposalsCreated == 1
                    ? "1 proposal submitted for crew approval."
                    : $"{proposalsCreated} proposals submitted for crew approval.",
                Crew = CrewMapper.MapCrew(
                    crew,
                    memberCount,
                    capacityWhenProposing,
                    survivalThresholdRecipientCount: recipientCountWhenProposing),
                ProposalsSubmitted = true,
                ProposalsCreated = proposalsCreated
            };
        }

        CrewSettingsProposalService.ApplyDirectUpdate(crew, request, privacy, scope);
        if (changes.Any(c => c.Field == CrewSettingField.ImageResourceId))
        {
            crew.ImageSetByUserId = crew.ImageResourceId is null ? null : currentUser.UserId.Value;
        }
        await unitOfWork.SaveChangesAsync(cancellationToken);

        if (changes.Any(c => c.Field == CrewSettingField.InNeedDefaultThreshold))
        {
            await crewInNeedReevaluationService.ReevaluateCrewAsync(crew.Id, cancellationToken);
        }

        var preview = string.Join(
            " ",
            changes.Select(c => CrewSettingsChangeDescriber.BuildDescription(c)));
        await notificationService.NotifyCrewAsync(
            membership.CrewId,
            NotificationKind.CrewSettingChanged,
            "Crew setting changed",
            NotificationPreview.BodyOrFallback(preview, "Crew settings were updated."),
            "/app/crew/edit",
            excludeUserId: currentUser.UserId.Value,
            cancellationToken: cancellationToken);

        var monthlyGivingCapacity = await mutualAidService.GetCrewMonthlyGivingCapacityAsync(
            crew.Id,
            cancellationToken);
        var survivalThresholdRecipientCount = await CountSurvivalThresholdRecipientsAsync(
            crew,
            cancellationToken);
        return new CrewOperationResponse
        {
            Success = true,
            Message = "Crew updated.",
            Crew = CrewMapper.MapCrew(
                crew,
                memberCount,
                monthlyGivingCapacity,
                survivalThresholdRecipientCount: survivalThresholdRecipientCount)
        };
    }

    private async Task<int> CountSurvivalThresholdRecipientsAsync(
        Crew crew,
        CancellationToken cancellationToken) =>
        crew.AllowSurvivalThresholds
            ? await mutualAidRepository.CountSeasonParticipantsNeedingSurvivalAidAsync(
                crew.Id,
                cancellationToken)
            : 0;
}
