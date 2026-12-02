using LiberationFleet.Server.Application.Common.Interfaces;
using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Application.Features.Gifts.Contracts;
using LiberationFleet.Server.Application.Features.Mentions;
using LiberationFleet.Server.Application.Features.Notifications;
using LiberationFleet.Server.Domain.Entities;
using LiberationFleet.Server.Domain.Enums;
using MediatR;

namespace LiberationFleet.Server.Application.Features.Gifts.Commands.UpdateGiftComment;

public record UpdateGiftCommentCommand(
    int GiftId,
    int CommentId,
    string Nonce,
    string Ciphertext,
    int KeyVersion,
    IReadOnlyList<int> MentionedUserIds) : IRequest<GiftEngagementOperationResponse>;

public class UpdateGiftCommentCommandHandler(
    ICurrentUserService currentUser,
    ICrewMembershipRepository membershipRepository,
    IGiftRepository giftRepository,
    ICryptoRepository cryptoRepository,
    ContentMentionService contentMentionService,
    IUnitOfWork unitOfWork) : IRequestHandler<UpdateGiftCommentCommand, GiftEngagementOperationResponse>
{
    public async Task<GiftEngagementOperationResponse> Handle(
        UpdateGiftCommentCommand request,
        CancellationToken cancellationToken)
    {
        if (!currentUser.UserId.HasValue)
        {
            return new GiftEngagementOperationResponse { Success = false, Message = "Unauthorized." };
        }

        if (string.IsNullOrWhiteSpace(request.Nonce) || string.IsNullOrWhiteSpace(request.Ciphertext))
        {
            return new GiftEngagementOperationResponse { Success = false, Message = "Encrypted comment content is required." };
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
            return new GiftEngagementOperationResponse { Success = false, Message = "Only the author can edit this comment." };
        }

        var utcNow = DateTime.UtcNow;
        await cryptoRepository.UpsertEnvelopeAsync(new EncryptedContentEnvelope
        {
            ContentType = EncryptedContentType.GiftComment,
            ResourceId = comment.Id.ToString(),
            CrewId = gift.CrewId,
            AuthorUserId = userId,
            KeyVersion = request.KeyVersion <= 0 ? 1 : request.KeyVersion,
            Nonce = request.Nonce.Trim(),
            Ciphertext = request.Ciphertext.Trim(),
            CreatedAt = utcNow,
            UpdatedAt = utcNow
        }, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        await contentMentionService.ApplyMentionsAsync(new ContentMentionContext
        {
            CrewId = gift.CrewId,
            AuthorUserId = userId,
            ContentType = MentionedContentType.GiftComment,
            ResourceId = comment.Id,
            ParentResourceId = gift.Id,
            ActionUrl = $"/app/crew/gift-log/{gift.Id}?commentId={comment.Id}",
            MentionedUserIds = MentionRequestHelper.Normalize(request.MentionedUserIds),
            IsUpdate = true,
            LocationLabel = NotificationCopy.GiftLog
        }, cancellationToken);

        return new GiftEngagementOperationResponse
        {
            Success = true,
            Message = "Comment updated.",
            CommentId = comment.Id
        };
    }
}
