using LiberationFleet.Server.Application.Common.Interfaces;
using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Application.Features.Crewmates;
using LiberationFleet.Server.Application.Features.Crewmates.Contracts;
using LiberationFleet.Server.Application.Features.Fleets.Contracts;
using LiberationFleet.Server.Application.Features.Library;
using LiberationFleet.Server.Application.Services;
using MediatR;
using LiberationFleet.Server.Application.Common;

namespace LiberationFleet.Server.Application.Features.Fleets.Queries.GetFleetCrewmateProfile;

public record GetFleetCrewmateProfileQuery(int UserId) : IRequest<FleetCrewmateProfileResponse>;

public class GetFleetCrewmateProfileQueryHandler(
    ICurrentUserService currentUser,
    ICrewMembershipRepository membershipRepository,
    IUserRepository userRepository,
    IFleetRepository fleetRepository,
    IProposalRepository proposalRepository,
    IFriendshipRepository friendshipRepository,
    IUserBlockRepository blockRepository,
    IMutualAidService mutualAidService,
    FleetAvatarVisibilityService fleetAvatarVisibility,
    LibraryPriorityTierService priorityTierService,
    ISeaMonsterRepository seaMonsters) : IRequestHandler<GetFleetCrewmateProfileQuery, FleetCrewmateProfileResponse>
{
    public async Task<FleetCrewmateProfileResponse> Handle(
        GetFleetCrewmateProfileQuery request,
        CancellationToken cancellationToken)
    {
        if (!currentUser.UserId.HasValue)
        {
            return new FleetCrewmateProfileResponse { Success = false, Message = "Unauthorized." };
        }

        var viewerId = currentUser.UserId.Value;
        var fleet = await fleetRepository.GetFleetForUserAsync(viewerId, cancellationToken);
        if (fleet is null)
        {
            return new FleetCrewmateProfileResponse { Success = false, Message = "You are not in a fleet." };
        }

        if (!await fleetRepository.IsUserInFleetAsync(request.UserId, fleet.Id, cancellationToken))
        {
            return new FleetCrewmateProfileResponse { Success = false, Message = "Crewmate not found in your fleet." };
        }

        if (await blockRepository.IsBlockedAsync(viewerId, request.UserId, cancellationToken)
            || await blockRepository.IsBlockedAsync(request.UserId, viewerId, cancellationToken))
        {
            return new FleetCrewmateProfileResponse { Success = false, Message = "You cannot view this profile." };
        }

        var target = await userRepository.GetByIdWithProfileAsync(request.UserId, cancellationToken);
        if (target is null)
        {
            return new FleetCrewmateProfileResponse { Success = false, Message = "Crewmate not found." };
        }

        var targetMembership = await membershipRepository.GetActiveMembershipAsync(request.UserId, cancellationToken);
        string? avatarResourceId = null;
        int priorityScore = 0;
        int libraryPriorityTier = 1;
        decimal libraryPriorityAverage = 0m;
        int? homeCrewId = null;

        if (targetMembership is not null)
        {
            homeCrewId = targetMembership.CrewId;
            if (await fleetAvatarVisibility.CanShowAvatarAsync(fleet, targetMembership, cancellationToken))
            {
                avatarResourceId = target.AvatarResourceId;
            }

            var lotScore = await mutualAidService.GetPriorityScoreForUserAsync(
                request.UserId,
                targetMembership.CrewId,
                cancellationToken,
                assumeInNeedNonOrganizerForLot: true);
            priorityScore = (int)Math.Round(lotScore, MidpointRounding.AwayFromZero);

            var tierSummary = await priorityTierService.GetSummaryForUserAsync(
                request.UserId,
                targetMembership.CrewId,
                cancellationToken);
            libraryPriorityTier = tierSummary.ViewerTier;
            libraryPriorityAverage = tierSummary.AverageScore;
        }

        var wealth = await seaMonsters.WealthForUserAsync(request.UserId, cancellationToken);
        var friendship = await friendshipRepository.GetBetweenUsersAsync(viewerId, request.UserId, cancellationToken);
        var friendshipState = CrewmateMapper.MapFriendshipState(
            viewerId,
            request.UserId,
            friendship,
            viewerBlockedTarget: false,
            targetBlockedViewer: false);

        var isSelf = viewerId == request.UserId;
        var isNoCrewMember = targetMembership is null;
        var canProposeFleetKick = false;
        int? pendingFleetKickProposalId = null;
        if (isNoCrewMember && !isSelf)
        {
            var viewerMembership = await membershipRepository.GetActiveMembershipAsync(viewerId, cancellationToken);
            canProposeFleetKick = viewerMembership is not null
                && await fleetRepository.IsCrewInFleetAsync(viewerMembership.CrewId, fleet.Id, cancellationToken);
            var pendingKick = await proposalRepository.GetPendingFleetKickMemberAsync(
                fleet.Id,
                request.UserId,
                cancellationToken);
            pendingFleetKickProposalId = pendingKick?.ProposalId;
        }

        return new FleetCrewmateProfileResponse
        {
            Success = true,
            Message = "Fleet crewmate profile loaded.",
            Profile = new FleetCrewmateProfileDto
            {
                UserId = target.Id,
                Username = UserDisplay.Name(target),
                AvatarResourceId = avatarResourceId,
                PaymentPlatforms = CrewmateMapper.MapPaymentPlatforms(target),
                PriorityScore = priorityScore,
                LibraryPriorityTier = libraryPriorityTier,
                LibraryPriorityAverage = libraryPriorityAverage,
                FriendshipState = friendshipState,
                CanSocialInteract = true,
                IsSelf = isSelf,
                HomeCrewId = homeCrewId,
                HomeCrewName = targetMembership?.Crew?.Name,
                MonsterCount = wealth.MonsterCount,
                VanquishedMonsterCount = wealth.VanquishedMonsterCount,
                CaptiveWealth = wealth.CaptiveWealth,
                IsNoCrewMember = isNoCrewMember,
                CanProposeFleetKick = canProposeFleetKick,
                PendingFleetKickProposalId = pendingFleetKickProposalId
            }
        };
    }
}
