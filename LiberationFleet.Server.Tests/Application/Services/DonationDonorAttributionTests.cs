using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Application.Services;
using LiberationFleet.Server.Domain.Entities;
using Moq;

namespace LiberationFleet.Server.Tests.Application.Services;

public class DonationDonorAttributionTests
{
    [Fact]
    public async Task TryAssign_WhenGuestEmailMatchesUser_SetsUserId()
    {
        var user = new User { Id = 7, Email = "donor@example.com", Username = "donor" };
        var users = new Mock<IUserRepository>(MockBehavior.Strict);
        users.Setup(r => r.GetByEmailAsync("donor@example.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);

        var donation = new AppDonation
        {
            ReceiptEmail = "donor@example.com",
            UserId = null
        };

        await DonationDonorAttribution.TryAssignUserByReceiptEmailAsync(
            donation,
            users.Object);

        Assert.Equal(7, donation.UserId);
        users.VerifyAll();
    }

    [Fact]
    public async Task TryAssign_WhenAlreadyAttributed_DoesNotOverwrite()
    {
        var users = new Mock<IUserRepository>(MockBehavior.Strict);
        var donation = new AppDonation
        {
            ReceiptEmail = "other@example.com",
            UserId = 3
        };

        await DonationDonorAttribution.TryAssignUserByReceiptEmailAsync(
            donation,
            users.Object,
            fallbackEmail: "donor@example.com");

        Assert.Equal(3, donation.UserId);
        users.Verify(
            r => r.GetByEmailAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task TryAssign_WhenEmailIsUnclaimedPlaceholder_LeavesGuest()
    {
        var placeholder = new User
        {
            Id = 9,
            Email = "ghost@example.com",
            Username = "ghost",
            IsUnclaimedPlaceholder = true
        };
        var users = new Mock<IUserRepository>(MockBehavior.Strict);
        users.Setup(r => r.GetByEmailAsync("ghost@example.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync(placeholder);

        var donation = new AppDonation { ReceiptEmail = "ghost@example.com" };

        await DonationDonorAttribution.TryAssignUserByReceiptEmailAsync(
            donation,
            users.Object);

        Assert.Null(donation.UserId);
    }

    [Fact]
    public async Task TryAssign_WhenReceiptEmpty_UsesFallbackEmail()
    {
        var user = new User { Id = 11, Email = "from-stripe@example.com", Username = "stripey" };
        var users = new Mock<IUserRepository>(MockBehavior.Strict);
        users.Setup(r => r.GetByEmailAsync("from-stripe@example.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);

        var donation = new AppDonation { ReceiptEmail = string.Empty };

        await DonationDonorAttribution.TryAssignUserByReceiptEmailAsync(
            donation,
            users.Object,
            fallbackEmail: "from-stripe@example.com");

        Assert.Equal(11, donation.UserId);
        Assert.Equal("from-stripe@example.com", donation.ReceiptEmail);
    }

    [Fact]
    public async Task TryAssign_WhenNoMatchingUser_LeavesGuest()
    {
        var users = new Mock<IUserRepository>(MockBehavior.Strict);
        users.Setup(r => r.GetByEmailAsync("nobody@example.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync((User?)null);

        var donation = new AppDonation { ReceiptEmail = "nobody@example.com" };

        await DonationDonorAttribution.TryAssignUserByReceiptEmailAsync(
            donation,
            users.Object);

        Assert.Null(donation.UserId);
    }
}
