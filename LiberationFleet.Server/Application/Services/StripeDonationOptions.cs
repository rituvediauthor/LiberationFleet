namespace LiberationFleet.Server.Application.Services;

public class StripeDonationOptions
{
    public const string SectionName = "Stripe";

    /// <summary>Secret key (sk_...). Never expose to clients.</summary>
    public string SecretKey { get; set; } = string.Empty;

    /// <summary>Webhook signing secret (whsec_...).</summary>
    public string WebhookSecret { get; set; } = string.Empty;

    /// <summary>Public site origin used to build success/cancel URLs, e.g. https://app.liberationfleet.com</summary>
    public string PublicAppBaseUrl { get; set; } = "https://localhost:49236";

    /// <summary>
    /// When true, the iOS native app may show the in-app donation picker (Apple Pay
    /// nonprofit approval + Merchant ID + Stripe domain verification complete).
    /// When false, iOS Donate opens Safari to the public website only.
    /// See docs/APPLE-PAY-DONATIONS.md.
    /// </summary>
    public bool ApplePayDonationsEnabled { get; set; }

    /// <summary>Apple Merchant ID, e.g. merchant.com.liberationfleet.app.</summary>
    public string ApplePayMerchantId { get; set; } = "merchant.com.liberationfleet.app";

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(SecretKey)
        && !SecretKey.Contains("change-me", StringComparison.OrdinalIgnoreCase);
}
