using LiberationFleet.Server.Application.Common;
using LiberationFleet.Server.Application.Common.Interfaces;
using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Application.Features.Crewmates;
using LiberationFleet.Server.Application.Features.Crewmates.Contracts;
using LiberationFleet.Server.Application.Services;
using MediatR;

namespace LiberationFleet.Server.Application.Features.Crewmates.Queries.GetCrewmates;

public record GetCrewmatesQuery : IRequest<CrewmateListResponse>;

public class GetCrewmatesQueryHandler(
    ICurrentUserService currentUser,
    ICrewMembershipRepository membershipRepository,
    IUserRepository userRepository,
    IFriendshipRepository friendshipRepository,
    IUserBlockRepository blockRepository,
    CrewAvatarVisibilityService crewAvatarVisibility) : IRequestHandler<GetCrewmatesQuery, CrewmateListResponse>
{
    public async Task<CrewmateListResponse> Handle(GetCrewmatesQuery request, CancellationToken cancellationToken)
    {
        if (!currentUser.UserId.HasValue)
        {
            return new CrewmateListResponse { Success = false, Message = "Unauthorized." };
        }

        var viewerId = currentUser.UserId.Value;
        var membership = await membershipRepository.GetActiveMembershipAsync(viewerId, cancellationToken);
        if (membership is null)
        {
            return new CrewmateListResponse { Success = false, Message = "You are not in a crew." };
        }

        var viewer = await userRepository.GetByIdWithProfileAsync(viewerId, cancellationToken);
        if (viewer is null)
        {
            return new CrewmateListResponse { Success = false, Message = "User not found." };
        }

        var members = await membershipRepository.GetActiveMembersByCrewIdAsync(membership.CrewId, cancellationToken);
        var avatarAllowed = await crewAvatarVisibility.GetUsersAllowedToShowCrewAvatarAsync(
            membership.CrewId,
            members,
            cancellationToken);
        var friendships = await friendshipRepository.GetForUserAsync(viewerId, cancellationToken);
        var friendshipByUserId = friendships
            .GroupBy(f => f.RequesterUserId == viewerId ? f.AddresseeUserId : f.RequesterUserId)
            .ToDictionary(g => g.Key, g => g.OrderBy(f => f.CreatedAt).First());
        var (blockedByViewer, blockingViewer) = await blockRepository.GetBlockSetsForUserAsync(viewerId, cancellationToken);

        var utcNow = DateTime.UtcNow;
        var activeCutoff = utcNow.AddMinutes(-5);
        var items = new List<CrewmateListItemDto>();
        foreach (var member in members
            .OrderByDescending(m => m.User.LastLoginAt.HasValue && m.User.LastLoginAt.Value >= activeCutoff)
            .ThenByDescending(m => m.User.LastLoginAt ?? DateTime.MinValue)
            .ThenBy(m => UserDisplay.Name(m.User), StringComparer.OrdinalIgnoreCase))
        {
            friendshipByUserId.TryGetValue(member.UserId, out var friendship);
            var viewerBlockedTarget = blockedByViewer.Contains(member.UserId);
            var targetBlockedViewer = blockingViewer.Contains(member.UserId);

            items.Add(new CrewmateListItemDto
            {
                UserId = member.UserId,
                Username = UserDisplay.Name(member.User),
                AvatarResourceId = CrewAvatarVisibilityService.Filter(
                    member.User.AvatarResourceId,
                    member.UserId,
                    avatarAllowed),
                LastLoginAt = member.User.LastLoginAt,
                IsSelf = member.UserId == viewerId,
                IsPlaceholderMember = member.IsPlaceholderMember,
                IsInSeason = member.IsInSeason,
                PlatformDisplay = CrewmateMapper.MapPlatformDisplay(viewer, member.User),
                FriendshipState = CrewmateMapper.MapFriendshipState(
                    viewerId,
                    member.UserId,
                    friendship,
                    viewerBlockedTarget,
                    targetBlockedViewer)
            });
        }

        return new CrewmateListResponse
        {
            Success = true,
            Message = "Crewmates loaded.",
            Items = items
        };
    }
}
