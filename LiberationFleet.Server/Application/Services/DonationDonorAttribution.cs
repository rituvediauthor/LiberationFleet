using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Domain.Entities;

namespace LiberationFleet.Server.Application.Services;

/// <summary>
/// Credits guest donations to an existing account when the receipt email matches that user.
/// </summary>
public static class DonationDonorAttribution
{
    /// <summary>
    /// If <paramref name="donation"/> has no <see cref="AppDonation.UserId"/>, assigns the user
    /// who owns the receipt (or fallback) email. Skips unclaimed placeholders. No-op when already attributed.
    /// </summary>
    public static async Task TryAssignUserByReceiptEmailAsync(
        AppDonation donation,
        IUserRepository userRepository,
        string? fallbackEmail = null,
        CancellationToken cancellationToken = default)
    {
        if (donation.UserId.HasValue)
        {
            return;
        }

        foreach (var candidate in new[] { donation.ReceiptEmail, fallbackEmail })
        {
            var email = candidate?.Trim();
            if (string.IsNullOrWhiteSpace(email))
            {
                continue;
            }

            var user = await userRepository.GetByEmailAsync(email, cancellationToken);
            if (user is null || user.IsUnclaimedPlaceholder)
            {
                continue;
            }

            donation.UserId = user.Id;
            if (string.IsNullOrWhiteSpace(donation.ReceiptEmail))
            {
                donation.ReceiptEmail = email;
            }

            return;
        }
    }
}
