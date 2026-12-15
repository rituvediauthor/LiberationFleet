import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import {
  AidDashboardPreview,
  AidDashboardPreviewItem,
  GiftDashboardPreview,
  MonsterDashboardPreview,
  MonsterDashboardPreviewItem
} from '../models/crew-dashboard-preview.model';
import { CrewDashboardPreviewService } from './crew-dashboard-preview.service';
import { GiftService } from './gift.service';
import { SeaMonsterService } from './sea-monster.service';
import { ReceptionOrderEntry } from '../models/gift.model';
import { formatSurvivalThresholdMonth } from '../utils/survival-threshold-month.util';

const AID_PREVIEW_LIMIT = 4;
const MONSTER_PREVIEW_LIMIT = 4;

@Injectable({
  providedIn: 'root'
})
export class BattleQuartersPreviewService {
  private readonly dashboardPreviews = inject(CrewDashboardPreviewService);
  private readonly giftService = inject(GiftService);
  private readonly seaMonsters = inject(SeaMonsterService);

  loadGiftPreview(crewId: number): Promise<GiftDashboardPreview | null> {
    return this.dashboardPreviews.loadPreview(crewId, 'gift');
  }

  async loadAidPreview(): Promise<AidDashboardPreview | null> {
    try {
      const entries = await firstValueFrom(this.giftService.getReceptionOrder(30));
      const items = (entries ?? [])
        .slice(0, AID_PREVIEW_LIMIT)
        .map(entry => this.toAidPreviewItem(entry));
      if (!items.length) {
        return null;
      }
      return {
        kind: 'aid',
        items,
        hasMore: (entries?.length ?? 0) > items.length
      };
    } catch {
      return null;
    }
  }

  async loadMonsterPreview(): Promise<MonsterDashboardPreview | null> {
    try {
      const result = await firstValueFrom(this.seaMonsters.listCrew(true));
      if (!result.success) {
        return null;
      }
      const sorted = [...(result.items ?? [])].sort(
        (a, b) => a.amountRemaining - b.amountRemaining || a.priority - b.priority || a.id - b.id
      );
      const items: MonsterDashboardPreviewItem[] = sorted.slice(0, MONSTER_PREVIEW_LIMIT).map(monster => ({
        id: monster.id,
        name: monster.name,
        combatantDisplayName: monster.combatantDisplayName,
        amountNeeded: monster.amountNeeded,
        amountRemaining: monster.amountRemaining,
        monthlyLootAmount: monster.monthlyLootAmount ?? null
      }));
      if (!items.length) {
        return null;
      }
      return {
        kind: 'monster',
        items,
        hasMore: sorted.length > items.length
      };
    } catch {
      return null;
    }
  }

  private toAidPreviewItem(entry: ReceptionOrderEntry): AidDashboardPreviewItem {
    const typeLabel = this.entryTypeLabel(entry);
    let headline = `${entry.username}`;
    if (entry.isUnlimitedNeed || entry.entryType === 'representative') {
      headline += ' — open for aid (no maximum)';
    } else {
      headline += ` needs $${entry.amountNeeded}`;
    }
    if (entry.hasUnverifiedPending) {
      headline += ' (unverified gifts pending)';
    }
    return {
      userId: entry.userId,
      username: entry.username,
      headline,
      typeLabel
    };
  }

  private entryTypeLabel(entry: ReceptionOrderEntry): string {
    if (entry.entryType === 'survivalThreshold') {
      const monthLabel = formatSurvivalThresholdMonth(entry.year, entry.month);
      return monthLabel ? `Survival threshold · ${monthLabel}` : 'Survival threshold';
    }
    if (entry.entryType === 'catchUp') {
      return 'Catch-up';
    }
    if (entry.entryType === 'representative') {
      return 'Representative';
    }
    if (entry.isEmergencyCycle) {
      return 'Emergency cycle';
    }
    if (entry.isPaybackCycle) {
      return 'Pay-back cycle';
    }
    return 'Cycle';
  }
}