using System.Text.Json;
using LiberationFleet.Server.Application.Common;
using LiberationFleet.Server.Application.Common.Interfaces;
using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Application.Features.Crewmates;
using LiberationFleet.Server.Application.Features.Crewmates.Contracts;
using LiberationFleet.Server.Application.Features.Friends;
using LiberationFleet.Server.Application.Features.Notifications;
using LiberationFleet.Server.Application.Features.Notifications.Contracts;
using LiberationFleet.Server.Application.Features.Reports.Commands.CreateContentReport;
using LiberationFleet.Server.Domain.Entities;
using LiberationFleet.Server.Domain.Enums;
using MediatR;

namespace LiberationFleet.Server.Application.Features.Crewmates.Commands.ManageFriendship;

/// <summary>
/// Friendship is global (not scoped to a crew or fleet). These commands operate on the user-to-user friendship graph.
/// </summary>
public record RequestFriendshipCommand(int TargetUserId) : IRequest<CrewmateOperationResponse>;
public record CancelFriendshipRequestCommand(int TargetUserId) : IRequest<CrewmateOperationResponse>;
public record AcceptFriendshipCommand(int TargetUserId) : IRequest<CrewmateOperationResponse>;
public record RejectFriendshipCommand(int TargetUserId) : IRequest<CrewmateOperationResponse>;
public record UnfriendCommand(int TargetUserId) : IRequest<CrewmateOperationResponse>;
public record BlockCrewmateCommand(
    int TargetUserId,
    ContentReportReason Reason = ContentReportReason.Other,
    string? Note = null) : IRequest<CrewmateOperationResponse>;
public record UnblockCrewmateCommand(int TargetUserId) : IRequest<CrewmateOperationResponse>;
public record RemoveBlockByIdCommand(int BlockId) : IRequest<CrewmateOperationResponse>;

