using LiberationFleet.Server.Application.Common;
using LiberationFleet.Server.Application.Common.Interfaces;
using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Application.Features.Gifts.Contracts;
using LiberationFleet.Server.Application.Features.Notifications;
using LiberationFleet.Server.Application.Services;
using LiberationFleet.Server.Domain.Entities;
using LiberationFleet.Server.Domain.Enums;
using MediatR;
using Microsoft.Extensions.Logging;

namespace LiberationFleet.Server.Application.Features.Gifts.Commands.VerifyGift;

public record VerifyGiftRequest(string Action, int? PaymentPlatformId = null);

public record VerifyGiftCommand(int GiftId, GiftVerificationAction Action, int? PaymentPlatformId = null)
    : IRequest<GiftOperationResponse>;

public class VerifyGiftCommandHandler(
    ICurrentUserService currentUser,
    ICrewMembershipRepository membershipRepository,
    IGiftRepository giftRepository,
    ICrewPaymentPlatformRepository crewPaymentPlatformRepository,
    IMutualAidService mutualAidService,
    INotificationRepository notificationRepository,
    IUnitOfWork unitOfWork,
    ILogger<VerifyGiftCommandHandler> logger) : IRequestHandler<VerifyGiftCommand, GiftOperationResponse>
{
    public async Task<GiftOperationResponse> Handle(VerifyGiftCommand request, CancellationToken cancellationToken)
    {
        if (!currentUser.UserId.HasValue)
        {
            return new GiftOperationResponse { Success = false, Message = "Unauthorized." };
        }

        var userId = currentUser.UserId.Value;
        var membership = await membershipRepository.GetActiveMembershipAsync(userId, cancellationToken);
        if (membership is null || !membership.IsInSeason)
        {
            return new GiftOperationResponse { Success = false, Message = "You must be in an active season to verify gifts." };
        }

        var gift = await giftRepository.GetByIdWithUsersAsync(request.GiftId, cancellationToken);
        if (gift is null)
        {
            return new GiftOperationResponse { Success = false, Message = "Gift not found." };
        }

        // Same-crew members, or a party on a cross-crew emergency gift (e.g. intermediary
        // who belongs to the giver's crew while the gift is logged on the request crew).
        var isGiftParty = userId == gift.RecipientUserId
            || userId == gift.MiddlemanUserId
            || userId == gift.GiverUserId;
        if (gift.CrewId != membership.CrewId && !isGiftParty)
        {
            var inGiftCrew = await membershipRepository.IsUserInCrewAsync(
                userId,
                gift.CrewId,
                cancellationToken);
            if (!inGiftCrew)
            {
                return new GiftOperationResponse { Success = false, Message = "Gift not found." };
            }
        }

        var isSeasonLocked = GiftSeasonAccess.IsSeasonLocked(
            gift,
            membership.Crew?.CurrentSeasonStartDate,
            gift.SeasonCycle?.SeasonStartDate);
        if (!GiftSeasonAccess.CanMutateVerification(
                CrewRoleAuthorizationService.CanBypassSeasonGiftLock(membership),
                isSeasonLocked))
        {
            return new GiftOperationResponse
            {
                Success = false,
                Message = "This gift is from a past season and is locked. Only accountants and organizers can verify it."
            };
        }

        if (GiftVerificationUiHelper.IsExemptFromVerification(gift))
        {
            return new GiftOperationResponse { Success = false, Message = "Custom gifts do not require verification." };
        }

        Gift? completedChild = null;
        Gift? initiatedParent = null;

        if (gift.Type == GiftType.Initiated)
        {
            completedChild = await giftRepository.GetCompletedGiftForInitiatedAsync(gift.Id, cancellationToken);
        }
        else if (gift.Type == GiftType.Completed && gift.InitiatedGiftId.HasValue)
        {
            initiatedParent = await giftRepository.GetByIdWithUsersAsync(gift.InitiatedGiftId.Value, cancellationToken);
        }

        // Organizer/accountant confirm only applies in the gift's crew, not via cross-crew party access.
        var canRoleVerify = gift.CrewId == membership.CrewId
            && CrewRoleAuthorizationService.CanVerifyGifts(membership);
        var availableActions = GiftVerificationUiHelper.GetAvailableActions(
            gift,
            userId,
            completedChild,
            initiatedParent,
            canRoleVerify);

        var actionName = MapActionName(request.Action);
        if (!availableActions.Contains(actionName))
        {
            return new GiftOperationResponse { Success = false, Message = "This action is not available for this gift." };
        }

        switch (request.Action)
        {
            case GiftVerificationAction.ConfirmReceived:
                HandleConfirmReceived(gift, userId);
                break;
            case GiftVerificationAction.ConfirmNotReceived:
                HandleConfirmNotReceived(gift);
                break;
            case GiftVerificationAction.CompleteTransfer:
            {
                var completeResult = await HandleCompleteTransferAsync(
                    gift,
                    userId,
                    membership.CrewId,
                    request.PaymentPlatformId,
                    cancellationToken);
                if (completeResult.Success && gift.MiddlemanUserId is int completeMiddlemanId)
                {
                    await ActionRequiredNotificationResolver.ResolveGiftForIntermediaryAsync(
                        notificationRepository,
                        completeMiddlemanId,
                        gift.Id,
                        fleet: false,
                        cancellationToken);
                    await unitOfWork.SaveChangesAsync(cancellationToken);
                }

                return completeResult;
            }
            case GiftVerificationAction.CantComplete:
                if (gift.Type != GiftType.Initiated)
                {
                    return new GiftOperationResponse { Success = false, Message = "This action is only valid for middleman gifts." };
                }

                await HandleCantCompleteAsync(gift, completedChild, cancellationToken);
                break;
            default:
                return new GiftOperationResponse { Success = false, Message = "Unknown verification action." };
        }

        if (request.Action is GiftVerificationAction.ConfirmReceived
            && GiftLifetimeContribution.CountsTowardLifetimeTotal(gift))
        {
            await mutualAidService.CreditLifetimeContributionForGiftAsync(gift, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var receptionApplyFailed = false;
        if (request.Action is GiftVerificationAction.ConfirmReceived)
        {
            try
            {
                await ApplyReceptionAfterConfirmAsync(gift, cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogError(
                    ex,
                    "Post-verify reception apply failed for gift {GiftId} in crew {CrewId}",
                    gift.Id,
                    membership.CrewId);

                // Verification is already committed. Retry once, then continue so action-required
                // notifications still unlock even when reception credit lags.
                try
                {
                    await ApplyReceptionAfterConfirmAsync(gift, cancellationToken);
                }
                catch (Exception retryEx)
                {
                    receptionApplyFailed = true;
                    logger.LogError(
                        retryEx,
                        "Post-verify reception apply retry failed for gift {GiftId} in crew {CrewId}",
                        gift.Id,
                        membership.CrewId);
                }
            }
        }

        if (request.Action is GiftVerificationAction.ConfirmReceived or GiftVerificationAction.ConfirmNotReceived)
        {
            try
            {
                await mutualAidService.OnCrewContributionsChangedAsync(gift.CrewId, cancellationToken);
                if (membership.CrewId != gift.CrewId)
                {
                    await mutualAidService.OnCrewContributionsChangedAsync(membership.CrewId, cancellationToken);
                }
            }
            catch (Exception ex)
            {
                // Gift verification is already committed; do not fail the request after success.
                logger.LogError(
                    ex,
                    "Post-verify contribution refresh failed for gift {GiftId} in crew {CrewId}",
                    gift.Id,
                    gift.CrewId);
            }
        }

        await ResolveActionRequiredGiftNotificationsAsync(gift, request.Action, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var saved = await giftRepository.GetByIdWithUsersAsync(gift.Id, cancellationToken);
        var receptionApplied = saved?.ReceptionApplied == true;
        var message = request.Action is GiftVerificationAction.ConfirmReceived
            && receptionApplyFailed
            && !receptionApplied
            ? "Gift was verified, but reception credit could not be applied. Try confirming again."
            : "Gift verification updated.";
        return new GiftOperationResponse
        {
            Success = true,
            Message = message,
            Entry = saved is not null
                ? GiftMapper.MapGift(
                    saved,
                    viewerUserId: userId,
                    completedChild: completedChild,
                    initiatedParent: initiatedParent,
                    isAccountant: canRoleVerify)
                : null
        };
    }

    private async Task ResolveActionRequiredGiftNotificationsAsync(
        Gift gift,
        GiftVerificationAction action,
        CancellationToken cancellationToken)
    {
        switch (action)
        {
            case GiftVerificationAction.ConfirmReceived:
                if (gift.Type == GiftType.Initiated
                    && gift.VerificationStatus == GiftVerificationStatus.MiddlemanReceivedFunds)
                {
                    // Middleman acknowledged inbound funds; they still must complete the transfer.
                    break;
                }

                await ActionRequiredNotificationResolver.ResolveGiftForRecipientAsync(
                    notificationRepository,
                    gift.RecipientUserId,
                    gift.Id,
                    fleet: false,
                    cancellationToken);
                if (gift.InitiatedGiftId is int parentGiftId)
                {
                    await ActionRequiredNotificationResolver.ResolveGiftForRecipientAsync(
                        notificationRepository,
                        gift.RecipientUserId,
                        parentGiftId,
                        fleet: false,
                        cancellationToken);
                }
                break;

            case GiftVerificationAction.ConfirmNotReceived:
                await ActionRequiredNotificationResolver.ResolveGiftWorkflowAsync(
                    notificationRepository,
                    gift.Id,
                    gift.RecipientUserId,
                    gift.MiddlemanUserId,
                    fleet: false,
                    cancellationToken);
                if (gift.InitiatedGiftId is int failedParentId)
                {
                    await ActionRequiredNotificationResolver.ResolveGiftWorkflowAsync(
                        notificationRepository,
                        failedParentId,
                        gift.RecipientUserId,
                        gift.MiddlemanUserId,
                        fleet: false,
                        cancellationToken);
                }
                break;

            case GiftVerificationAction.CantComplete:
                if (gift.MiddlemanUserId is int intermediaryId)
                {
                    await ActionRequiredNotificationResolver.ResolveGiftForIntermediaryAsync(
                        notificationRepository,
                        intermediaryId,
                        gift.Id,
                        fleet: false,
                        cancellationToken);
                }
                break;
        }
    }

    private static void HandleConfirmReceived(Gift gift, int verifiedByUserId)
    {
        switch (gift.Type)
        {
            case GiftType.Direct:
                gift.CountsTowardContribution = true;
                gift.VerificationStatus = GiftVerificationStatus.Verified;
                gift.VerifiedByUserId = verifiedByUserId;
                break;

            case GiftType.Initiated:
                gift.CountsTowardContribution = true;
                gift.VerificationStatus = GiftVerificationStatus.MiddlemanReceivedFunds;
                break;

            case GiftType.Completed:
                gift.VerificationStatus = GiftVerificationStatus.Verified;
                gift.VerifiedByUserId = verifiedByUserId;
                break;
        }
    }

    private async Task ApplyReceptionAfterConfirmAsync(Gift gift, CancellationToken cancellationToken)
    {
        if (gift.ReceptionApplied)
        {
            return;
        }

        if (gift.Type is GiftType.Direct or GiftType.Completed)
        {
            await mutualAidService.ApplyGiftReceptionAsync(gift, cancellationToken);
        }
    }

    private static void HandleConfirmNotReceived(Gift gift)
    {
        gift.CountsTowardContribution = false;

        gift.VerificationStatus = gift.Type switch
        {
            GiftType.Direct => GiftVerificationStatus.TransferNotReceived,
            GiftType.Initiated => GiftVerificationStatus.TransferNotReceived,
            GiftType.Completed => GiftVerificationStatus.RecipientNotReceived,
            _ => gift.VerificationStatus
        };
    }

    private async Task<GiftOperationResponse> HandleCompleteTransferAsync(
        Gift initiated,
        int middlemanUserId,
        int crewId,
        int? paymentPlatformId,
        CancellationToken cancellationToken)
    {
        if (!paymentPlatformId.HasValue || paymentPlatformId.Value <= 0)
        {
            return new GiftOperationResponse { Success = false, Message = "A payment platform is required to complete this gift." };
        }

        var platformOk = await crewPaymentPlatformRepository.ExistsForCrewAsync(
                initiated.CrewId,
                paymentPlatformId.Value,
                cancellationToken)
            || await crewPaymentPlatformRepository.ExistsForCrewAsync(
                crewId,
                paymentPlatformId.Value,
                cancellationToken);
        if (!platformOk)
        {
            return new GiftOperationResponse { Success = false, Message = "Invalid payment platform." };
        }

        if (initiated.MiddlemanUser is null || initiated.RecipientUser is null)
        {
            return new GiftOperationResponse { Success = false, Message = "Pending gift not found." };
        }

        var commonPlatforms = CrewPaymentPlatformService.GetCommonPlatforms(initiated.MiddlemanUser, initiated.RecipientUser);
        if (!commonPlatforms.Any(p => p.Id == paymentPlatformId.Value))
        {
            return new GiftOperationResponse { Success = false, Message = "Selected payment platform is not shared with the recipient." };
        }

        if (await giftRepository.HasCompletedInitiatedGiftAsync(initiated.Id, cancellationToken))
        {
            return new GiftOperationResponse { Success = false, Message = "This gift has already been completed." };
        }

        var completed = new Gift
        {
            CrewId = initiated.CrewId,
            GiverUserId = initiated.GiverUserId,
            RecipientUserId = initiated.RecipientUserId,
            MiddlemanUserId = middlemanUserId,
            Type = GiftType.Completed,
            Amount = initiated.Amount,
            CrewPaymentPlatformId = paymentPlatformId.Value,
            InitiatedGiftId = initiated.Id,
            IsSurvivalThreshold = initiated.IsSurvivalThreshold,
            IsRepresentativeGift = initiated.IsRepresentativeGift,
            IsCustomGift = initiated.IsCustomGift,
            CustomGiftCategory = initiated.CustomGiftCategory,
            CountsTowardReception = true,
            CountsTowardContribution = true,
            SeasonCycleId = initiated.SeasonCycleId,
            EmergencyRequestId = initiated.EmergencyRequestId,
            MonthlySurvivalThresholdId = initiated.MonthlySurvivalThresholdId,
            VerificationStatus = GiftVerificationStatus.AwaitingRecipientVerification,
            CreatedAt = DateTime.UtcNow
        };

        await giftRepository.AddAsync(completed, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var saved = await giftRepository.GetByIdWithUsersAsync(completed.Id, cancellationToken);
        return new GiftOperationResponse
        {
            Success = true,
            Message = "Gift transfer completed. Awaiting recipient confirmation.",
            Entry = saved is not null
                ? GiftMapper.MapGift(saved, viewerUserId: middlemanUserId, initiatedParent: initiated)
                : null
        };
    }

    private async Task HandleCantCompleteAsync(
        Gift gift,
        Gift? completedChild,
        CancellationToken cancellationToken)
    {
        if (gift.Type != GiftType.Initiated)
        {
            return;
        }

        gift.VerificationStatus = GiftVerificationStatus.MiddlemanCannotComplete;
        if (!gift.ReceptionApplied && gift.MiddlemanUserId.HasValue)
        {
            await mutualAidService.ApplyGiftReceptionForUserAsync(gift, gift.MiddlemanUserId.Value, cancellationToken);
            gift.ReceptionApplied = true;
            await mutualAidService.RecordIntermediaryFailureAsync(
                gift.CrewId,
                gift.MiddlemanUserId.Value,
                cancellationToken);
        }
    }

    private static string MapActionName(GiftVerificationAction action) => action switch
    {
        GiftVerificationAction.ConfirmReceived => GiftVerificationUiHelper.ActionConfirmReceived,
        GiftVerificationAction.ConfirmNotReceived => GiftVerificationUiHelper.ActionConfirmNotReceived,
        GiftVerificationAction.CompleteTransfer => GiftVerificationUiHelper.ActionCompleteTransfer,
        GiftVerificationAction.CantComplete => GiftVerificationUiHelper.ActionCantComplete,
        _ => string.Empty
    };
}
