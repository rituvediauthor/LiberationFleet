export type DonationCampaignUrgency = 'normal' | 'yellow' | 'red';

export interface DonationCampaignPrompt {
  show: boolean;
  messageVariant: 'crew' | 'fleet' | string;
  message: string;
  donationsEnabled: boolean;
  urgency?: DonationCampaignUrgency | string;
}

export interface DonationCheckoutResponse {
  success: boolean;
  message: string;
  checkoutUrl?: string | null;
}

export interface DonationStatus {
  donationsEnabled: boolean;
  /** Server: Stripe:ApplePayDonationsEnabled (Candid + Merchant ID ready). */
  applePayDonationsEnabled?: boolean;
  applePayMerchantId?: string;
}

export interface DonationApplePayIntentResponse {
  success: boolean;
  message: string;
  clientSecret?: string | null;
  merchantId?: string | null;
  donationId?: number | null;
}

export interface DonationGoalCurrent {
  title: string;
  description: string;
  raisedUsd: number;
  goalUsd: number;
  progressLabel: string;
  percent: number;
  nextGoalTitle?: string | null;
}

export interface DonationSummary {
  success: boolean;
  message: string;
  currentTaxYear: number;
  previousTaxYear: number;
  currentTaxYearTotalUsd: number;
  previousTaxYearTotalUsd: number;
  donationsEnabled: boolean;
}

export const DONATION_PRESET_AMOUNTS_USD = [5, 10, 25, 50, 100] as const;
