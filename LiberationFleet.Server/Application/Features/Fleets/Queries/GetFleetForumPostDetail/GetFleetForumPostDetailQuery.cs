using LiberationFleet.Server.Application.Common;
using LiberationFleet.Server.Application.Common.Interfaces;
using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Application.Features.Forums;
using LiberationFleet.Server.Application.Features.Forums.Contracts;
using LiberationFleet.Server.Domain.Enums;
using MediatR;

namespace LiberationFleet.Server.Application.Features.Fleets.Queries.GetFleetForumPostDetail;

public record GetFleetForumPostDetailQuery(int PostId) : IRequest<ForumDetailResponse>;

public class GetFleetForumPostDetailQueryHandler(
    ICurrentUserService currentUser,
    ICrewMembershipRepository membershipRepository,
    IFleetRepository fleetRepository,
    IUserRepository userRepository,
    IForumRepository forumRepository,
    IForumEventRepository forumEventRepository,
    ICryptoRepository cryptoRepository,
    IUserBlockRepository blockRepository) : IRequestHandler<GetFleetForumPostDetailQuery, ForumDetailResponse>
{
    public async Task<ForumDetailResponse> Handle(GetFleetForumPostDetailQuery request, CancellationToken cancellationToken)
    {
        if (!currentUser.UserId.HasValue)
        {
            return new ForumDetailResponse { Success = false, Message = "Unauthorized." };
        }

        var userId = currentUser.UserId.Value;
        var post = await forumRepository.GetByIdWithAuthorAsync(request.PostId, cancellationToken);
        if (post is null)
        {
            return new ForumDetailResponse { Success = false, Message = "Post not found." };
        }

        if (!post.FleetId.HasValue)
        {
            return new ForumDetailResponse { Success = false, Message = "Not a fleet post." };
        }

        var fleetId = post.FleetId.Value;
        if (!await fleetRepository.IsUserInFleetAsync(userId, fleetId, cancellationToken))
        {
            return new ForumDetailResponse { Success = false, Message = "You are not in this fleet." };
        }

        var membership = await membershipRepository.GetActiveMembershipAsync(userId, cancellationToken);
        if (membership is null)
        {
            return new ForumDetailResponse { Success = false, Message = "You are not in a crew." };
        }

        var user = await userRepository.GetByIdWithProfileAsync(userId, cancellationToken);
        var preference = user?.AdultContentPreference ?? AdultContentPreference.Block;
        if (AdultContentAccess.IsBlocked(preference, post.IsAdultContent))
        {
            return new ForumDetailResponse { Success = false, Message = "Post not found." };
        }

        var hiddenUserIds = await blockRepository.GetHiddenUserIdsForViewerAsync(userId, cancellationToken);
        if (hiddenUserIds.Contains(post.AuthorUserId))
        {
            return new ForumDetailResponse { Success = false, Message = "Post not found." };
        }

        var postEnvelope = await cryptoRepository.GetEnvelopeAsync(
            EncryptedContentType.ForumPost,
            post.Id.ToString(),
            cancellationToken);

        var comments = await forumRepository.GetCommentsByPostIdAsync(post.Id, cancellationToken);
        var visibleComments = comments.Where(c => !hiddenUserIds.Contains(c.AuthorUserId)).ToList();
        var topLevel = visibleComments.Where(c => !c.ParentCommentId.HasValue).ToList();
        var commentIds = visibleComments.Select(c => c.Id.ToString()).ToList();
        var commentEnvelopes = await cryptoRepository.GetEnvelopesAsync(
            EncryptedContentType.ForumComment,
            commentIds,
            fleetId: fleetId,
            cancellationToken: cancellationToken);
        var commentEnvelopeById = commentEnvelopes.ToDictionary(e => e.ResourceId, StringComparer.Ordinal);

        var topLevelIds = topLevel.Select(c => c.Id).ToList();
        var commentLikeCounts = await forumRepository.GetActiveLikeCountsForCommentsAsync(topLevelIds, cancellationToken);
        var likedCommentIds = await forumRepository.GetActiveLikedCommentIdsByUserAsync(userId, topLevelIds, cancellationToken);
        var postLikeCounts = await forumRepository.GetActiveLikeCountsForPostsAsync([post.Id], cancellationToken);
        var likedPostIds = await forumRepository.GetActiveLikedPostIdsByUserAsync(userId, [post.Id], cancellationToken);
        postLikeCounts.TryGetValue(post.Id, out var postLikeCount);

        var commentDtos = topLevel.Select(comment =>
        {
            commentEnvelopeById.TryGetValue(comment.Id.ToString(), out var envelope);
            var replyCount = visibleComments.Count(c => c.ParentCommentId == comment.Id);
            commentLikeCounts.TryGetValue(comment.Id, out var likeCount);
            return ForumMapper.MapComment(
                comment,
                envelope,
                replyCount,
                likeCount: likeCount,
                likedByCurrentUser: likedCommentIds.Contains(comment.Id));
        }).ToList();

        var detail = ForumMapper.MapDetail(
            post,
            postEnvelope,
            commentDtos,
            userId,
            postLikeCount,
            likedPostIds.Contains(post.Id),
            visibleComments.Count);
        await ForumEvents.DecorateDetailAsync(forumEventRepository, detail, userId, cancellationToken);

        return new ForumDetailResponse
        {
            Success = true,
            Message = "Post loaded.",
            Post = detail
        };
    }
}
