using LiberationFleet.Server.Application.Common.Interfaces;
using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Application.Services;
using LiberationFleet.Server.Domain.Entities;
using LiberationFleet.Server.Domain.Enums;
using MediatR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Stripe;
using Stripe.Checkout;

namespace LiberationFleet.Server.Application.Features.Donations.Commands.HandleStripeDonationWebhook;

public record HandleStripeDonationWebhookCommand(string Json, string StripeSignatureHeader)
    : IRequest<HandleStripeDonationWebhookResponse>;

public class HandleStripeDonationWebhookResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class HandleStripeDonationWebhookCommandHandler(
    IAppDonationRepository donationRepository,
    IUserRepository userRepository,
    IUnitOfWork unitOfWork,
    IDonationGoalProgressService goalProgress,
    IDonationAcknowledgmentEmailService acknowledgmentEmail,
    IOptions<StripeDonationOptions> stripeOptions,
    ILogger<HandleStripeDonationWebhookCommandHandler> logger)
    : IRequestHandler<HandleStripeDonationWebhookCommand, HandleStripeDonationWebhookResponse>
{
    public async Task<HandleStripeDonationWebhookResponse> Handle(
        HandleStripeDonationWebhookCommand request,
        CancellationToken cancellationToken)
    {
        var options = stripeOptions.Value;
        if (string.IsNullOrWhiteSpace(options.WebhookSecret))
        {
            return new HandleStripeDonationWebhookResponse { Success = false, Message = "Webhook not configured." };
        }

        Event stripeEvent;
        try
        {
            stripeEvent = EventUtility.ConstructEvent(
                request.Json,
                request.StripeSignatureHeader,
                options.WebhookSecret,
                throwOnApiVersionMismatch: false);
        }
        catch (Exception ex)
        {
            return new HandleStripeDonationWebhookResponse
            {
                Success = false,
                Message = $"Invalid signature: {ex.Message}"
            };
        }

        if (stripeEvent.Type == EventTypes.CheckoutSessionCompleted
            || stripeEvent.Type == EventTypes.CheckoutSessionAsyncPaymentSucceeded)
        {
            if (stripeEvent.Data.Object is not Session session)
            {
                return new HandleStripeDonationWebhookResponse { Success = true, Message = "Ignored." };
            }

            await CompleteSessionAsync(session, cancellationToken);
        }
        else if (stripeEvent.Type == EventTypes.PaymentIntentSucceeded)
        {
            if (stripeEvent.Data.Object is not PaymentIntent paymentIntent)
            {
                return new HandleStripeDonationWebhookResponse { Success = true, Message = "Ignored." };
            }

            await CompletePaymentIntentAsync(paymentIntent, cancellationToken);
        }

        return new HandleStripeDonationWebhookResponse { Success = true, Message = "OK" };
    }

    private async Task CompleteSessionAsync(Session session, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(session.Id))
        {
            return;
        }

        var donation = await donationRepository.GetByStripeCheckoutSessionIdAsync(session.Id, cancellationToken);
        if (donation is null
            && session.Metadata != null
            && session.Metadata.TryGetValue("donationId", out var idText)
            && int.TryParse(idText, out var donationId))
        {
            donation = await donationRepository.GetByIdAsync(donationId, cancellationToken);
            if (donation is not null
                && string.IsNullOrEmpty(donation.StripeCheckoutSessionId))
            {
                donation.StripeCheckoutSessionId = session.Id;
            }
        }

        if (donation is null)
        {
            return;
        }

        var sessionEmail = session.CustomerDetails?.Email ?? session.CustomerEmail;
        await FinalizeDonationAsync(
            donation,
            session.PaymentIntentId,
            session.AmountTotal,
            sessionEmail,
            cancellationToken);
    }

    private async Task CompletePaymentIntentAsync(PaymentIntent paymentIntent, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(paymentIntent.Id))
        {
            return;
        }

        var donation = await donationRepository.GetByStripePaymentIntentIdAsync(paymentIntent.Id, cancellationToken);
        if (donation is null
            && paymentIntent.Metadata != null
            && paymentIntent.Metadata.TryGetValue("donationId", out var idText)
            && int.TryParse(idText, out var donationId))
        {
            donation = await donationRepository.GetByIdAsync(donationId, cancellationToken);
            if (donation is not null
                && string.IsNullOrEmpty(donation.StripePaymentIntentId))
            {
                donation.StripePaymentIntentId = paymentIntent.Id;
            }
        }

        if (donation is null)
        {
            return;
        }

        await FinalizeDonationAsync(
            donation,
            paymentIntent.Id,
            paymentIntent.AmountReceived > 0 ? paymentIntent.AmountReceived : paymentIntent.Amount,
            paymentIntent.ReceiptEmail,
            cancellationToken);
    }

    private async Task FinalizeDonationAsync(
        AppDonation donation,
        string? paymentIntentId,
        long? amountCents,
        string? stripeEmail,
        CancellationToken cancellationToken)
    {
        var newlyCompleted = donation.Status != AppDonationStatus.Completed;
        if (newlyCompleted)
        {
            donation.Status = AppDonationStatus.Completed;
            donation.CompletedAt = DateTime.UtcNow;
            if (!string.IsNullOrWhiteSpace(paymentIntentId))
            {
                donation.StripePaymentIntentId = paymentIntentId;
            }

            if (amountCents is long amount && amount > 0)
            {
                donation.AmountCents = amount;
            }

            if (string.IsNullOrWhiteSpace(donation.ReceiptEmail) && !string.IsNullOrWhiteSpace(stripeEmail))
            {
                donation.ReceiptEmail = stripeEmail.Trim();
            }

            await DonationDonorAttribution.TryAssignUserByReceiptEmailAsync(
                donation,
                userRepository,
                stripeEmail,
                cancellationToken);

            if (donation.UserId is int userId)
            {
                var user = await userRepository.GetByIdWithProfileAsync(userId, cancellationToken);
                if (user is not null)
                {
                    user.DonationCampaignUrgencyPhase = 0;
                    user.DonationCampaignPhaseShownCount = 0;
                    user.DonationCampaignPhaseTarget = Random.Shared.Next(2, 5);
                    await userRepository.UpdateAsync(user, cancellationToken);
                }
            }

            await goalProgress.ApplyDonationAsync(donation.AmountCents, cancellationToken: cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        else if (!donation.UserId.HasValue)
        {
            // Late attribution if completion already ran before email matching existed.
            if (string.IsNullOrWhiteSpace(donation.ReceiptEmail) && !string.IsNullOrWhiteSpace(stripeEmail))
            {
                donation.ReceiptEmail = stripeEmail.Trim();
            }

            await DonationDonorAttribution.TryAssignUserByReceiptEmailAsync(
                donation,
                userRepository,
                stripeEmail,
                cancellationToken);

            if (donation.UserId.HasValue)
            {
                await unitOfWork.SaveChangesAsync(cancellationToken);
            }
        }

        if (donation.AcknowledgmentEmailSentAt is not null)
        {
            return;
        }

        var receiptEmail = donation.ReceiptEmail;
        if (string.IsNullOrWhiteSpace(receiptEmail))
        {
            receiptEmail = stripeEmail ?? string.Empty;
        }

        bool sent;
        if (donation.UserId is int donorUserId)
        {
            var donor = await userRepository.GetByIdWithProfileAsync(donorUserId, cancellationToken);
            if (donor is not null)
            {
                sent = await acknowledgmentEmail.TrySendAsync(donation, donor, cancellationToken);
            }
            else if (!string.IsNullOrWhiteSpace(receiptEmail))
            {
                sent = await acknowledgmentEmail.TrySendAsync(donation, receiptEmail, "Friend", cancellationToken);
            }
            else
            {
                logger.LogWarning(
                    "Donation {DonationId} completed but no user/email was available for acknowledgment.",
                    donation.Id);
                return;
            }
        }
        else if (!string.IsNullOrWhiteSpace(receiptEmail))
        {
            sent = await acknowledgmentEmail.TrySendAsync(donation, receiptEmail, "Friend", cancellationToken);
        }
        else
        {
            logger.LogWarning(
                "Guest donation {DonationId} completed but no receipt email was available.",
                donation.Id);
            return;
        }

        if (!sent)
        {
            return;
        }

        donation.AcknowledgmentEmailSentAt = DateTime.UtcNow;
        if (string.IsNullOrWhiteSpace(donation.ReceiptEmail) && !string.IsNullOrWhiteSpace(receiptEmail))
        {
            donation.ReceiptEmail = receiptEmail.Trim();
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
