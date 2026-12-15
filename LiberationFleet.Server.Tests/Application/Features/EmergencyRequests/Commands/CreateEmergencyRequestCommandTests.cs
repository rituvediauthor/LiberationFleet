using LiberationFleet.Server.Application.Features.EmergencyRequests.Commands.CreateEmergencyRequest;

namespace LiberationFleet.Server.Tests.Application.Features.EmergencyRequests.Commands;

public class CreateEmergencyRequestCommandTests
{
    [Fact]
    public async Task Handle_Rejects_InFavorOfSeaMonsters()
    {
        var handler = new CreateEmergencyRequestCommandHandler();

        var result = await handler.Handle(
            new CreateEmergencyRequestCommand("Car repair", 42.25m),
            CancellationToken.None);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("Sea Monsters");
    }
}
