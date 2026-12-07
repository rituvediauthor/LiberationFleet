import {
  donationNavigation,
  donationPlatform,
  getApplePayDonationsEnabled,
  GOFUNDME_DONATION_URL,
  isProductionDonationHost,
  isStagingDonationHost,
  navigateToDonate,
  setApplePayDonationsEnabled,
  shouldOpenIosDonateOutsideApp,
  shouldUseExternalDonationCheckout,
  WEB_DONATE_URL
} from './donation-nav.util';

describe('donation-nav.util', () => {
  beforeEach(() => {
    setApplePayDonationsEnabled(false);
    spyOn(donationPlatform, 'isNativeIos').and.returnValue(false);
  });

  it('detects staging hostnames', () => {
    expect(isStagingDonationHost('staging.liberationfleet.com')).toBe(true);
    expect(isStagingDonationHost('app.staging.example.com')).toBe(true);
    expect(isStagingDonationHost('liberationfleet.com')).toBe(false);
    expect(isStagingDonationHost('localhost')).toBe(false);
  });

  it('detects production donation hosts', () => {
    expect(isProductionDonationHost('liberationfleet.org')).toBe(true);
    expect(isProductionDonationHost('www.liberationfleet.org')).toBe(true);
    expect(isProductionDonationHost('app.liberationfleet.org')).toBe(true);
    expect(isProductionDonationHost('app-lfleet-production.azurewebsites.net')).toBe(true);
    expect(isProductionDonationHost('localhost')).toBe(false);
    expect(isProductionDonationHost('staging.liberationfleet.org')).toBe(false);
  });

  it('uses Stripe on production and localhost; GoFundMe on staging', () => {
    expect(shouldUseExternalDonationCheckout('liberationfleet.org')).toBe(false);
    expect(shouldUseExternalDonationCheckout('localhost')).toBe(false);
    expect(shouldUseExternalDonationCheckout('staging.example.com')).toBe(true);
  });

  it('navigates to in-app donate on production web', () => {
    const assignSpy = spyOn(donationNavigation, 'assign');
    const router = jasmine.createSpyObj('Router', ['navigate']);

    navigateToDonate(router as never, 'liberationfleet.org');

    expect(assignSpy).not.toHaveBeenCalled();
    expect(router.navigate).toHaveBeenCalledWith(['/app/donate']);
  });

  it('assigns GoFundMe on staging', () => {
    const assignSpy = spyOn(donationNavigation, 'assign');
    const router = jasmine.createSpyObj('Router', ['navigate']);

    navigateToDonate(router as never, 'staging.example.com');

    expect(assignSpy).toHaveBeenCalledWith(GOFUNDME_DONATION_URL);
    expect(router.navigate).not.toHaveBeenCalled();
  });

  it('navigates to in-app donate on localhost', () => {
    const assignSpy = spyOn(donationNavigation, 'assign');
    const router = jasmine.createSpyObj('Router', ['navigate']);

    navigateToDonate(router as never, 'localhost');

    expect(assignSpy).not.toHaveBeenCalled();
    expect(router.navigate).toHaveBeenCalledWith(['/app/donate']);
  });

  it('opens the public web donate page on iOS until Apple Pay is unlocked', () => {
    (donationPlatform.isNativeIos as jasmine.Spy).and.returnValue(true);
    setApplePayDonationsEnabled(false);
    expect(shouldOpenIosDonateOutsideApp()).toBe(true);

    const assignSpy = spyOn(donationNavigation, 'assign');
    const router = jasmine.createSpyObj('Router', ['navigate']);

    navigateToDonate(router as never, 'liberationfleet.org');

    expect(assignSpy).toHaveBeenCalledWith(WEB_DONATE_URL);
    expect(router.navigate).not.toHaveBeenCalled();
  });

  it('keeps in-app donate on iOS after Apple Pay unlock', () => {
    (donationPlatform.isNativeIos as jasmine.Spy).and.returnValue(true);
    setApplePayDonationsEnabled(true);
    expect(getApplePayDonationsEnabled()).toBe(true);
    expect(shouldOpenIosDonateOutsideApp()).toBe(false);

    const assignSpy = spyOn(donationNavigation, 'assign');
    const router = jasmine.createSpyObj('Router', ['navigate']);

    navigateToDonate(router as never, 'liberationfleet.org');

    expect(assignSpy).not.toHaveBeenCalled();
    expect(router.navigate).toHaveBeenCalledWith(['/app/donate']);
  });
});
