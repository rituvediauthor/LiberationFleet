using LiberationFleet.Server.Application.Common;
using LiberationFleet.Server.Application.Common.Interfaces;
using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Application.Features.Crypto;
using LiberationFleet.Server.Application.Features.Gifts;
using LiberationFleet.Server.Application.Features.Gifts.Contracts;
using LiberationFleet.Server.Application.Features.SeaMonsters;
using LiberationFleet.Server.Application.Services;
using LiberationFleet.Server.Domain.Entities;
using LiberationFleet.Server.Domain.Enums;
using MediatR;
using Microsoft.Extensions.Logging;

namespace LiberationFleet.Server.Application.Features.Gifts.Queries.GetGiftDetail;

public record GetGiftDetailQuery(int GiftId) : IRequest<GiftDetailResponse>;

public class GetGiftDetailQueryHandler(
    ICurrentUserService currentUser,
    ICrewMembershipRepository membershipRepository,
    IFleetRepository fleetRepository,
    IGiftRepository giftRepository,
    ICryptoRepository cryptoRepository,
    IUserBlockRepository blockRepository,
    CrewAvatarVisibilityService crewAvatarVisibility,
    ILogger<GetGiftDetailQueryHandler> logger,
    ISeaMonsterRepository seaMonsters) : IRequestHandler<GetGiftDetailQuery, GiftDetailResponse>
{
    public async Task<GiftDetailResponse> Handle(GetGiftDetailQuery request, CancellationToken cancellationToken)
    {
        if (!currentUser.UserId.HasValue)
        {
            return new GiftDetailResponse { Success = false, Message = "Unauthorized." };
        }

        var userId = currentUser.UserId.Value;
        var membership = await membershipRepository.GetActiveMembershipAsync(userId, cancellationToken);
        if (membership is null)
        {
            return new GiftDetailResponse { Success = false, Message = "You are not in a crew." };
        }

        var gift = await giftRepository.GetByIdWithUsersAsync(request.GiftId, cancellationToken);
        if (gift is null
            || !await GiftScopeAccess.CanAccessGiftCrewAsync(
                membership.CrewId,
                gift.CrewId,
                fleetRepository,
                cancellationToken))
        {
            return new GiftDetailResponse { Success = false, Message = "Gift not found." };
        }

        var hiddenUserIdsForGift = await blockRepository.GetHiddenUserIdsForViewerAsync(userId, cancellationToken);
        if (BlockVisibility.HidesGift(hiddenUserIdsForGift, gift))
        {
            return new GiftDetailResponse { Success = false, Message = "Gift not found." };
        }

        var completedByInitiated = await giftRepository.GetCompletedGiftsByInitiatedIdsAsync(
            gift.CrewId,
            gift.Type == GiftType.Initiated ? [gift.Id] : null,
            cancellationToken);
        completedByInitiated.TryGetValue(gift.Id, out var completedChild);

        Gift? initiatedParent = null;
        if (gift.Type == GiftType.Completed && gift.InitiatedGiftId.HasValue)
        {
            initiatedParent = await giftRepository.GetByIdWithUsersAsync(gift.InitiatedGiftId.Value, cancellationToken);
        }

        var seasonStartDates = await giftRepository.GetSeasonStartDatesForGiftsAsync([gift.Id], cancellationToken);
        seasonStartDates.TryGetValue(gift.Id, out var giftSeasonStartDate);
        var currentSeasonStartDate = membership.Crew?.CurrentSeasonStartDate;
        var isHomeCrewGift = gift.CrewId == membership.CrewId;
        var isSeasonLocked = isHomeCrewGift
            && GiftSeasonAccess.IsSeasonLocked(gift, currentSeasonStartDate, giftSeasonStartDate);

        var likeCounts = await GiftLogEngagementEnrichment.LoadWithSchemaRetryAsync(
            () => giftRepository.GetActiveLikeCountsForGiftsAsync([gift.Id], cancellationToken),
            giftRepository.EnsureGiftLogSchemaAsync,
            new Dictionary<int, int>(),
            logger,
            "Gift detail like counts failed; continuing with zeros.",
            cancellationToken);
        var likedGiftIds = await GiftLogEngagementEnrichment.LoadWithSchemaRetryAsync(
            () => giftRepository.GetActiveLikedGiftIdsByUserAsync(userId, [gift.Id], cancellationToken),
            giftRepository.EnsureGiftLogSchemaAsync,
            new HashSet<int>(),
            logger,
            "Gift detail liked-by-user lookup failed; continuing with none.",
            cancellationToken);
        var commentCounts = await GiftLogEngagementEnrichment.LoadWithSchemaRetryAsync(
            () => giftRepository.GetCommentCountsForGiftsAsync([gift.Id], cancellationToken),
            giftRepository.EnsureGiftLogSchemaAsync,
            new Dictionary<int, int>(),
            logger,
            "Gift detail comment counts failed; continuing with zeros.",
            cancellationToken);
        likeCounts.TryGetValue(gift.Id, out var likeCount);
        commentCounts.TryGetValue(gift.Id, out var commentCount);

        var entry = GiftMapper.MapGift(
            gift,
            userId,
            completedChild,
            initiatedParent,
            likeCount: likeCount,
            likedByCurrentUser: likedGiftIds.Contains(gift.Id),
            commentCount: commentCount,
            isSeasonLocked: isSeasonLocked,
            isAccountant: isHomeCrewGift
                && CrewRoleAuthorizationService.CanBypassSeasonGiftLock(membership));

        var giftEnvelope = await cryptoRepository.GetEnvelopeAsync(
            EncryptedContentType.GiftLogEntry,
            gift.Id.ToString(),
            cancellationToken);
        if (giftEnvelope is not null)
        {
            entry.HasEncryptedContent = true;
            entry.EncryptedPayload = CryptoMapper.MapPayload(giftEnvelope);
            if (gift.Type is not GiftType.SeasonStarted
                and not GiftType.CycleStarted
                and not GiftType.CycleCompleted
                and not GiftType.SurvivalThresholdsRefreshed)
            {
                entry.GiverName = string.Empty;
                entry.RecipientName = string.Empty;
                entry.MiddlemanName = null;
                entry.Platform = string.Empty;
                // Keep FormatMessage as plaintext fallback; clients prefer payload.message.
            }
        }

        IReadOnlyList<GiftComment> comments;
        try
        {
            comments = await giftRepository.GetCommentsByGiftIdAsync(gift.Id, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not TaskCanceledException)
        {
            comments = Array.Empty<GiftComment>();
        }
        var visibleComments = comments.Where(c => !hiddenUserIdsForGift.Contains(c.AuthorUserId)).ToList();
        var topLevel = visibleComments.Where(c => !c.ParentCommentId.HasValue).ToList();
        var commentIds = visibleComments.Select(c => c.Id.ToString()).ToList();
        var commentEnvelopes = await cryptoRepository.GetEnvelopesAsync(
            EncryptedContentType.GiftComment,
            commentIds,
            crewId: gift.CrewId,
            cancellationToken: cancellationToken);
        var commentEnvelopeById = commentEnvelopes.ToDictionary(e => e.ResourceId, StringComparer.Ordinal);

        var topLevelIds = topLevel.Select(c => c.Id).ToList();
        var commentLikeCounts = await GiftLogEngagementEnrichment.LoadWithSchemaRetryAsync(
            () => giftRepository.GetActiveLikeCountsForGiftCommentsAsync(topLevelIds, cancellationToken),
            giftRepository.EnsureGiftLogSchemaAsync,
            new Dictionary<int, int>(),
            logger,
            "Gift detail comment like counts failed; continuing with zeros.",
            cancellationToken);
        var likedCommentIds = await GiftLogEngagementEnrichment.LoadWithSchemaRetryAsync(
            () => giftRepository.GetActiveLikedGiftCommentIdsByUserAsync(userId, topLevelIds, cancellationToken),
            giftRepository.EnsureGiftLogSchemaAsync,
            new HashSet<int>(),
            logger,
            "Gift detail comment liked-by-user lookup failed; continuing with none.",
            cancellationToken);
        var avatarAllowed = await crewAvatarVisibility.GetUsersAllowedToShowCrewAvatarAsync(gift.CrewId, cancellationToken);

        var commentDtos = topLevel.Select(comment =>
        {
            commentEnvelopeById.TryGetValue(comment.Id.ToString(), out var envelope);
            var replyCount = visibleComments.Count(c => c.ParentCommentId == comment.Id);
            commentLikeCounts.TryGetValue(comment.Id, out var commentLikeCount);
            return GiftEngagementMapper.MapComment(
                comment,
                envelope,
                replyCount,
                likeCount: commentLikeCount,
                likedByCurrentUser: likedCommentIds.Contains(comment.Id),
                crewAvatarAllowedUserIds: avatarAllowed);
        }).ToList();

        var detail = GiftEngagementMapper.MapDetail(entry, commentDtos);
        var attacks = await seaMonsters.ListAttacksForGiftAsync(request.GiftId, cancellationToken);
        await SeaMonsterEncryption.AttachToAttacksAsync(cryptoRepository, attacks, membership.CrewId, cancellationToken);
        detail.Attacks = attacks;
        return new GiftDetailResponse
        {
            Success = true,
            Message = "Gift loaded.",
            Entry = detail
        };
    }
}
