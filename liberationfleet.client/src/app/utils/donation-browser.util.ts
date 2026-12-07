import { Browser } from '@capacitor/browser';
import { Capacitor } from '@capacitor/core';

/** Public web donate page (Safari / outside the iOS binary until Apple Pay is enabled). */
export const WEB_DONATE_URL = 'https://liberationfleet.org/app/donate';

/**
 * Open a URL in the system browser (Safari / Chrome Custom Tabs).
 * Prefer this over in-WebView navigation so Stripe Apple Pay can work.
 */
export async function openDonationUrl(url: string): Promise<void> {
  if (!url) {
    return;
  }

  if (Capacitor.isNativePlatform()) {
    await Browser.open({ url });
    return;
  }

  window.location.assign(url);
}
