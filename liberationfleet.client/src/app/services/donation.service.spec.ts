import { TestBed } from '@angular/core/testing';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { DonationService } from './donation.service';
import { provideHttpClient, withInterceptorsFromDi } from '@angular/common/http';

describe('DonationService', () => {
  let service: DonationService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
    imports: [],
    providers: [DonationService, provideHttpClient(withInterceptorsFromDi()), provideHttpClientTesting()]
});
    service = TestBed.inject(DonationService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  it('gets campaign prompts with variant query', () => {
    service.getCampaignPrompt('crew').subscribe(prompt => {
      expect(prompt.show).toBeTrue();
      expect(prompt.messageVariant).toBe('crew');
    });

    const req = httpMock.expectOne(r => r.url === '/api/donations/campaign-prompt');
    expect(req.request.params.get('variant')).toBe('crew');
    req.flush({
      show: true,
      messageVariant: 'crew',
      message: 'Support the app',
      donationsEnabled: true
    });
  });

  it('acknowledges campaign prompts', () => {
    service.acknowledgeCampaignPrompt().subscribe(result => {
      expect(result.success).toBeTrue();
    });

    const req = httpMock.expectOne('/api/donations/campaign-prompt/ack');
    expect(req.request.method).toBe('POST');
    req.flush({ success: true, message: 'ok' });
  });

  it('loads current fundraising goal', () => {
    service.getCurrentGoal().subscribe(goal => {
      expect(goal.progressLabel).toBe('$0/$750');
      expect(goal.nextGoalTitle).toBe('Live for six months!');
    });

    const req = httpMock.expectOne('/api/donations/goals/current');
    expect(req.request.method).toBe('GET');
    req.flush({
      title: 'Launch on the app store!',
      description: 'desc',
      raisedUsd: 0,
      goalUsd: 750,
      progressLabel: '$0/$750',
      percent: 0,
      nextGoalTitle: 'Live for six months!'
    });
  });

  it('loads donation summary', () => {
    service.getSummary().subscribe(summary => {
      expect(summary.currentTaxYearTotalUsd).toBe(25);
    });

    const req = httpMock.expectOne('/api/donations/summary');
    req.flush({
      success: true,
      message: 'ok',
      currentTaxYear: 2026,
      previousTaxYear: 2025,
      currentTaxYearTotalUsd: 25,
      previousTaxYearTotalUsd: 0,
      donationsEnabled: true
    });
  });

  it('creates checkout sessions', () => {
    service.createCheckout(1000).subscribe(result => {
      expect(result.checkoutUrl).toContain('stripe');
    });

    const req = httpMock.expectOne('/api/donations/checkout');
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ amountCents: 1000, receiptEmail: undefined });
    req.flush({
      success: true,
      message: 'ok',
      checkoutUrl: 'https://checkout.stripe.com/test'
    });
  });
});
