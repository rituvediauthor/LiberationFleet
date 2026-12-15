using LiberationFleet.Server.Application.Features.EmergencyRequests.Contracts;
using MediatR;

namespace LiberationFleet.Server.Application.Features.EmergencyRequests.Commands.CreateEmergencyRequest;

public record CreateEmergencyRequestCommand(string Purpose, decimal AmountNeeded)
    : IRequest<EmergencyRequestOperationResponse>;

/// <summary>
/// Emergency request creation is retired. Use Sea Monsters (Battle Quarters) instead.
/// Historical requests, gifts, and season-cycle segments remain for accounting.
/// </summary>
public class CreateEmergencyRequestCommandHandler
    : IRequestHandler<CreateEmergencyRequestCommand, EmergencyRequestOperationResponse>
{
    public Task<EmergencyRequestOperationResponse> Handle(
        CreateEmergencyRequestCommand request,
        CancellationToken cancellationToken) =>
        Task.FromResult(new EmergencyRequestOperationResponse
        {
            Success = false,
            Message =
                "Emergency requests have been replaced by Sea Monsters. Report an emergency sea monster from Battle Quarters."
        });
}
