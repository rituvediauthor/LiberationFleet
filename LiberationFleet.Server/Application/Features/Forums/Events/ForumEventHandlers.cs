using LiberationFleet.Server.Application.Common;
using LiberationFleet.Server.Application.Common.Interfaces;
using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Application.Features.Engagement.Contracts;
using LiberationFleet.Server.Application.Features.Forums.Contracts;
using LiberationFleet.Server.Application.Services;
using LiberationFleet.Server.Domain.Entities;
using LiberationFleet.Server.Domain.Enums;
using MediatR;

namespace LiberationFleet.Server.Application.Features.Forums.Events;

public record GetUpcomingForumEventsQuery(bool Fleet) : IRequest<ForumListResponse>;

public record SetForumEventAttendanceCommand(int PostId, bool Attending) : IRequest<ForumEventAttendanceResponse>;

public record GetForumEventAttendeesQuery(int PostId) : IRequest<ContentLikersResponse>;

public record SetForumEventReminderCommand(int PostId, int? MinutesBefore) : IRequest<ForumEventReminderResponse>;

/// <summary>Membership check shared by the event endpoints (crew or fleet post).</summary>
internal static class ForumEventAccess
{
    public sealed record Result(ForumPost? Post, int CrewId, string? Error);

    public static async Task<Result> ResolveAsync(
        int postId,
        int userId,
        IForumRepository forumRepository,
        ICrewMembershipRepository membershipRepository,
        IFleetRepository fleetRepository,
        CancellationToken cancellationToken)
    {
        var post = await forumRepository.GetByIdAsync(postId, cancellationToken);
        if (post is null)
        {
            return new Result(null, 0, "Post not found.");
        }

        if (!post.EventStartsAt.HasValue)
        {
            return new Result(null, 0, "This post is not an event.");
        }

        if (post.CrewId.HasValue)
        {
            return await membershipRepository.IsUserInCrewAsync(userId, post.CrewId.Value, cancellationToken)
                ? new Result(post, post.CrewId.Value, null)
                : new Result(null, 0, "You are not in this crew.");
        }

        if (post.FleetId.HasValue && await fleetRepository.IsUserInFleetAsync(userId, post.FleetId.Value, cancellationToken))
        {
            var membership = await membershipRepository.GetActiveMembershipAsync(userId, cancellationToken);
            return membership is null
                ? new Result(null, 0, "You are not in a crew.")
                : new Result(post, membership.CrewId, null);
        }

        return new Result(null, 0, "You are not in this fleet.");
    }
}

