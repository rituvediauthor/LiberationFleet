using LiberationFleet.Server.Application.Features.Crewmates.Commands.ManageFriendship;
using LiberationFleet.Server.Application.Features.Reports.Commands.CreateContentReport;
using LiberationFleet.Server.Domain.Entities;
using LiberationFleet.Server.Domain.Enums;
using LiberationFleet.Server.Tests.TestHelpers;
using MediatR;
using Moq;

namespace LiberationFleet.Server.Tests.Application.Features.Crewmates.Commands;

public class BlockCrewmateCommandHandlerTests
{
    [Fact]
    public async Task Handle_FilesUserProfileReportThatAlsoBlocks()
    {
        var userRepository = HandlerTestFixture.CreateUserRepositoryMock();
        userRepository
            .Setup(r => r.GetByIdAsync(42, It.IsAny<CancellationToken>()))
            .ReturnsAsync(HandlerTestFixture.CreateUser(id: 42, username: "target"));
        var blockRepository = HandlerTestFixture.CreateUserBlockRepositoryMock();
        var sender = new Mock<ISender>(MockBehavior.Strict);
        CreateContentReportCommand? sent = null;
        sender
            .Setup(s => s.Send(It.IsAny<CreateContentReportCommand>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<CreateContentReportResponse>, CancellationToken>((c, _) => sent = (CreateContentReportCommand)c)
            .ReturnsAsync(new CreateContentReportResponse { Success = true });

        var handler = new BlockCrewmateCommandHandler(
            HandlerTestFixture.CreateCurrentUserServiceMock(1).Object,
            userRepository.Object,
            blockRepository.Object,
            sender.Object);

        var result = await handler.Handle(
            new BlockCrewmateCommand(42, ContentReportReason.Harassment, "rude"),
            CancellationToken.None);

        result.Success.Should().BeTrue();
        sent.Should().NotBeNull();
        sent!.TargetType.Should().Be(ContentReportTargetType.UserProfile);
        sent.TargetResourceId.Should().Be(42);
        sent.Reason.Should().Be(ContentReportReason.Harassment);
        sent.ReporterNote.Should().Be("rude");
        sent.AlsoBlockAuthor.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_WhenAlreadyBlocked_DoesNotFileReport()
    {
        var userRepository = HandlerTestFixture.CreateUserRepositoryMock();
        userRepository
            .Setup(r => r.GetByIdAsync(42, It.IsAny<CancellationToken>()))
            .ReturnsAsync(HandlerTestFixture.CreateUser(id: 42, username: "target"));
        var blockRepository = HandlerTestFixture.CreateUserBlockRepositoryMock();
        blockRepository
            .Setup(r => r.GetBlockAsync(1, 42, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserBlock { BlockerUserId = 1, BlockedUserId = 42 });
        var sender = new Mock<ISender>(MockBehavior.Strict);

        var handler = new BlockCrewmateCommandHandler(
            HandlerTestFixture.CreateCurrentUserServiceMock(1).Object,
            userRepository.Object,
            blockRepository.Object,
            sender.Object);

        var result = await handler.Handle(new BlockCrewmateCommand(42), CancellationToken.None);

        result.Success.Should().BeFalse();
        sender.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Handle_WhenOnlyAnonymousBlockExists_UpgradesItInsteadOfRevealingIt()
    {
        var userRepository = HandlerTestFixture.CreateUserRepositoryMock();
        userRepository
            .Setup(r => r.GetByIdAsync(42, It.IsAny<CancellationToken>()))
            .ReturnsAsync(HandlerTestFixture.CreateUser(id: 42, username: "target"));
        var anonymousBlock = new UserBlock { BlockerUserId = 1, BlockedUserId = 42, IsAnonymousSource = true };
        var blockRepository = HandlerTestFixture.CreateUserBlockRepositoryMock();
        blockRepository
            .Setup(r => r.GetBlockAsync(1, 42, It.IsAny<CancellationToken>()))
            .ReturnsAsync(anonymousBlock);
        var sender = new Mock<ISender>(MockBehavior.Strict);
        sender
            .Setup(s => s.Send(It.IsAny<CreateContentReportCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CreateContentReportResponse { Success = true });

        var handler = new BlockCrewmateCommandHandler(
            HandlerTestFixture.CreateCurrentUserServiceMock(1).Object,
            userRepository.Object,
            blockRepository.Object,
            sender.Object);

        var result = await handler.Handle(new BlockCrewmateCommand(42), CancellationToken.None);

        result.Success.Should().BeTrue();
        result.Message.Should().Be("User blocked.");
        anonymousBlock.IsAnonymousSource.Should().BeFalse();
    }
}
