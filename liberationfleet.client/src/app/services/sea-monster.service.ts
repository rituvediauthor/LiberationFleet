import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import {
  SeaMonsterAttackResponse,
  SeaMonsterListResponse,
  SeaMonsterResponse
} from '../models/sea-monster.model';

@Injectable({
  providedIn: 'root'
})
export class SeaMonsterService {
  private readonly http = inject(HttpClient);
  private readonly api = '/api/sea-monsters';

  list() {
    return this.http.get<SeaMonsterListResponse>(this.api);
  }

  listCrew(activeOnly = true) {
    return this.http.get<SeaMonsterListResponse>(`${this.api}/crew`, {
      params: { activeOnly: String(activeOnly) }
    });
  }

  findTargets(amount: number) {
    return this.http.post<SeaMonsterListResponse>(`${this.api}/find-targets`, { amount });
  }

  create(body: {
    name: string;
    description?: string | null;
    amountNeeded: number;
    priority?: number | null;
    minimumMonthlyPayment?: number | null;
    monthlyLootAmount?: number | null;
    isEmergency?: boolean;
  }) {
    return this.http.post<SeaMonsterResponse>(this.api, body);
  }

  update(id: number, body: Record<string, unknown>) {
    return this.http.put<SeaMonsterResponse>(`${this.api}/${id}`, body);
  }

  attack(monsterId: number, body: { amount: number; crewPaymentPlatformId?: number | null }) {
    return this.http.post<SeaMonsterAttackResponse>(`${this.api}/${monsterId}/attack`, body);
  }
}