public class GetUpcomingForumEventsQueryHandler(
    ICurrentUserService currentUser,
    ICrewMembershipRepository membershipRepository,
    IFleetRepository fleetRepository,
    IUserRepository userRepository,
    IForumRepository forumRepository,
    IForumEventRepository forumEventRepository,
    ICryptoRepository cryptoRepository,
    IUserBlockRepository blockRepository,
    CrewAvatarVisibilityService crewAvatarVisibility) : IRequestHandler<GetUpcomingForumEventsQuery, ForumListResponse>
{
    public async Task<ForumListResponse> Handle(GetUpcomingForumEventsQuery request, CancellationToken cancellationToken)
    {
        if (!currentUser.UserId.HasValue)
        {
            return new ForumListResponse { Success = false, Message = "Unauthorized." };
        }

        var userId = currentUser.UserId.Value;
        int? crewId = null;
        int? fleetId = null;
        if (request.Fleet)
        {
            var fleet = await fleetRepository.GetFleetForUserAsync(userId, cancellationToken);
            if (fleet is null || !await fleetRepository.IsUserInFleetAsync(userId, fleet.Id, cancellationToken))
            {
                return new ForumListResponse { Success = false, Message = "You are not in a fleet." };
            }

            fleetId = fleet.Id;
        }
        else
        {
            var membership = await membershipRepository.GetActiveMembershipAsync(userId, cancellationToken);
            if (membership is null)
            {
                return new ForumListResponse { Success = false, Message = "You are not in a crew." };
            }

            crewId = membership.CrewId;
        }

        var user = await userRepository.GetByIdWithProfileAsync(userId, cancellationToken);
        var excludeAdult = (user?.AdultContentPreference ?? AdultContentPreference.Block) == AdultContentPreference.Block;
        var hiddenUserIds = await blockRepository.GetHiddenUserIdsForViewerAsync(userId, cancellationToken);
        var posts = await forumEventRepository.GetUpcomingAsync(
            crewId,
            fleetId,
            DateTime.UtcNow,
            ForumEvents.UpcomingLimit,
            excludeAdult,
            hiddenUserIds,
            cancellationToken);

        var envelopes = await cryptoRepository.GetEnvelopesAsync(
            EncryptedContentType.ForumPost,
            posts.Select(p => p.Id.ToString()).ToList(),
            crewId: crewId,
            fleetId: fleetId,
            cancellationToken: cancellationToken);
        var envelopeById = envelopes.ToDictionary(e => e.ResourceId, StringComparer.Ordinal);

        var postIds = posts.Select(p => p.Id).ToList();
        var likeCounts = await forumRepository.GetActiveLikeCountsForPostsAsync(postIds, cancellationToken);
        var likedPostIds = await forumRepository.GetActiveLikedPostIdsByUserAsync(userId, postIds, cancellationToken);
        var commentCounts = await forumRepository.GetCommentCountsForPostsAsync(postIds, cancellationToken);
        var avatarAllowed = crewId.HasValue
            ? await crewAvatarVisibility.GetUsersAllowedToShowCrewAvatarAsync(crewId.Value, cancellationToken)
            : null;

        var items = posts.Select(post =>
        {
            envelopeById.TryGetValue(post.Id.ToString(), out var envelope);
            likeCounts.TryGetValue(post.Id, out var likeCount);
            commentCounts.TryGetValue(post.Id, out var commentCount);
            return ForumMapper.MapListItem(
                post,
                envelope,
                likeCount,
                likedPostIds.Contains(post.Id),
                commentCount,
                avatarAllowed);
        }).ToList();
        await ForumEvents.DecorateAsync(forumEventRepository, items, userId, cancellationToken);

        return new ForumListResponse { Success = true, Message = "Upcoming events loaded.", Items = items };
    }
}

