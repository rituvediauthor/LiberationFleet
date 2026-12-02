using FluentAssertions;
using LiberationFleet.Server.Application.Features.Gifts;
using LiberationFleet.Server.Domain.Entities;
using LiberationFleet.Server.Domain.Enums;

namespace LiberationFleet.Server.Tests.Application.Features.Gifts;

public class GiftVerificationUiHelperTests
{
    [Fact]
    public void EmergencyCustomGift_IsNotExemptAndExposesRecipientActions()
    {
        var gift = new Gift
        {
            Id = 1,
            Type = GiftType.Direct,
            IsCustomGift = true,
            CustomGiftCategory = CustomGiftCategory.Emergency,
            EmergencyRequestId = 42,
            RecipientUserId = 7,
            VerificationStatus = GiftVerificationStatus.Pending
        };

        GiftVerificationUiHelper.IsExemptFromVerification(gift).Should().BeFalse();
        GiftVerificationUiHelper.RequiresVerification(gift).Should().BeTrue();

        var actions = GiftVerificationUiHelper.GetAvailableActions(
            gift,
            viewerUserId: 7,
            completedChild: null,
            initiatedParent: null);

        actions.Should().Contain(GiftVerificationUiHelper.ActionConfirmReceived);
        actions.Should().Contain(GiftVerificationUiHelper.ActionConfirmNotReceived);
    }

    [Fact]
    public void EmergencyInitiatedGift_ExposesMiddlemanActions()
    {
        var gift = new Gift
        {
            Id = 2,
            Type = GiftType.Initiated,
            IsCustomGift = true,
            CustomGiftCategory = CustomGiftCategory.Emergency,
            EmergencyRequestId = 42,
            MiddlemanUserId = 9,
            RecipientUserId = 7,
            VerificationStatus = GiftVerificationStatus.Pending
        };

        var actions = GiftVerificationUiHelper.GetAvailableActions(
            gift,
            viewerUserId: 9,
            completedChild: null,
            initiatedParent: null);

        actions.Should().Contain(GiftVerificationUiHelper.ActionConfirmReceived);
        actions.Should().Contain(GiftVerificationUiHelper.ActionConfirmNotReceived);
    }

    [Fact]
    public void OtherCustomGift_RemainsExempt()
    {
        var gift = new Gift
        {
            Id = 3,
            Type = GiftType.Direct,
            IsCustomGift = true,
            CustomGiftCategory = CustomGiftCategory.Other,
            RecipientUserId = 7,
            VerificationStatus = GiftVerificationStatus.Pending
        };

        GiftVerificationUiHelper.IsExemptFromVerification(gift).Should().BeTrue();
        GiftVerificationUiHelper.GetAvailableActions(gift, 7, null, null).Should().BeEmpty();
    }

    [Fact]
    public void CelebratoryGift_RemainsExempt()
    {
        var gift = new Gift
        {
            Id = 4,
            Type = GiftType.SurvivalThresholdsRefreshed,
            IsCustomGift = true,
            RecipientUserId = 7,
            VerificationStatus = GiftVerificationStatus.Verified
        };

        GiftVerificationUiHelper.IsExemptFromVerification(gift).Should().BeTrue();
        GiftVerificationUiHelper.GetAvailableActions(gift, 7, null, null).Should().BeEmpty();
    }
}
