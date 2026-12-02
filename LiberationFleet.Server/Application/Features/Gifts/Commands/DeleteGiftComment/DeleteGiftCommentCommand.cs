using LiberationFleet.Server.Application.Common.Interfaces;
using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Application.Features.Gifts.Contracts;
using LiberationFleet.Server.Domain.Enums;
using MediatR;

namespace LiberationFleet.Server.Application.Features.Gifts.Commands.DeleteGiftComment;

public record DeleteGiftCommentCommand(int GiftId, int CommentId) : IRequest<GiftEngagementOperationResponse>;

public class DeleteGiftCommentCommandHandler(
    ICurrentUserService currentUser,
    ICrewMembershipRepository membershipRepository,
    IGiftRepository giftRepository,
    ICryptoRepository cryptoRepository,
    IContentMentionRepository mentionRepository,
    IUnitOfWork unitOfWork) : IRequestHandler<DeleteGiftCommentCommand, GiftEngagementOperationResponse>
{
    public async Task<GiftEngagementOperationResponse> Handle(
        DeleteGiftCommentCommand request,
        CancellationToken cancellationToken)
    {
        if (!currentUser.UserId.HasValue)
        {
            return new GiftEngagementOperationResponse { Success = false, Message = "Unauthorized." };
        }

        var userId = currentUser.UserId.Value;
        var membership = await membershipRepository.GetActiveMembershipAsync(userId, cancellationToken);
        if (membership is null)
        {
            return new GiftEngagementOperationResponse { Success = false, Message = "You are not in a crew." };
        }

        var gift = await giftRepository.GetByIdWithUsersAsync(request.GiftId, cancellationToken);
        if (gift is null || gift.CrewId != membership.CrewId)
        {
            return new GiftEngagementOperationResponse { Success = false, Message = "Gift not found." };
        }

        var comment = await giftRepository.GetCommentByIdAsync(request.CommentId, cancellationToken);
        if (comment is null || comment.GiftId != gift.Id)
        {
            return new GiftEngagementOperationResponse { Success = false, Message = "Comment not found." };
        }

        if (comment.AuthorUserId != userId)
        {
            return new GiftEngagementOperationResponse { Success = false, Message = "Only the author can delete this comment." };
        }

        var commentsToDelete = comment.ParentCommentId.HasValue
            ? new[] { comment }
            : (await giftRepository.GetCommentsByGiftIdAsync(gift.Id, cancellationToken))
                .Where(item => item.Id == comment.Id || item.ParentCommentId == comment.Id)
                .ToArray();

        foreach (var item in commentsToDelete)
        {
            item.IsDeleted = true;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        foreach (var item in commentsToDelete)
        {
            await mentionRepository.DeleteByContentAsync(
                MentionedContentType.GiftComment,
                item.Id,
                cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        await cryptoRepository.DeleteEnvelopesAsync(
            EncryptedContentType.GiftComment,
            commentsToDelete.Select(item => item.Id.ToString()).ToArray(),
            cancellationToken);

        return new GiftEngagementOperationResponse
        {
            Success = true,
            Message = comment.ParentCommentId.HasValue ? "Reply deleted." : "Comment deleted.",
            CommentId = comment.Id
        };
    }
}
