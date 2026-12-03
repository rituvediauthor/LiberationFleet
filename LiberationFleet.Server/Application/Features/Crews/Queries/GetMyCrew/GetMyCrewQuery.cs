using LiberationFleet.Server.Application.Common.Interfaces;
using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Application.Features.Crews;
using LiberationFleet.Server.Application.Features.Crews.Contracts;
using LiberationFleet.Server.Application.Features.Library;
using MediatR;

namespace LiberationFleet.Server.Application.Features.Crews.Queries.GetMyCrew;

public record GetMyCrewQuery : IRequest<CrewOperationResponse>;

public class GetMyCrewQueryHandler(
    ICurrentUserService currentUser,
    ICrewMembershipRepository membershipRepository,
    ICrewRepository crewRepository,
    IMutualAidService mutualAidService,
    IMutualAidRepository mutualAidRepository,
    LibraryPriorityTierService priorityTierService) : IRequestHandler<GetMyCrewQuery, CrewOperationResponse>
{
    public async Task<CrewOperationResponse> Handle(GetMyCrewQuery request, CancellationToken cancellationToken)
    {
        if (!currentUser.UserId.HasValue)
        {
            return new CrewOperationResponse { Success = false, Message = "Unauthorized." };
        }

        var membership = await membershipRepository.GetActiveMembershipAsync(currentUser.UserId.Value, cancellationToken);
        if (membership is null)
        {
            return new CrewOperationResponse { Success = false, Message = "You are not in a crew." };
        }

        var crew = await crewRepository.GetByIdAsync(membership.CrewId, cancellationToken);
        if (crew is null)
        {
            return new CrewOperationResponse { Success = false, Message = "Crew not found." };
        }

        var userId = currentUser.UserId.Value;
        var memberCount = await crewRepository.CountMembersAsync(crew.Id, cancellationToken);
        var monthlyGivingCapacity = await mutualAidService.GetCrewMonthlyGivingCapacityAsync(crew.Id, cancellationToken);
        var tierSnapshot = await priorityTierService.GetSnapshotForCrewAsync(crew.Id, cancellationToken);
        var scopeTierCounts = await priorityTierService.GetScopeTierCountsForViewerAsync(
            crew.Id,
            userId,
            cancellationToken);
        var homeCrewTierCounts = await priorityTierService.GetHomeCrewTierCountsForViewerAsync(
            crew.Id,
            userId,
            cancellationToken);
        var contributionStats = await mutualAidRepository.GetCrewIdCardContributionStatsAsync(crew.Id, cancellationToken);
        var emergencyAggregate = await mutualAidRepository.GetCrewEmergencyAggregateAsync(crew.Id, cancellationToken);
        var survivalThresholdRecipientCount = crew.AllowSurvivalThresholds
            ? await mutualAidRepository.CountSeasonParticipantsNeedingSurvivalAidAsync(crew.Id, cancellationToken)
            : 0;
        return new CrewOperationResponse
        {
            Success = true,
            Message = "Crew loaded.",
            Crew = CrewMapper.MapCrew(
                crew,
                memberCount,
                monthlyGivingCapacity,
                tierSnapshot.AverageScore,
                scopeTierCounts,
                homeCrewTierCounts,
                contributionStats.GivingSeasonContributions,
                contributionStats.LibraryOfThingsContributions,
                contributionStats.CrossCrewGiving,
                emergencyAggregate.MemberCount,
                emergencyAggregate.EmergencyLevelSum,
                survivalThresholdRecipientCount)
        };
    }
}
