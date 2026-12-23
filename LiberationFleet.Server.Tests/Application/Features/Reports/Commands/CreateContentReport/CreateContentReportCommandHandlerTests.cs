using LiberationFleet.Server.Application.Common.Interfaces;
using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Application.Features.Reports.Commands.CreateContentReport;
using LiberationFleet.Server.Application.Services;
using LiberationFleet.Server.Domain.Entities;
using LiberationFleet.Server.Domain.Enums;
using LiberationFleet.Server.Tests.TestHelpers;
using Microsoft.Extensions.Options;
using Moq;

namespace LiberationFleet.Server.Tests.Application.Features.Reports.Commands.CreateContentReport;

public class CreateContentReportCommandHandlerTests
{
    [Fact]
    public async Task Handle_WhenUnauthorized_ReturnsFailure()
    {
        var handler = CreateHandler(userId: null);

        var result = await handler.Handle(ValidHarassmentCommand(), CancellationToken.None);

        result.Success.Should().BeFalse();
        result.Message.Should().Be("Unauthorized.");
    }

    [Fact]
    public async Task Handle_WhenEvidenceMissing_ReturnsFailure()
    {
        var handler = CreateHandler(userId: 1);

        var result = await handler.Handle(ValidHarassmentCommand() with { EvidencePlaintextJson = " " }, CancellationToken.None);

        result.Success.Should().BeFalse();
        result.Message.Should().Be("Report evidence is required.");
    }

    [Fact]
    public async Task Handle_WhenEvidenceIsNotJson_ReturnsFailure()
    {
        var handler = CreateHandler(userId: 1);

        var result = await handler.Handle(ValidHarassmentCommand() with { EvidencePlaintextJson = "not-json" }, CancellationToken.None);

        result.Success.Should().BeFalse();
        result.Message.Should().Be("Report evidence must be valid JSON.");
    }

