using LiberationFleet.Server.Application.Common.Interfaces;
using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Application.Features.Forums;
using LiberationFleet.Server.Application.Features.Forums.Contracts;
using LiberationFleet.Server.Application.Features.Mentions;
using LiberationFleet.Server.Domain.Entities;
using LiberationFleet.Server.Domain.Enums;
using MediatR;

namespace LiberationFleet.Server.Application.Features.Fleets.Commands.UpdateFleetForumPost;

public record UpdateFleetForumPostCommand(
    int PostId,
    string Nonce,
    string Ciphertext,
    int KeyVersion,
    IReadOnlyList<int> MentionedUserIds,
    DateTime? EventStartsAt = null) : IRequest<ForumOperationResponse>;

public class UpdateFleetForumPostCommandHandler(
    ICurrentUserService currentUser,
    IFleetRepository fleetRepository,
    IForumRepository forumRepository,
    IForumEventRepository forumEventRepository,
    ICryptoRepository cryptoRepository,
    ContentMentionService contentMentionService,
    IUnitOfWork unitOfWork) : IRequestHandler<UpdateFleetForumPostCommand, ForumOperationResponse>
{
    public async Task<ForumOperationResponse> Handle(UpdateFleetForumPostCommand request, CancellationToken cancellationToken)
    {
        if (!currentUser.UserId.HasValue)
        {
            return new ForumOperationResponse { Success = false, Message = "Unauthorized." };
        }

        var userId = currentUser.UserId.Value;
        var post = await forumRepository.GetByIdAsync(request.PostId, cancellationToken);
        if (post is null)
        {
            return new ForumOperationResponse { Success = false, Message = "Post not found." };
        }

        if (!post.FleetId.HasValue)
        {
            return new ForumOperationResponse { Success = false, Message = "Not a fleet post." };
        }

        var fleetId = post.FleetId.Value;
        if (post.AuthorUserId != userId)
        {
            return new ForumOperationResponse { Success = false, Message = "Only the author can edit this post." };
        }

        if (!await fleetRepository.IsUserInFleetAsync(userId, fleetId, cancellationToken))
        {
            return new ForumOperationResponse { Success = false, Message = "You are not in this fleet." };
        }

        var utcNow = DateTime.UtcNow;
        var eventError = ForumEvents.ValidateStart(request.EventStartsAt, post.EventStartsAt, utcNow);
        if (eventError is not null)
        {
            return new ForumOperationResponse { Success = false, Message = eventError };
        }

        post.LastActivityAt = utcNow;
        await ForumEvents.ApplyScheduleAsync(forumEventRepository, post, request.EventStartsAt, utcNow, cancellationToken);

        await cryptoRepository.UpsertEnvelopeAsync(new EncryptedContentEnvelope
        {
            ContentType = EncryptedContentType.ForumPost,
            ResourceId = post.Id.ToString(),
            FleetId = fleetId,
            AuthorUserId = userId,
            KeyVersion = request.KeyVersion <= 0 ? 1 : request.KeyVersion,
            Nonce = request.Nonce.Trim(),
            Ciphertext = request.Ciphertext.Trim(),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        }, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        await contentMentionService.ApplyMentionsAsync(new ContentMentionContext
        {
            FleetId = fleetId,
            AuthorUserId = userId,
            ContentType = MentionedContentType.ForumPost,
            ResourceId = post.Id,
            ActionUrl = $"/app/fleet/forums/{post.Id}?highlightId={post.Id}",
            MentionedUserIds = MentionRequestHelper.Normalize(request.MentionedUserIds),
            IsUpdate = true
        }, cancellationToken);

        return new ForumOperationResponse { Success = true, Message = "Post updated." };
    }
}
