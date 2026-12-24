using FluentAssertions;
using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Application.Features.Crewmates.Contracts;
using LiberationFleet.Server.Application.Features.Fleets;
using LiberationFleet.Server.Domain.Entities;
using LiberationFleet.Server.Domain.Enums;
using LiberationFleet.Server.Tests.TestHelpers;
using Moq;

namespace LiberationFleet.Server.Tests.Application.Features.Fleets;

public class FleetKickMemberProposalTests
{
    private const int FleetId = 10;
    private const int AuthorUserId = 1;
    private const int TargetUserId = 5;

    private readonly Mock<IProposalRepository> _proposals = new(MockBehavior.Loose);
    private readonly Mock<IFleetRepository> _fleets = new(MockBehavior.Loose);
    private readonly Mock<ICrewMembershipRepository> _memberships = new(MockBehavior.Loose);
    private readonly Mock<IGiftRepository> _gifts = new(MockBehavior.Loose);

    private FleetKickCrewProposalService CreateService() =>
        new(
            _proposals.Object,
            _fleets.Object,
            new Mock<ICrewRepository>(MockBehavior.Loose).Object,
            _memberships.Object,
            _gifts.Object,
            new Mock<IUserRepository>(MockBehavior.Loose).Object,
            HandlerTestFixture.CreateContentTenureService(fleetRepository: new Mock<IFleetRepository>(MockBehavior.Loose)),
            HandlerTestFixture.CreateNotificationService(),
            HandlerTestFixture.CreateUnitOfWorkMock().Object);

    [Fact]
    public async Task TryApplyApprovedProposalAsync_MemberKick_RemovesDirectFleetMembership()
    {
        var proposal = new Proposal
        {
            Id = 42,
            FleetId = FleetId,
            Kind = ProposalKind.FleetKickMember,
            Status = ProposalStatus.Approved
        };
        var kick = new ProposalFleetKickCrew { ProposalId = 42, TargetUserId = TargetUserId };
        var membership = new FleetMembership { Id = 7, UserId = TargetUserId, FleetId = FleetId };
        _proposals.Setup(r => r.GetFleetKickCrewByProposalIdAsync(42, It.IsAny<CancellationToken>()))
            .ReturnsAsync(kick);
        _fleets.Setup(r => r.GetFleetMembershipAsync(TargetUserId, FleetId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(membership);

        await CreateService().TryApplyApprovedProposalAsync(proposal, CancellationToken.None);

        _fleets.Verify(r => r.RemoveFleetMembershipAsync(membership, It.IsAny<CancellationToken>()), Times.Once);
        _fleets.Verify(
            r => r.RemoveFleetCrewAsync(It.IsAny<FleetCrew>(), It.IsAny<CancellationToken>()),
            Times.Never);
        kick.IsApplied.Should().BeTrue();
    }

    [Fact]
    public async Task CreateMemberKickAsync_Self_Fails()
    {
        var result = await CreateService().CreateMemberKickAsync(
            FleetId, AuthorUserId, AuthorUserId, "reason", CancellationToken.None);

        result.Success.Should().BeFalse();
        _proposals.Verify(r => r.AddProposalAsync(It.IsAny<Proposal>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateMemberKickAsync_TargetWithCrew_FailsWithoutCreatingProposal()
    {
        var crew = HandlerTestFixture.CreateCrew(id: 3);
        var author = HandlerTestFixture.CreateUser(id: AuthorUserId);
        var authorMembership = HandlerTestFixture.CreateMembership(author, crew);
        authorMembership.IsOrganizer = true;
        _fleets.Setup(r => r.GetByIdAsync(FleetId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Fleet { Id = FleetId, Name = "Fleet" });
        _memberships.Setup(r => r.GetActiveMembershipAsync(AuthorUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(authorMembership);
        _gifts.Setup(r => r.GetCrewmateGiftStatsAsync(
                AuthorUserId, crew.Id, It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CrewmateGiftStatsDto());
        _fleets.Setup(r => r.IsCrewInFleetAsync(crew.Id, FleetId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _fleets.Setup(r => r.GetFleetMembershipAsync(TargetUserId, FleetId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((FleetMembership?)null);

        var result = await CreateService().CreateMemberKickAsync(
            FleetId, AuthorUserId, TargetUserId, "reason", CancellationToken.None);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("without a crew");
        _proposals.Verify(r => r.AddProposalAsync(It.IsAny<Proposal>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