    [Fact]
    public async Task Handle_WhenHarassment_ReceivesReportWithoutFreezingAuthor()
    {
        var userRepository = HandlerTestFixture.CreateUserRepositoryMock();
        var reportRepository = CreateReportRepositoryMock();
        var unitOfWork = HandlerTestFixture.CreateUnitOfWorkMock();
        var author = HandlerTestFixture.CreateUser(id: 99, username: "author");

        userRepository
            .Setup(r => r.GetByIdWithProfileAsync(99, It.IsAny<CancellationToken>()))
            .ReturnsAsync(author);

        var handler = CreateHandler(
            userId: 1,
            reportRepository: reportRepository,
            userRepository: userRepository,
            unitOfWork: unitOfWork);

        var result = await handler.Handle(ValidHarassmentCommand(), CancellationToken.None);

        result.Success.Should().BeTrue();
        result.Status.Should().Be(ContentReportStatus.Received);
        author.IsActive.Should().BeTrue();
        reportRepository.Verify(r => r.SoftDeleteTargetAsync(
            It.IsAny<ContentReportTargetType>(),
            It.IsAny<int>(),
            It.IsAny<int?>(),
            It.IsAny<CancellationToken>()), Times.Never);
        unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenCsam_QueuesForNcmecQuarantinesAndFreezesAuthor()
    {
        var userRepository = HandlerTestFixture.CreateUserRepositoryMock();
        var reportRepository = CreateReportRepositoryMock();
        var unitOfWork = HandlerTestFixture.CreateUnitOfWorkMock();
        var author = HandlerTestFixture.CreateUser(id: 99, username: "author");

        userRepository
            .Setup(r => r.GetByIdWithProfileAsync(99, It.IsAny<CancellationToken>()))
            .ReturnsAsync(author);
        userRepository
            .Setup(r => r.UpdateAsync(author, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        reportRepository
            .Setup(r => r.SoftDeleteTargetAsync(
                ContentReportTargetType.ChatMessage,
                55,
                null,
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var handler = CreateHandler(
            userId: 1,
            reportRepository: reportRepository,
            userRepository: userRepository,
            unitOfWork: unitOfWork);

        var result = await handler.Handle(new CreateContentReportCommand(
            ContentReportReason.ChildSexualExploitation,
            ContentReportTargetType.ChatMessage,
            TargetResourceId: 55,
            TargetParentId: null,
            CrewId: 10,
            FleetId: null,
            ReporterNote: "illegal",
            EvidencePlaintextJson: """{"text":"evidence"}""",
            AlsoBlockAuthor: false), CancellationToken.None);

        result.Success.Should().BeTrue();
        result.Status.Should().Be(ContentReportStatus.QueuedForNcmec);
        author.IsActive.Should().BeFalse();
        reportRepository.Verify(r => r.SoftDeleteTargetAsync(
            ContentReportTargetType.ChatMessage,
            55,
            null,
            It.IsAny<CancellationToken>()), Times.Once);
        userRepository.Verify(r => r.UpdateAsync(author, It.IsAny<CancellationToken>()), Times.Once);
        unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenNcii_QuarantinesWithoutFreezingAuthor()
    {
        var userRepository = HandlerTestFixture.CreateUserRepositoryMock();
        var reportRepository = CreateReportRepositoryMock();
        var unitOfWork = HandlerTestFixture.CreateUnitOfWorkMock();
        var author = HandlerTestFixture.CreateUser(id: 99, username: "author");

        reportRepository
            .Setup(r => r.SoftDeleteTargetAsync(
                ContentReportTargetType.ChatMessage,
                55,
                null,
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var handler = CreateHandler(
            userId: 1,
            reportRepository: reportRepository,
            userRepository: userRepository,
            unitOfWork: unitOfWork);

        var result = await handler.Handle(new CreateContentReportCommand(
            ContentReportReason.NonConsensualIntimateImage,
            ContentReportTargetType.ChatMessage,
            TargetResourceId: 55,
            TargetParentId: null,
            CrewId: 10,
            FleetId: null,
            ReporterNote: null,
            EvidencePlaintextJson: """{"text":"evidence"}""",
            AlsoBlockAuthor: false), CancellationToken.None);

        result.Success.Should().BeTrue();
        result.Status.Should().Be(ContentReportStatus.Received);
        author.IsActive.Should().BeTrue();
        reportRepository.Verify(r => r.SoftDeleteTargetAsync(
            ContentReportTargetType.ChatMessage,
            55,
            null,
            It.IsAny<CancellationToken>()), Times.Once);
        userRepository.Verify(r => r.UpdateAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenCsam_FreezesTheStoredAuthorNotAnyClientChosenAccount()
    {
        var userRepository = HandlerTestFixture.CreateUserRepositoryMock();
        var reportRepository = CreateReportRepositoryMock(new ReportTargetAuthor(77, IsAnonymous: false));
        var realAuthor = HandlerTestFixture.CreateUser(id: 77, username: "real-author");
        userRepository
            .Setup(r => r.GetByIdWithProfileAsync(77, It.IsAny<CancellationToken>()))
            .ReturnsAsync(realAuthor);
        userRepository
            .Setup(r => r.UpdateAsync(realAuthor, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        reportRepository
            .Setup(r => r.SoftDeleteTargetAsync(ContentReportTargetType.ChatMessage, 55, null, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        ContentReport? saved = null;
        reportRepository
            .Setup(r => r.AddAsync(It.IsAny<ContentReport>(), It.IsAny<CancellationToken>()))
            .Callback<ContentReport, CancellationToken>((r, _) => saved = r)
            .Returns(Task.CompletedTask);

        var handler = CreateHandler(userId: 1, reportRepository: reportRepository, userRepository: userRepository);

        var result = await handler.Handle(
            ValidHarassmentCommand() with { Reason = ContentReportReason.ChildSexualExploitation },
            CancellationToken.None);

        result.Success.Should().BeTrue();
        realAuthor.IsActive.Should().BeFalse();
        saved!.TargetAuthorUserId.Should().Be(77);
        userRepository.Verify(r => r.GetByIdWithProfileAsync(It.Is<int>(id => id != 77), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenTargetMissing_DoesNotFreezeOrBlockAnyone()
    {
        var userRepository = HandlerTestFixture.CreateUserRepositoryMock();
        var reportRepository = CreateReportRepositoryMock();
        reportRepository
            .Setup(r => r.GetTargetAuthorAsync(ContentReportTargetType.ChatMessage, 55, It.IsAny<CancellationToken>()))
            .ReturnsAsync((ReportTargetAuthor?)null);
        reportRepository
            .Setup(r => r.SoftDeleteTargetAsync(ContentReportTargetType.ChatMessage, 55, null, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var blocks = new Mock<IUserBlockRepository>(MockBehavior.Strict);

        var handler = CreateHandler(userId: 1, reportRepository: reportRepository, userRepository: userRepository, blocks: blocks);

        var result = await handler.Handle(
            ValidHarassmentCommand() with { Reason = ContentReportReason.ChildSexualExploitation, AlsoBlockAuthor = true },
            CancellationToken.None);

        result.Success.Should().BeTrue();
        result.AuthorBlocked.Should().BeFalse();
        userRepository.Verify(r => r.UpdateAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()), Times.Never);
        blocks.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Handle_WhenAnonymousAuthorBlocked_StoresMaskedBlockWithoutRevealingAuthor()
    {
        var reportRepository = CreateReportRepositoryMock(new ReportTargetAuthor(99, IsAnonymous: true));
        var blocks = new Mock<IUserBlockRepository>(MockBehavior.Strict);
        blocks.Setup(b => b.GetBlockAsync(1, 99, It.IsAny<CancellationToken>())).ReturnsAsync((UserBlock?)null);
        UserBlock? added = null;
        blocks.Setup(b => b.AddAsync(It.IsAny<UserBlock>(), It.IsAny<CancellationToken>()))
            .Callback<UserBlock, CancellationToken>((b, _) => added = b)
            .Returns(Task.CompletedTask);

        var handler = CreateHandler(userId: 1, reportRepository: reportRepository, blocks: blocks);

        var result = await handler.Handle(ValidHarassmentCommand() with { AlsoBlockAuthor = true }, CancellationToken.None);

        result.Success.Should().BeTrue();
        result.AuthorBlocked.Should().BeTrue();
        result.Message.Should().NotContain("99");
        added.Should().NotBeNull();
        added!.BlockedUserId.Should().Be(99);
        added.IsAnonymousSource.Should().BeTrue();
    }

    private static CreateContentReportCommandHandler CreateHandler(
        int? userId,
        Mock<IContentReportRepository>? reportRepository = null,
        Mock<IUserRepository>? userRepository = null,
        Mock<IUnitOfWork>? unitOfWork = null,
        bool autoEscalateNonCsam = false,
        Mock<IUserBlockRepository>? blocks = null)
    {
        reportRepository ??= CreateReportRepositoryMock();
        userRepository ??= HandlerTestFixture.CreateUserRepositoryMock();
        unitOfWork ??= HandlerTestFixture.CreateUnitOfWorkMock();

        var evidence = new Mock<IReportEvidenceProtector>(MockBehavior.Strict);
        evidence.Setup(p => p.Seal(It.IsAny<string>())).Returns(("nonce", "cipher"));

        blocks ??= new Mock<IUserBlockRepository>(MockBehavior.Loose);
        var friendships = new Mock<IFriendshipRepository>(MockBehavior.Loose);
        var notifier = new Mock<IReportVendorNotifier>(MockBehavior.Loose);
        notifier.Setup(n => n.NotifyNewReportAsync(It.IsAny<ContentReport>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var options = Options.Create(new ReportEvidenceOptions
        {
            AutoEscalateNonCsamToVendor = autoEscalateNonCsam,
            NonCsamRetentionDays = 90
        });

        return new CreateContentReportCommandHandler(
            HandlerTestFixture.CreateCurrentUserServiceMock(userId).Object,
            reportRepository.Object,
            userRepository.Object,
            blocks.Object,
            friendships.Object,
            evidence.Object,
            notifier.Object,
            options,
            unitOfWork.Object);
    }

    private static Mock<IContentReportRepository> CreateReportRepositoryMock(ReportTargetAuthor? author = null)
    {
        var mock = new Mock<IContentReportRepository>(MockBehavior.Strict);
        mock.Setup(r => r.GetTargetAuthorAsync(ContentReportTargetType.ChatMessage, 55, It.IsAny<CancellationToken>()))
            .ReturnsAsync(author ?? new ReportTargetAuthor(99, IsAnonymous: false));
        mock.Setup(r => r.AddAsync(It.IsAny<ContentReport>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mock.Setup(r => r.AddAccessLogAsync(It.IsAny<ContentReportAccessLog>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        return mock;
    }

    private static CreateContentReportCommand ValidHarassmentCommand() =>
        new(
            ContentReportReason.Harassment,
            ContentReportTargetType.ChatMessage,
            TargetResourceId: 55,
            TargetParentId: null,
            CrewId: 10,
            FleetId: null,
            ReporterNote: "mean",
            EvidencePlaintextJson: """{"text":"evidence"}""",
            AlsoBlockAuthor: false);
}