public class RequestFriendshipCommandHandler(
    ICurrentUserService currentUser,
    IUserRepository userRepository,
    IFriendshipRepository friendshipRepository,
    IUserBlockRepository blockRepository,
    NotificationService notificationService,
    IUnitOfWork unitOfWork) : IRequestHandler<RequestFriendshipCommand, CrewmateOperationResponse>
{
    public async Task<CrewmateOperationResponse> Handle(RequestFriendshipCommand request, CancellationToken cancellationToken)
    {
        var access = await FriendAccessHelper.ValidateSocialTargetAsync(
            currentUser,
            userRepository,
            blockRepository,
            request.TargetUserId,
            cancellationToken);
        if (!access.Success)
        {
            return ManageFriendshipAccessMapping.Fail(access);
        }

        var existing = await friendshipRepository.GetBetweenUsersAsync(access.ViewerId, request.TargetUserId, cancellationToken);
        if (existing is not null)
        {
            return new CrewmateOperationResponse
            {
                Success = false,
                Message = existing.Status == FriendshipStatus.Accepted
                    ? "You are already friends."
                    : "A friendship request already exists.",
                FriendshipState = CrewmateMapper.MapFriendshipState(
                    access.ViewerId,
                    request.TargetUserId,
                    existing,
                    false,
                    false)
            };
        }

        var friendship = new Friendship
        {
            RequesterUserId = access.ViewerId,
            AddresseeUserId = request.TargetUserId,
            Status = FriendshipStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };
        Friendship.SetPairIds(friendship);

        await friendshipRepository.AddAsync(friendship, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var requester = await userRepository.GetByIdWithProfileAsync(access.ViewerId, cancellationToken);
        var requesterName = UserDisplay.Name(requester);
        await notificationService.NotifyUserAsync(new CreateNotificationRequest
        {
            UserId = request.TargetUserId,
            Kind = NotificationKind.FriendRequest,
            Title = NotificationCopy.SentFriendRequest(requesterName),
            Body = $"{requesterName} wants to be friends.",
            ActionUrl = "/app/friends/requests",
            ActorUserId = access.ViewerId,
            RequiresAction = true
        }, cancellationToken);

        return new CrewmateOperationResponse
        {
            Success = true,
            Message = "Friendship request sent.",
            FriendshipState = CrewmateFriendshipStateDto.RequestSent
        };
    }
}

public class CancelFriendshipRequestCommandHandler(
    ICurrentUserService currentUser,
    IUserRepository userRepository,
    IFriendshipRepository friendshipRepository,
    IUserBlockRepository blockRepository,
    INotificationRepository notificationRepository,
    NotificationService notificationService,
    IUnitOfWork unitOfWork) : IRequestHandler<CancelFriendshipRequestCommand, CrewmateOperationResponse>
{
    public async Task<CrewmateOperationResponse> Handle(CancelFriendshipRequestCommand request, CancellationToken cancellationToken)
    {
        var access = await FriendAccessHelper.ValidateSocialTargetAsync(
            currentUser,
            userRepository,
            blockRepository,
            request.TargetUserId,
            cancellationToken);
        if (!access.Success)
        {
            return ManageFriendshipAccessMapping.Fail(access);
        }

        var friendship = await friendshipRepository.GetBetweenUsersAsync(access.ViewerId, request.TargetUserId, cancellationToken);
        if (friendship is null
            || friendship.Status != FriendshipStatus.Pending
            || friendship.RequesterUserId != access.ViewerId)
        {
            return new CrewmateOperationResponse
            {
                Success = false,
                Message = "No pending request to cancel.",
                FriendshipState = CrewmateFriendshipStateDto.None
            };
        }

        friendshipRepository.Remove(friendship);
        await ManageFriendshipNotificationHelper.MarkFriendRequestNotificationsReadAsync(
            notificationRepository,
            notificationService,
            access.ViewerId,
            request.TargetUserId,
            cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new CrewmateOperationResponse
        {
            Success = true,
            Message = "Friendship request cancelled.",
            FriendshipState = CrewmateFriendshipStateDto.None
        };
    }
}

public class AcceptFriendshipCommandHandler(
    ICurrentUserService currentUser,
    IUserRepository userRepository,
    IFriendshipRepository friendshipRepository,
    IUserBlockRepository blockRepository,
    NotificationService notificationService,
    IUnitOfWork unitOfWork) : IRequestHandler<AcceptFriendshipCommand, CrewmateOperationResponse>
{
    public async Task<CrewmateOperationResponse> Handle(AcceptFriendshipCommand request, CancellationToken cancellationToken)
    {
        var access = await FriendAccessHelper.ValidateSocialTargetAsync(
            currentUser,
            userRepository,
            blockRepository,
            request.TargetUserId,
            cancellationToken);
        if (!access.Success)
        {
            return ManageFriendshipAccessMapping.Fail(access);
        }

        var friendship = await friendshipRepository.GetBetweenUsersAsync(access.ViewerId, request.TargetUserId, cancellationToken);
        if (friendship is null
            || friendship.Status != FriendshipStatus.Pending
            || friendship.AddresseeUserId != access.ViewerId)
        {
            return new CrewmateOperationResponse
            {
                Success = false,
                Message = "No pending request to accept.",
                FriendshipState = CrewmateFriendshipStateDto.None
            };
        }

        friendship.Status = FriendshipStatus.Accepted;
        friendship.RespondedAt = DateTime.UtcNow;
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var accepter = await userRepository.GetByIdWithProfileAsync(access.ViewerId, cancellationToken);
        var accepterName = UserDisplay.Name(accepter);
        await notificationService.NotifyUserAsync(new CreateNotificationRequest
        {
            UserId = request.TargetUserId,
            Kind = NotificationKind.FriendRequestAccepted,
            Title = NotificationCopy.AcceptedFriendRequest(accepterName),
            Body = $"{accepterName} accepted your friend request.",
            ActionUrl = "/app/friends",
            ActorUserId = access.ViewerId
        }, cancellationToken);

        return new CrewmateOperationResponse
        {
            Success = true,
            Message = "Friendship accepted.",
            FriendshipState = CrewmateFriendshipStateDto.Friends
        };
    }
}

public class RejectFriendshipCommandHandler(
    ICurrentUserService currentUser,
    IUserRepository userRepository,
    IFriendshipRepository friendshipRepository,
    IUserBlockRepository blockRepository,
    INotificationRepository notificationRepository,
    NotificationService notificationService,
    IUnitOfWork unitOfWork) : IRequestHandler<RejectFriendshipCommand, CrewmateOperationResponse>
{
    public async Task<CrewmateOperationResponse> Handle(RejectFriendshipCommand request, CancellationToken cancellationToken)
    {
        var access = await FriendAccessHelper.ValidateSocialTargetAsync(
            currentUser,
            userRepository,
            blockRepository,
            request.TargetUserId,
            cancellationToken);
        if (!access.Success)
        {
            return ManageFriendshipAccessMapping.Fail(access);
        }

        var friendship = await friendshipRepository.GetBetweenUsersAsync(access.ViewerId, request.TargetUserId, cancellationToken);
        if (friendship is null
            || friendship.Status != FriendshipStatus.Pending
            || friendship.AddresseeUserId != access.ViewerId)
        {
            return new CrewmateOperationResponse
            {
                Success = false,
                Message = "No pending request to reject.",
                FriendshipState = CrewmateFriendshipStateDto.None
            };
        }

        friendshipRepository.Remove(friendship);
        await ManageFriendshipNotificationHelper.MarkFriendRequestNotificationsReadAsync(
            notificationRepository,
            notificationService,
            access.ViewerId,
            request.TargetUserId,
            cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new CrewmateOperationResponse
        {
            Success = true,
            Message = "Friendship request rejected.",
            FriendshipState = CrewmateFriendshipStateDto.None
        };
    }
}

public class UnfriendCommandHandler(
    ICurrentUserService currentUser,
    IUserRepository userRepository,
    IFriendshipRepository friendshipRepository,
    IUserBlockRepository blockRepository,
    IUnitOfWork unitOfWork) : IRequestHandler<UnfriendCommand, CrewmateOperationResponse>
{
    public async Task<CrewmateOperationResponse> Handle(UnfriendCommand request, CancellationToken cancellationToken)
    {
        var access = await FriendAccessHelper.ValidateSocialTargetAsync(
            currentUser,
            userRepository,
            blockRepository,
            request.TargetUserId,
            cancellationToken);
        if (!access.Success)
        {
            return ManageFriendshipAccessMapping.Fail(access);
        }

        var friendship = await friendshipRepository.GetBetweenUsersAsync(access.ViewerId, request.TargetUserId, cancellationToken);
        if (friendship is null || friendship.Status != FriendshipStatus.Accepted)
        {
            return new CrewmateOperationResponse
            {
                Success = false,
                Message = "You are not friends with this user.",
                FriendshipState = CrewmateFriendshipStateDto.None
            };
        }

        friendshipRepository.Remove(friendship);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new CrewmateOperationResponse
        {
            Success = true,
            Message = "Unfriended.",
            FriendshipState = CrewmateFriendshipStateDto.None
        };
    }
}

/// <summary>
/// Every block also files a platform report (App Store 1.2: blocking must notify the developer).
/// </summary>
public class BlockCrewmateCommandHandler(
    ICurrentUserService currentUser,
    IUserRepository userRepository,
    IUserBlockRepository blockRepository,
    ISender sender) : IRequestHandler<BlockCrewmateCommand, CrewmateOperationResponse>
{
    public async Task<CrewmateOperationResponse> Handle(BlockCrewmateCommand request, CancellationToken cancellationToken)
    {
        var access = await FriendAccessHelper.ValidateSocialTargetAsync(
            currentUser,
            userRepository,
            blockRepository,
            request.TargetUserId,
            cancellationToken,
            allowBlocked: true);
        if (!access.Success)
        {
            return ManageFriendshipAccessMapping.Fail(access);
        }

        var existingBlock = await blockRepository.GetBlockAsync(access.ViewerId, request.TargetUserId, cancellationToken);
        if (existingBlock is { IsAnonymousSource: false })
        {
            return new CrewmateOperationResponse
            {
                Success = false,
                Message = "User is already blocked.",
                FriendshipState = CrewmateFriendshipStateDto.Blocked
            };
        }

        // Saying "already blocked" here would reveal who wrote the anonymous content; upgrade it to a named block instead.
        if (existingBlock is not null)
        {
            existingBlock.IsAnonymousSource = false;
        }

        var reason = Enum.IsDefined(request.Reason) ? request.Reason : ContentReportReason.Other;
        var evidence = JsonSerializer.Serialize(new
        {
            source = "block",
            blockedUserId = request.TargetUserId,
            reportedAtClient = DateTime.UtcNow.ToString("O")
        });
        var report = await sender.Send(new CreateContentReportCommand(
            reason,
            ContentReportTargetType.UserProfile,
            TargetResourceId: request.TargetUserId,
            TargetParentId: null,
            CrewId: null,
            FleetId: null,
            ReporterNote: request.Note,
            EvidencePlaintextJson: evidence,
            AlsoBlockAuthor: true), cancellationToken);
        if (!report.Success)
        {
            return new CrewmateOperationResponse { Success = false, Message = report.Message };
        }

        return new CrewmateOperationResponse
        {
            Success = true,
            Message = "User blocked.",
            FriendshipState = CrewmateFriendshipStateDto.Blocked
        };
    }
}

public class UnblockCrewmateCommandHandler(
    ICurrentUserService currentUser,
    IUserBlockRepository blockRepository,
    IUnitOfWork unitOfWork) : IRequestHandler<UnblockCrewmateCommand, CrewmateOperationResponse>
{
    public async Task<CrewmateOperationResponse> Handle(UnblockCrewmateCommand request, CancellationToken cancellationToken)
    {
        if (!currentUser.UserId.HasValue)
        {
            return new CrewmateOperationResponse { Success = false, Message = "Unauthorized." };
        }

        var viewerId = currentUser.UserId.Value;
        if (viewerId == request.TargetUserId)
        {
            return new CrewmateOperationResponse { Success = false, Message = "You cannot perform this action on yourself." };
        }

        var removed = await blockRepository.RemoveAsync(viewerId, request.TargetUserId, cancellationToken);
        if (!removed)
        {
            return new CrewmateOperationResponse
            {
                Success = false,
                Message = "This user is not blocked.",
                FriendshipState = CrewmateFriendshipStateDto.None
            };
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new CrewmateOperationResponse
        {
            Success = true,
            Message = "User unblocked.",
            FriendshipState = CrewmateFriendshipStateDto.None
        };
    }
}

public class RemoveBlockByIdCommandHandler(
    ICurrentUserService currentUser,
    IUserBlockRepository blockRepository,
    IUnitOfWork unitOfWork) : IRequestHandler<RemoveBlockByIdCommand, CrewmateOperationResponse>
{
    public async Task<CrewmateOperationResponse> Handle(RemoveBlockByIdCommand request, CancellationToken cancellationToken)
    {
        if (!currentUser.UserId.HasValue)
        {
            return new CrewmateOperationResponse { Success = false, Message = "Unauthorized." };
        }

        if (!await blockRepository.RemoveByIdAsync(currentUser.UserId.Value, request.BlockId, cancellationToken))
        {
            return new CrewmateOperationResponse { Success = false, Message = "Block not found." };
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new CrewmateOperationResponse
        {
            Success = true,
            Message = "User unblocked.",
            FriendshipState = CrewmateFriendshipStateDto.None
        };
    }
}

file static class ManageFriendshipAccessMapping
{
    public static CrewmateOperationResponse Fail(FriendAccessResult access) =>
        new() { Success = false, Message = access.Message };
}

file static class ManageFriendshipNotificationHelper
{
    public static async Task MarkFriendRequestNotificationsReadAsync(
        INotificationRepository notificationRepository,
        NotificationService notificationService,
        int userA,
        int userB,
        CancellationToken cancellationToken)
    {
        await notificationRepository.MarkReadByKindAsync(
            userA,
            NotificationKind.FriendRequest,
            actorUserId: userB,
            cancellationToken);
        await notificationRepository.MarkReadByKindAsync(
            userB,
            NotificationKind.FriendRequest,
            actorUserId: userA,
            cancellationToken);

        await notificationService.PushBadgeSummaryAndGetAsync(userA, cancellationToken);
        await notificationService.PushBadgeSummaryAndGetAsync(userB, cancellationToken);
    }
}
