import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import {
  DonationApplePayIntentResponse,
  DonationCampaignPrompt,
  DonationCheckoutResponse,
  DonationGoalCurrent,
  DonationStatus,
  DonationSummary
} from '../models/donation.model';
import { setApplePayDonationsEnabled } from '../utils/donation-nav.util';
import { tap } from 'rxjs/operators';

@Injectable({ providedIn: 'root' })
export class DonationService {
  private readonly apiUrl = '/api/donations';

  constructor(private http: HttpClient) {}

  getCampaignPrompt(variant: 'crew' | 'fleet'): Observable<DonationCampaignPrompt> {
    return this.http.get<DonationCampaignPrompt>(`${this.apiUrl}/campaign-prompt`, {
      params: { variant }
    });
  }

  acknowledgeCampaignPrompt(): Observable<{ success: boolean; message: string }> {
    return this.http.post<{ success: boolean; message: string }>(
      `${this.apiUrl}/campaign-prompt/ack`,
      {}
    );
  }

  getStatus(): Observable<DonationStatus> {
    return this.http.get<DonationStatus>(`${this.apiUrl}/status`).pipe(
      tap(status => setApplePayDonationsEnabled(!!status.applePayDonationsEnabled))
    );
  }

  getCurrentGoal(): Observable<DonationGoalCurrent> {
    return this.http.get<DonationGoalCurrent>(`${this.apiUrl}/goals/current`);
  }

  getSummary(): Observable<DonationSummary> {
    return this.http.get<DonationSummary>(`${this.apiUrl}/summary`);
  }

  createCheckout(amountCents: number, receiptEmail?: string | null): Observable<DonationCheckoutResponse> {
    return this.http.post<DonationCheckoutResponse>(`${this.apiUrl}/checkout`, {
      amountCents,
      receiptEmail: receiptEmail?.trim() || undefined
    });
  }

  createApplePayIntent(
    amountCents: number,
    receiptEmail?: string | null
  ): Observable<DonationApplePayIntentResponse> {
    return this.http.post<DonationApplePayIntentResponse>(`${this.apiUrl}/apple-pay-intent`, {
      amountCents,
      receiptEmail: receiptEmail?.trim() || undefined
    });
  }
}
