import { ComponentFixture, TestBed } from '@angular/core/testing';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ProfileService } from './profile.service';
import { provideHttpClient, withInterceptorsFromDi } from '@angular/common/http';

describe('ProfileService', () => {
  let service: ProfileService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
    imports: [],
    providers: [ProfileService, provideHttpClient(withInterceptorsFromDi()), provideHttpClientTesting()]
});

    service = TestBed.inject(ProfileService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('should GET profile from API', () => {
    service.getProfile().subscribe(profile => {
      expect(profile.username).toBe('James');
    });

    const req = httpMock.expectOne('/api/profile');
    expect(req.request.method).toBe('GET');
    req.flush({
      id: 4,
      username: 'James',
      email: 'james@example.com',
      paymentPlatforms: [],
      roles: [],
      inNeedOfAid: true,
      emergencyLevel: 0,
      needsSurvivalAid: false,
      isSurvivalThresholdRecipient: false,
      stats: {
        sacrificeCountLastSeason: 0,
        sacrificeCountThisSeason: 0,
        averageMonthlyContributions: 0,
        membershipStatus: false,
        lifetimeContributions: 0,
        receptionThisYear: 0,
        percentBoost: 0,
        priorityScore: 0
      }
    });
  });

  it('should PUT profile updates to API', () => {
    const payload = {
      username: 'James',
      email: 'james@example.com',
      paymentPlatforms: [],
      inNeedOfAid: true,
      emergencyLevel: 1,
      peopleRepresentedCount: 1,
      disabilityLevel: 0,
      identityGroups: [],
      needsSurvivalAid: false
    };

    service.updateProfile(payload).subscribe();

    const req = httpMock.expectOne('/api/profile');
    expect(req.request.method).toBe('PUT');
    expect(req.request.body).toEqual(payload);
    req.flush({ success: true, message: 'Profile updated successfully' });
  });

  it('should assign temp payment platform ids that fit in a 32-bit integer', () => {
    const first = service.createPaymentPlatformAccount();
    const second = service.createPaymentPlatformAccount();

    expect(first.id).toBe(-1);
    expect(second.id).toBe(-2);
    expect(first.id).toBeGreaterThan(-2_147_483_648);
    expect(first.id).toBeLessThan(2_147_483_647);
  });

  it('should default new payment platforms to the first system option when available', () => {
    const account = service.createPaymentPlatformAccount([
      { id: 3, name: 'Cash App' },
      { id: 1, name: 'PayPal' }
    ]);

    expect(account.platformId).toBe(3);
    expect(account.platform).toBe('Cash App');
    expect(account.handle).toBe('');
    expect(account.customPlatformName).toBe('');
  });

  it('should default new payment platforms to Cash/check with In Person handle when available', () => {
    const account = service.createPaymentPlatformAccount([
      { id: 3, name: 'Cash App' },
      { id: 5, name: 'Cash/check' },
      { id: 1, name: 'PayPal' }
    ]);

    expect(account.platformId).toBe(5);
    expect(account.platform).toBe('Cash/check');
    expect(account.handle).toBe('In Person');
  });

  it('should default new payment platforms to custom when no system options exist', () => {
    const account = service.createPaymentPlatformAccount([]);
    expect(account.platformId).toBe(0);
    expect(account.platform).toBe('');
  });
});
