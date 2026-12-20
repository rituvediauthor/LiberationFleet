import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, firstValueFrom, from, switchMap } from 'rxjs';
import {
  SeaMonster,
  SeaMonsterAttackResponse,
  SeaMonsterEncryptedContentRequest,
  SeaMonsterKind,
  SeaMonsterListResponse,
  SeaMonsterResponse,
  SeaMonsterResultsSession
} from '../models/sea-monster.model';
import { SeaMonsterCryptoService } from './crypto/sea-monster-crypto.service';

/** Every read is decrypted before it reaches components; names/descriptions are E2EE. */
@Injectable({
  providedIn: 'root'
})
export class SeaMonsterService {
  private readonly http = inject(HttpClient);
  private readonly crypto = inject(SeaMonsterCryptoService);
  private readonly api = '/api/sea-monsters';
  private rekeying = false;
  private resultsSession: SeaMonsterResultsSession | null = null;

  saveResultsSession(session: SeaMonsterResultsSession) {
    this.resultsSession = session;
  }

  /** One-shot: the session is cleared once read so decrypted names don't linger in memory. */
  takeResultsSession(route: string): SeaMonsterResultsSession | null {
    const session = this.resultsSession;
    this.resultsSession = null;
    return session?.route === route ? session : null;
  }

  /** Update the saved target's meter after a partial attack or voyage. */
  applyProgress(monster: SeaMonster) {
    const results = this.resultsSession?.results;
    const target = results?.find(item => item.id === monster.id);
    if (target) {
      target.amountNeeded = monster.amountNeeded;
      target.amountRemaining = monster.amountRemaining;
      target.isVanquished = monster.isVanquished;
    }
  }

  list() {
    return this.revealList(this.http.get<SeaMonsterListResponse>(this.api));
  }

  listCrew(activeOnly = true) {
    return this.revealList(this.http.get<SeaMonsterListResponse>(`${this.api}/crew`, {
      params: { activeOnly: String(activeOnly) }
    }));
  }

  findTargets(amount: number) {
    return this.revealList(this.http.post<SeaMonsterListResponse>(`${this.api}/find-targets`, { amount }));
  }

  create(body: {
    kind?: SeaMonsterKind;
    encrypted: SeaMonsterEncryptedContentRequest;
    amountNeeded: number;
    priority?: number | null;
    minimumMonthlyPayment?: number | null;
    monthlyLootAmount?: number | null;
    isEmergency?: boolean;
  }) {
    return this.revealOne(this.http.post<SeaMonsterResponse>(this.api, body));
  }

  update(id: number, body: Record<string, unknown>) {
    return this.revealOne(this.http.put<SeaMonsterResponse>(`${this.api}/${id}`, body));
  }

  attack(monsterId: number, body: { amount: number; crewPaymentPlatformId?: number | null }) {
    return this.http.post<SeaMonsterAttackResponse>(`${this.api}/${monsterId}/attack`, body);
  }

  /**
   * Owner maintenance: encrypt legacy plaintext monsters and re-key crew copies after a crew change.
   * Safe to call on any visit; no-ops when locked or already current.
   */
  async secureMine(mine: SeaMonster[], crewId: number | null | undefined): Promise<void> {
    if (this.rekeying) {
      return;
    }
    this.rekeying = true;
    try {
      const pending = await this.crypto.pendingRekeys(mine, crewId);
      for (const { id, encrypted } of pending) {
        try {
          await firstValueFrom(this.http.put<SeaMonsterResponse>(`${this.api}/${id}`, { encrypted }));
        } catch {
          // Retry on a later visit.
        }
      }
    } finally {
      this.rekeying = false;
    }
  }

  private revealList(request: Observable<SeaMonsterListResponse>): Observable<SeaMonsterListResponse> {
    return request.pipe(switchMap(response => from((async () => ({
      ...response,
      items: await this.crypto.reveal(response.items ?? [])
    }))())));
  }

  private revealOne(request: Observable<SeaMonsterResponse>): Observable<SeaMonsterResponse> {
    return request.pipe(switchMap(response => from((async () => ({
      ...response,
      monster: response.monster ? (await this.crypto.reveal([response.monster]))[0] : null
    }))())));
  }
}
