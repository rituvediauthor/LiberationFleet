using LiberationFleet.Server.Application.Common.Interfaces;
using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Application.Features.Fleets.Contracts;
using MediatR;

namespace LiberationFleet.Server.Application.Features.Fleets.Commands.ProposeFleetKickMember;

public record ProposeFleetKickMemberCommand(int TargetUserId, string? Reason)
    : IRequest<FleetJoinRequestOperationResponse>;

public class ProposeFleetKickMemberCommandHandler(
    ICurrentUserService currentUser,
    ICrewMembershipRepository membershipRepository,
    IFleetRepository fleetRepository,
    FleetKickCrewProposalService kickProposalService,
    IUnitOfWork unitOfWork) : IRequestHandler<ProposeFleetKickMemberCommand, FleetJoinRequestOperationResponse>
{
    public async Task<FleetJoinRequestOperationResponse> Handle(
        ProposeFleetKickMemberCommand request,
        CancellationToken cancellationToken)
    {
        if (!currentUser.UserId.HasValue)
        {
            return new FleetJoinRequestOperationResponse { Success = false, Message = "Unauthorized." };
        }

        var membership = await membershipRepository.GetActiveMembershipAsync(currentUser.UserId.Value, cancellationToken);
        if (membership is null)
        {
            return new FleetJoinRequestOperationResponse
            {
                Success = false,
                Message = "You must be in a fleet crew to propose fleet removals."
            };
        }

        var fleet = await fleetRepository.GetFleetForCrewAsync(membership.CrewId, cancellationToken);
        if (fleet is null)
        {
            return new FleetJoinRequestOperationResponse { Success = false, Message = "Your crew is not in a fleet." };
        }

        var result = await kickProposalService.CreateMemberKickAsync(
            fleet.Id,
            currentUser.UserId.Value,
            request.TargetUserId,
            request.Reason,
            cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new FleetJoinRequestOperationResponse
        {
            Success = result.Success,
            Message = result.Message,
            ProposalId = result.ProposalId
        };
    }
}
