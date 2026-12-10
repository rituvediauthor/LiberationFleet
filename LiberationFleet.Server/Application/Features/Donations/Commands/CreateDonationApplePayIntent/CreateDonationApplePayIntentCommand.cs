using System.Net.Mail;
using LiberationFleet.Server.Application.Common.Interfaces;
using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Application.Services;
using LiberationFleet.Server.Domain.Entities;
using LiberationFleet.Server.Domain.Enums;
using MediatR;
using Microsoft.Extensions.Options;
using Stripe;

namespace LiberationFleet.Server.Application.Features.Donations.Commands.CreateDonationApplePayIntent;

public record CreateDonationApplePayIntentCommand(long AmountCents, string? ReceiptEmail)
    : IRequest<CreateDonationApplePayIntentResponse>;

public class CreateDonationApplePayIntentResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public string? ClientSecret { get; set; }
    public string? MerchantId { get; set; }
    public int? DonationId { get; set; }
}

public class CreateDonationApplePayIntentCommandHandler(
    ICurrentUserService currentUser,
    IUserRepository userRepository,
    IAppDonationRepository donationRepository,
    IUnitOfWork unitOfWork,
    IOptions<StripeDonationOptions> stripeOptions)
    : IRequestHandler<CreateDonationApplePayIntentCommand, CreateDonationApplePayIntentResponse>
{
    private static readonly HashSet<long> PresetAmounts = [500, 1000, 2500, 5000, 10000];

    public async Task<CreateDonationApplePayIntentResponse> Handle(
        CreateDonationApplePayIntentCommand request,
        CancellationToken cancellationToken)
    {
        var options = stripeOptions.Value;
        if (!options.IsConfigured)
        {
            return Fail("Donations are not configured yet. Please try again later.");
        }

        if (!options.ApplePayDonationsEnabled)
        {
            return Fail("Apple Pay donations are not enabled for this environment yet.");
        }

        if (request.AmountCents < 100 || request.AmountCents > 500_000)
        {
            return Fail("Choose an amount between $1 and $5,000.");
        }

        if (!PresetAmounts.Contains(request.AmountCents) && request.AmountCents % 100 != 0)
        {
            return Fail("Custom amounts must be whole dollars.");
        }

        string receiptEmail;
        int? userId = currentUser.UserId;
        User? user = null;

        if (userId.HasValue)
        {
            user = await userRepository.GetByIdAsync(userId.Value, cancellationToken);
            if (user is null)
            {
                return Fail("Unauthorized.");
            }

            receiptEmail = !string.IsNullOrWhiteSpace(request.ReceiptEmail)
                ? request.ReceiptEmail.Trim()
                : user.Email?.Trim() ?? string.Empty;
        }
        else
        {
            receiptEmail = request.ReceiptEmail?.Trim() ?? string.Empty;
        }

        if (!TryNormalizeEmail(receiptEmail, out var normalizedEmail))
        {
            return Fail(userId.HasValue
                ? "Your account needs a valid email, or enter one for the donation receipt."
                : "Enter a valid email address for your donation receipt.");
        }

        StripeConfiguration.ApiKey = options.SecretKey;

        var donation = new AppDonation
        {
            UserId = userId,
            ReceiptEmail = normalizedEmail,
            AmountCents = request.AmountCents,
            Currency = "usd",
            Status = AppDonationStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };
        await DonationDonorAttribution.TryAssignUserByReceiptEmailAsync(
            donation,
            userRepository,
            cancellationToken: cancellationToken);
        userId = donation.UserId;

        await donationRepository.AddAsync(donation, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var metadata = new Dictionary<string, string>
        {
            ["donationId"] = donation.Id.ToString(),
            ["purpose"] = "liberation_fleet_app",
            ["channel"] = "apple_pay"
        };
        if (userId.HasValue)
        {
            metadata["userId"] = userId.Value.ToString();
        }

        PaymentIntent intent;
        try
        {
            var intentService = new PaymentIntentService();
            intent = await intentService.CreateAsync(
                new PaymentIntentCreateOptions
                {
                    Amount = request.AmountCents,
                    Currency = "usd",
                    ReceiptEmail = normalizedEmail,
                    Description = "Liberation Fleet donation — support development and hosting (not crew mutual aid).",
                    Metadata = metadata,
                    AutomaticPaymentMethods = new PaymentIntentAutomaticPaymentMethodsOptions
                    {
                        Enabled = true,
                        AllowRedirects = "never"
                    }
                },
                cancellationToken: cancellationToken);
        }
        catch (StripeException ex)
        {
            donation.Status = AppDonationStatus.Failed;
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Fail(ex.Message);
        }

        donation.StripePaymentIntentId = intent.Id;
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new CreateDonationApplePayIntentResponse
        {
            Success = true,
            Message = "Apple Pay intent created.",
            ClientSecret = intent.ClientSecret,
            MerchantId = options.ApplePayMerchantId,
            DonationId = donation.Id
        };
    }

    private static bool TryNormalizeEmail(string email, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(email) || email.Length > 256)
        {
            return false;
        }

        try
        {
            var parsed = new MailAddress(email.Trim());
            if (string.IsNullOrWhiteSpace(parsed.Address) || !parsed.Address.Contains('@'))
            {
                return false;
            }

            normalized = parsed.Address;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static CreateDonationApplePayIntentResponse Fail(string message) =>
        new() { Success = false, Message = message };
}
