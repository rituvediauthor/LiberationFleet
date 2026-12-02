using FluentAssertions;
using LiberationFleet.Server.Application.Common.Interfaces;
using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Application.Features.Gifts.Commands.VerifyGift;
using LiberationFleet.Server.Domain.Entities;
using LiberationFleet.Server.Domain.Enums;
using LiberationFleet.Server.Tests.TestHelpers;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace LiberationFleet.Server.Tests.Application.Features.Gifts.Commands.VerifyGift;

public class VerifyEmergencyGiftTests
{
    [Fact]
    public async Task Handle_ConfirmReceived_AllowsEmergencyCustomDirectGift()
    {
        var recipient = HandlerTestFixture.CreateUser(id: 7);
        var crew = HandlerTestFixture.CreateCrew();
        crew.CurrentSeasonStartDate = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc);
        var membership = HandlerTestFixture.CreateMembership(recipient, crew);
        membership.IsInSeason = true;

        var gift = new Gift
        {
            Id = 50,
            CrewId = crew.Id,
            GiverUserId = 2,
            RecipientUserId = recipient.Id,
            GiverUser = HandlerTestFixture.CreateUser(id: 2),
            RecipientUser = recipient,
            Type = GiftType.Direct,
            Amount = 25m,
            IsCustomGift = true,
            CustomGiftCategory = CustomGiftCategory.Emergency,
            EmergencyRequestId = 11,
            CountsTowardReception = true,
            CountsTowardContribution = true,
            VerificationStatus = GiftVerificationStatus.Pending,
            ReceptionApplied = false,
            CreatedAt = DateTime.UtcNow
        };

        var membershipRepository = HandlerTestFixture.CreateCrewMembershipRepositoryMock();
        membershipRepository
            .Setup(r => r.GetActiveMembershipAsync(recipient.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(membership);

        var giftRepository = HandlerTestFixture.CreateGiftRepositoryMock();
        giftRepository
            .Setup(r => r.GetByIdWithUsersAsync(gift.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(gift);

        var mutualAid = new Mock<IMutualAidService>(MockBehavior.Loose);
        mutualAid
            .Setup(s => s.ApplyGiftReceptionAsync(gift, It.IsAny<CancellationToken>()))
            .Callback(() => gift.ReceptionApplied = true)
            .Returns(Task.CompletedTask);

        var handler = new VerifyGiftCommandHandler(
            HandlerTestFixture.CreateCurrentUserServiceMock(recipient.Id).Object,
            membershipRepository.Object,
            giftRepository.Object,
            HandlerTestFixture.CreateCrewPaymentPlatformRepositoryMock().Object,
            mutualAid.Object,
            new Mock<INotificationRepository>(MockBehavior.Loose).Object,
            HandlerTestFixture.CreateUnitOfWorkMock().Object,
            NullLogger<VerifyGiftCommandHandler>.Instance);

        var result = await handler.Handle(
            new VerifyGiftCommand(gift.Id, GiftVerificationAction.ConfirmReceived),
            CancellationToken.None);

        result.Success.Should().BeTrue();
        gift.VerificationStatus.Should().Be(GiftVerificationStatus.Verified);
        mutualAid.Verify(s => s.ApplyGiftReceptionAsync(gift, It.IsAny<CancellationToken>()), Times.AtLeastOnce);
    }

    [Fact]
    public async Task Handle_RejectsNonEmergencyCustomGift()
    {
        var recipient = HandlerTestFixture.CreateUser(id: 7);
        var crew = HandlerTestFixture.CreateCrew();
        crew.CurrentSeasonStartDate = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc);
        var membership = HandlerTestFixture.CreateMembership(recipient, crew);
        membership.IsInSeason = true;

        var gift = new Gift
        {
            Id = 51,
            CrewId = crew.Id,
            GiverUserId = 2,
            RecipientUserId = recipient.Id,
            GiverUser = HandlerTestFixture.CreateUser(id: 2),
            RecipientUser = recipient,
            Type = GiftType.Direct,
            Amount = 10m,
            IsCustomGift = true,
            CustomGiftCategory = CustomGiftCategory.Other,
            VerificationStatus = GiftVerificationStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };

        var membershipRepository = HandlerTestFixture.CreateCrewMembershipRepositoryMock();
        membershipRepository
            .Setup(r => r.GetActiveMembershipAsync(recipient.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(membership);

        var giftRepository = HandlerTestFixture.CreateGiftRepositoryMock();
        giftRepository
            .Setup(r => r.GetByIdWithUsersAsync(gift.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(gift);

        var handler = new VerifyGiftCommandHandler(
            HandlerTestFixture.CreateCurrentUserServiceMock(recipient.Id).Object,
            membershipRepository.Object,
            giftRepository.Object,
            HandlerTestFixture.CreateCrewPaymentPlatformRepositoryMock().Object,
            HandlerTestFixture.CreateMutualAidServiceMock().Object,
            new Mock<INotificationRepository>(MockBehavior.Loose).Object,
            HandlerTestFixture.CreateUnitOfWorkMock().Object,
            NullLogger<VerifyGiftCommandHandler>.Instance);

        var result = await handler.Handle(
            new VerifyGiftCommand(gift.Id, GiftVerificationAction.ConfirmReceived),
            CancellationToken.None);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("Custom gifts");
    }
}
