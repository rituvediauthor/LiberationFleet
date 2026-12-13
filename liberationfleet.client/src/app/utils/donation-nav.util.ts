import { Router } from '@angular/router';
import { BehaviorSubject, Observable } from 'rxjs';
import { distinctUntilChanged, map } from 'rxjs/operators';
import { isNativeIos as detectNativeIos } from './app-platform.util';
import { openDonationUrl, WEB_DONATE_URL } from './donation-browser.util';

export { WEB_DONATE_URL };

/** Spy seam for unit tests (Capacitor platform detection). */
export const donationPlatform = {
  isNativeIos(): boolean {
    return detectNativeIos();
  }
};

/** Fallback campaign URL (staging / emergency bypass only). */
export const GOFUNDME_DONATION_URL = 'https://gofund.me/b9940213d';

/** @deprecated Use {@link GOFUNDME_DONATION_URL}. */
export const STAGING_GOFUNDME_DONATION_URL = GOFUNDME_DONATION_URL;

/**
 * When true, production donate CTAs open GoFundMe instead of Stripe Checkout.
 * Keep false while Stripe nonprofit donations are approved and live.
 * Staging still uses GoFundMe when this is false (no live Stripe on staging).
 */
export const USE_GOFUNDME_FOR_LIVE_DONATIONS = false;

/**
 * Cached from GET /api/donations/status.
 * On iOS native, Donate CTAs stay hidden until this is true (Candid + Apple Pay
 * nonprofit path ready). Enable only for a build that App Review will see with
 * Donate visible — do not flip after a no-CTA approval.
 */
let applePayDonationsEnabled = false;
const applePayDonationsEnabledSubject = new BehaviorSubject(false);

export function setApplePayDonationsEnabled(enabled: boolean): void {
  applePayDonationsEnabled = !!enabled;
  applePayDonationsEnabledSubject.next(applePayDonationsEnabled);
}

export function getApplePayDonationsEnabled(): boolean {
  return applePayDonationsEnabled;
}

/**
 * Web / Android: always show Donate CTAs.
 * iOS native: only after Apple Pay nonprofit unlock (later reviewed build).
 */
export function shouldShowDonateCtas(): boolean {
  return !donationPlatform.isNativeIos() || applePayDonationsEnabled;
}

/** Reactive form of {@link shouldShowDonateCtas} for templates. */
export function shouldShowDonateCtas$(): Observable<boolean> {
  return applePayDonationsEnabledSubject.pipe(
    map(() => shouldShowDonateCtas()),
    distinctUntilChanged()
  );
}

/**
 * @deprecated Safari out-link removed; iOS hides CTAs until Apple Pay unlock.
 * Kept as inverse of {@link shouldShowDonateCtas} for older call sites.
 */
export function shouldOpenIosDonateOutsideApp(): boolean {
  return donationPlatform.isNativeIos() && !applePayDonationsEnabled;
}

export function isStagingDonationHost(
  hostname: string = typeof location !== 'undefined' ? location.hostname : ''
): boolean {
  return /staging/i.test(hostname);
}

export function isProductionDonationHost(
  hostname: string = typeof location !== 'undefined' ? location.hostname : ''
): boolean {
  if (isStagingDonationHost(hostname)) {
    return false;
  }

  const host = hostname.toLowerCase();
  return (
    host === 'liberationfleet.org'
    || host === 'www.liberationfleet.org'
    || host.endsWith('.liberationfleet.org')
    || host === 'app-lfleet-production.azurewebsites.net'
  );
}

/** Lets tests observe external navigation without replacing `window.location`. */
export const donationNavigation = {
  assign(url: string): void {
    void openDonationUrl(url);
  }
};

/** External GoFundMe when staging, or when the live bypass flag is on. */
export function shouldUseExternalDonationCheckout(
  hostname: string = typeof location !== 'undefined' ? location.hostname : ''
): boolean {
  if (USE_GOFUNDME_FOR_LIVE_DONATIONS && isProductionDonationHost(hostname)) {
    return true;
  }

  return isStagingDonationHost(hostname);
}

/**
 * Staging (or live bypass): open GoFundMe.
 * iOS native without Apple Pay unlock: no-op (CTAs are hidden).
 * Otherwise: in-app amount picker → Stripe checkout.
 */
export function navigateToDonate(
  router: Router,
  hostname: string = typeof location !== 'undefined' ? location.hostname : ''
): void {
  if (!shouldShowDonateCtas()) {
    return;
  }

  if (shouldUseExternalDonationCheckout(hostname)) {
    donationNavigation.assign(GOFUNDME_DONATION_URL);
    return;
  }

  void router.navigate(['/app/donate']);
}