public class SetForumEventAttendanceCommandHandler(
    ICurrentUserService currentUser,
    ICrewMembershipRepository membershipRepository,
    IFleetRepository fleetRepository,
    IForumRepository forumRepository,
    IForumEventRepository forumEventRepository,
    IUnitOfWork unitOfWork) : IRequestHandler<SetForumEventAttendanceCommand, ForumEventAttendanceResponse>
{
    public async Task<ForumEventAttendanceResponse> Handle(SetForumEventAttendanceCommand request, CancellationToken cancellationToken)
    {
        if (!currentUser.UserId.HasValue)
        {
            return new ForumEventAttendanceResponse { Success = false, Message = "Unauthorized." };
        }

        var userId = currentUser.UserId.Value;
        var access = await ForumEventAccess.ResolveAsync(
            request.PostId, userId, forumRepository, membershipRepository, fleetRepository, cancellationToken);
        if (access.Post is null)
        {
            return new ForumEventAttendanceResponse { Success = false, Message = access.Error ?? "Post not found." };
        }

        var existing = await forumEventRepository.GetAttendeeAsync(request.PostId, userId, cancellationToken);
        if (request.Attending && existing is null)
        {
            await forumEventRepository.AddAttendeeAsync(new ForumEventAttendee
            {
                ForumPostId = request.PostId,
                UserId = userId,
                CreatedAt = DateTime.UtcNow
            }, cancellationToken);
        }
        else if (!request.Attending && existing is not null)
        {
            forumEventRepository.RemoveAttendee(existing);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        var counts = await forumEventRepository.GetAttendeeCountsAsync([request.PostId], cancellationToken);
        counts.TryGetValue(request.PostId, out var count);

        return new ForumEventAttendanceResponse
        {
            Success = true,
            Message = request.Attending ? "You're attending." : "You're no longer attending.",
            Attending = request.Attending,
            AttendeeCount = count
        };
    }
}

public class GetForumEventAttendeesQueryHandler(
    ICurrentUserService currentUser,
    ICrewMembershipRepository membershipRepository,
    IFleetRepository fleetRepository,
    IForumRepository forumRepository,
    IForumEventRepository forumEventRepository,
    CrewAvatarVisibilityService crewAvatarVisibility) : IRequestHandler<GetForumEventAttendeesQuery, ContentLikersResponse>
{
    public async Task<ContentLikersResponse> Handle(GetForumEventAttendeesQuery request, CancellationToken cancellationToken)
    {
        if (!currentUser.UserId.HasValue)
        {
            return new ContentLikersResponse { Success = false, Message = "Unauthorized." };
        }

        var access = await ForumEventAccess.ResolveAsync(
            request.PostId, currentUser.UserId.Value, forumRepository, membershipRepository, fleetRepository, cancellationToken);
        if (access.Post is null)
        {
            return new ContentLikersResponse { Success = false, Message = access.Error ?? "Post not found." };
        }

        var attendees = await forumEventRepository.GetAttendeesAsync(request.PostId, cancellationToken);
        var avatarAllowed = await crewAvatarVisibility.GetUsersAllowedToShowCrewAvatarAsync(access.CrewId, cancellationToken);

        return new ContentLikersResponse
        {
            Success = true,
            Message = "Attendees loaded.",
            Items = attendees.Select(a => new ContentLikerDto
            {
                UserId = a.UserId,
                Username = a.Username,
                AvatarResourceId = CrewAvatarVisibilityService.Filter(a.AvatarResourceId, a.UserId, avatarAllowed)
            }).ToList()
        };
    }
}

public class SetForumEventReminderCommandHandler(
    ICurrentUserService currentUser,
    ICrewMembershipRepository membershipRepository,
    IFleetRepository fleetRepository,
    IForumRepository forumRepository,
    IForumEventRepository forumEventRepository,
    IUnitOfWork unitOfWork) : IRequestHandler<SetForumEventReminderCommand, ForumEventReminderResponse>
{
    public async Task<ForumEventReminderResponse> Handle(SetForumEventReminderCommand request, CancellationToken cancellationToken)
    {
        if (!currentUser.UserId.HasValue)
        {
            return new ForumEventReminderResponse { Success = false, Message = "Unauthorized." };
        }

        var userId = currentUser.UserId.Value;
        var access = await ForumEventAccess.ResolveAsync(
            request.PostId, userId, forumRepository, membershipRepository, fleetRepository, cancellationToken);
        if (access.Post is null)
        {
            return new ForumEventReminderResponse { Success = false, Message = access.Error ?? "Post not found." };
        }

        var existing = await forumEventRepository.GetReminderAsync(request.PostId, userId, cancellationToken);
        if (request.MinutesBefore is null)
        {
            if (existing is not null)
            {
                forumEventRepository.RemoveReminder(existing);
                await unitOfWork.SaveChangesAsync(cancellationToken);
            }

            return new ForumEventReminderResponse { Success = true, Message = "Reminder removed." };
        }

        var minutes = request.MinutesBefore.Value;
        if (minutes < 0 || minutes > ForumEvents.MaxReminderMinutes)
        {
            return new ForumEventReminderResponse { Success = false, Message = "Reminders can be set up to 30 days before the event." };
        }

        var utcNow = DateTime.UtcNow;
        var remindAt = ForumEvents.AsUtc(access.Post.EventStartsAt)!.Value.AddMinutes(-minutes);
        if (remindAt <= utcNow)
        {
            return new ForumEventReminderResponse { Success = false, Message = "That reminder time has already passed." };
        }

        if (existing is null)
        {
            await forumEventRepository.AddReminderAsync(new ForumEventReminder
            {
                ForumPostId = request.PostId,
                UserId = userId,
                MinutesBefore = minutes,
                RemindAt = remindAt,
                CreatedAt = utcNow
            }, cancellationToken);
        }
        else
        {
            existing.MinutesBefore = minutes;
            existing.RemindAt = remindAt;
            existing.SentAt = null;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new ForumEventReminderResponse { Success = true, Message = "Reminder set.", MinutesBefore = minutes };
    }
}
