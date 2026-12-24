using FluentAssertions;
using LiberationFleet.Server.Application.Common.Interfaces;
using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Application.Features.Crewmates.Queries.SearchCrewmatesForMention;
using LiberationFleet.Server.Domain.Entities;
using Moq;
using Xunit;

namespace LiberationFleet.Server.Tests.Application.Features.Crewmates;

public class SearchCrewmatesForMentionQueryHandlerTests
{
    private const int ViewerId = 1;
    private const int ViewerCrewId = 10;
    private const int OtherCrewId = 20;
    private const int FleetId = 100;

    private readonly Mock<ICrewMembershipRepository> _memberships = new();
    private readonly Mock<IFleetRepository> _fleets = new();
    private readonly Mock<IUserBlockRepository> _blocks = new();

    public SearchCrewmatesForMentionQueryHandlerTests()
    {
        _memberships.Setup(r => r.GetActiveMembershipAsync(ViewerId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Member(ViewerId, ViewerCrewId, "viewer"));
        _memberships.Setup(r => r.GetActiveMembersByCrewIdAsync(ViewerCrewId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([Member(ViewerId, ViewerCrewId, "viewer"), Member(2, ViewerCrewId, "alice")]);
        _memberships.Setup(r => r.GetActiveMembersByCrewIdAsync(OtherCrewId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([Member(3, OtherCrewId, "bob"), Member(4, OtherCrewId, "blocked")]);
        _fleets.Setup(r => r.GetFleetForCrewAsync(ViewerCrewId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Fleet { Id = FleetId });
        _fleets.Setup(r => r.GetFleetCrewsAsync(FleetId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new FleetCrew { FleetId = FleetId, CrewId = ViewerCrewId },
                new FleetCrew { FleetId = FleetId, CrewId = OtherCrewId }
            ]);
        _blocks.Setup(r => r.GetHiddenUserIdsForViewerAsync(ViewerId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HashSet<int> { 4 });
    }

    [Fact]
    public async Task Handle_CrewScope_OnlyReturnsCrewmates()
    {
        var result = await CreateHandler().Handle(new SearchCrewmatesForMentionQuery("", Limit: 50), CancellationToken.None);

        result.Items.Select(i => i.Username).Should().Equal("alice");
    }

    [Fact]
    public async Task Handle_FleetScope_ReturnsMembersOfEveryFleetCrewExceptSelfAndBlocked()
    {
        var result = await CreateHandler().Handle(
            new SearchCrewmatesForMentionQuery("", FleetScope: true, Limit: 50),
            CancellationToken.None);

        result.Items.Select(i => i.Username).Should().Equal("alice", "bob");
    }

    [Fact]
    public async Task Handle_FleetScopeWithoutFleet_FallsBackToCrew()
    {
        _fleets.Setup(r => r.GetFleetForCrewAsync(ViewerCrewId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Fleet?)null);

        var result = await CreateHandler().Handle(
            new SearchCrewmatesForMentionQuery("", FleetScope: true, Limit: 50),
            CancellationToken.None);

        result.Items.Select(i => i.Username).Should().Equal("alice");
    }

    private SearchCrewmatesForMentionQueryHandler CreateHandler()
    {
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.SetupGet(c => c.UserId).Returns(ViewerId);
        return new SearchCrewmatesForMentionQueryHandler(
            currentUser.Object,
            _memberships.Object,
            _fleets.Object,
            _blocks.Object);
    }

    private static CrewMembership Member(int userId, int crewId, string username) => new()
    {
        UserId = userId,
        CrewId = crewId,
        User = new User { Id = userId, Username = username }
    };
}
