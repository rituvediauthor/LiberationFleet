using LiberationFleet.Server.Application.Common;
using LiberationFleet.Server.Application.Common.Interfaces;
using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Application.Features.Crewmates.Contracts;
using LiberationFleet.Server.Domain.Entities;
using MediatR;

namespace LiberationFleet.Server.Application.Features.Crewmates.Queries.SearchCrewmatesForMention;

public record SearchCrewmatesForMentionQuery(string Query, bool FleetScope = false, int Limit = 3)
    : IRequest<CrewmateMentionSearchResponse>;

public class SearchCrewmatesForMentionQueryHandler(
    ICurrentUserService currentUser,
    ICrewMembershipRepository membershipRepository,
    IFleetRepository fleetRepository,
    IUserBlockRepository blockRepository) : IRequestHandler<SearchCrewmatesForMentionQuery, CrewmateMentionSearchResponse>
{
    private const int MaxLimit = 200;

    public async Task<CrewmateMentionSearchResponse> Handle(
        SearchCrewmatesForMentionQuery request,
        CancellationToken cancellationToken)
    {
        if (!currentUser.UserId.HasValue)
        {
            return new CrewmateMentionSearchResponse { Success = false, Message = "Unauthorized." };
        }

        var query = request.Query?.Trim() ?? string.Empty;
        var viewerId = currentUser.UserId.Value;
        var membership = await membershipRepository.GetActiveMembershipAsync(viewerId, cancellationToken);
        if (membership is null)
        {
            return new CrewmateMentionSearchResponse { Success = false, Message = "You are not in a crew." };
        }

        var members = await LoadCandidateMembersAsync(membership.CrewId, request.FleetScope, cancellationToken);
        var maxResults = Math.Clamp(request.Limit, 1, MaxLimit);
        var items = new List<CrewmateMentionCandidateDto>();

        IEnumerable<CrewMembership> ranked = members
            .Where(m => m.UserId != viewerId)
            .DistinctBy(m => m.UserId);
        if (query.Length > 0)
        {
            ranked = ranked
                .Where(m =>
                {
                    var display = UserDisplay.Name(m.User);
                    return display.StartsWith(query, StringComparison.OrdinalIgnoreCase)
                        || display.Contains(query, StringComparison.OrdinalIgnoreCase);
                })
                .OrderBy(m => UserDisplay.Name(m.User).StartsWith(query, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                .ThenBy(m => UserDisplay.Name(m.User), StringComparer.OrdinalIgnoreCase);
        }
        else
        {
            ranked = ranked.OrderBy(m => UserDisplay.Name(m.User), StringComparer.OrdinalIgnoreCase);
        }

        var hiddenUserIds = await blockRepository.GetHiddenUserIdsForViewerAsync(viewerId, cancellationToken);
        foreach (var member in ranked)
        {
            if (items.Count >= maxResults)
            {
                break;
            }

            if (hiddenUserIds.Contains(member.UserId))
            {
                continue;
            }

            items.Add(new CrewmateMentionCandidateDto
            {
                UserId = member.UserId,
                Username = UserDisplay.Name(member.User)
            });
        }

        return new CrewmateMentionSearchResponse
        {
            Success = true,
            Message = "Search complete.",
            Items = items
        };
    }

    private async Task<IReadOnlyList<CrewMembership>> LoadCandidateMembersAsync(
        int crewId,
        bool fleetScope,
        CancellationToken cancellationToken)
    {
        var fleet = fleetScope ? await fleetRepository.GetFleetForCrewAsync(crewId, cancellationToken) : null;
        if (fleet is null)
        {
            return await membershipRepository.GetActiveMembersByCrewIdAsync(crewId, cancellationToken);
        }

        var members = new List<CrewMembership>();
        foreach (var fleetCrew in await fleetRepository.GetFleetCrewsAsync(fleet.Id, cancellationToken))
        {
            members.AddRange(await membershipRepository.GetActiveMembersByCrewIdAsync(fleetCrew.CrewId, cancellationToken));
        }
        return members;
    }
}