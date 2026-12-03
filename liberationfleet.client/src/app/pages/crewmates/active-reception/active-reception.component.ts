import { CommonModule } from '@angular/common';
import { Component, OnInit, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { PageLayoutComponent, ActionBarButton } from '../../../components/page-layout/page-layout.component';
import { NavigationService } from '../../../services/navigation.service';
import { CrewmateService } from '../../../services/crewmate.service';
import { GiftService } from '../../../services/gift.service';
import { ToastService } from '../../../components/toast/toast.component';
import {
  AidSeasonAccounting,
  AidSurvivalThresholdDraft,
  CrewmateProfile
} from '../../../models/crewmate.model';
import { ReceptionOrderEntry } from '../../../models/gift.model';
import {
  currentSurvivalThresholdMonth,
  formatSurvivalThresholdMonth,
  parseSurvivalThresholdMonth
} from '../../../utils/survival-threshold-month.util';

@Component({
  selector: 'app-active-reception',
  standalone: true,
  imports: [CommonModule, FormsModule, PageLayoutComponent],
  templateUrl: './active-reception.component.html',
  styleUrl: './active-reception.component.css'
})
export class ActiveReceptionComponent implements OnInit {
  profile: CrewmateProfile | null = null;
  receptionEntries: ReceptionOrderEntry[] = [];
  loading = true;
  actionLoading = false;
  errorMessage = '';
  userId = 0;
  backButton!: ActionBarButton;
  primaryButton: ActionBarButton | null = null;

  aidDraft = {
    cycleReceived: '',
    cycleAmountToBeReceived: '',
    hasActiveCycle: false,
    receptionOrder: '',
    autoJoinSeasonOnStart: false,
    survivalThresholds: [] as AidSurvivalThresholdDraft[],
    removedThresholdIds: [] as number[]
  };

  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private navigation = inject(NavigationService);
  private crewmateService = inject(CrewmateService);
  private giftService = inject(GiftService);
  private toastService = inject(ToastService);

  get canEdit(): boolean {
    return !!this.profile?.canProposeAidStatEdits;
  }

  get canDirectAidStatEdits(): boolean {
    return !!this.profile?.isPlaceholderMember && !!this.profile?.canManagePlaceholders;
  }

  get showCycleCard(): boolean {
    if (!this.profile) {
      return false;
    }

    if (this.profile.canProposeAidStatEdits) {
      return !!this.profile.seasonStarted
        || !!this.profile.hasAidStatDraft
        || !!this.aidDraft.hasActiveCycle
        || Number(this.aidDraft.cycleReceived) > 0
        || Number(this.aidDraft.cycleAmountToBeReceived) > 0;
    }

    return !!this.profile.hasActiveCycle
      || (!!this.profile.seasonStarted && this.profile.cycleCompleted === false);
  }

  get activeThresholdRows(): AidSurvivalThresholdDraft[] {
    return this.aidDraft.survivalThresholds.filter(row => {
      const remaining = Number(row.amountRemaining) || 0;
      const received = Number(row.amountReceived) || 0;
      const pending = Number(row.pendingAmount) || 0;
      return remaining > 0 || received > 0 || pending > 0 || this.profile?.canProposeAidStatEdits;
    });
  }

  get derivedSurvivalReceived(): number {
    return this.aidDraft.survivalThresholds.reduce((sum, row) => {
      return sum + Math.max(0, Number(row.amountReceived) || 0);
    }, 0);
  }

  get derivedTotalReception(): number {
    const cycle = Number(String(this.aidDraft.cycleReceived ?? '').trim() || '0') || 0;
    return cycle + this.derivedSurvivalReceived;
  }

  ngOnInit(): void {
    this.userId = Number(this.route.snapshot.paramMap.get('id'));
    this.backButton = this.navigation.createBackButton(['/app/crew/crewmates', String(this.userId)]);

    if (!this.userId) {
      this.loading = false;
      this.errorMessage = 'Invalid crewmate.';
      return;
    }

    this.loadAll();
  }

  entryTypeLabel(entry: ReceptionOrderEntry): string {
    if (entry.entryType === 'survivalThreshold') {
      const monthLabel = formatSurvivalThresholdMonth(entry.year, entry.month);
      return monthLabel ? `Survival threshold · ${monthLabel}` : 'Survival threshold';
    }
    if (entry.entryType === 'catchUp') {
      return 'Catch-up';
    }
    if (entry.entryType === 'representative') {
      return 'Representative / split';
    }
    if (entry.isEmergencyCycle) {
      return 'Emergency request';
    }
    if (entry.isPaybackCycle) {
      return 'Pay-back cycle';
    }
    return 'Cycle';
  }

  entryNeedLabel(entry: ReceptionOrderEntry): string {
    if (entry.isUnlimitedNeed || entry.entryType === 'representative') {
      return 'No maximum';
    }
    return `Needs $${entry.amountNeeded}`;
  }

  thresholdOpenNeed(row: AidSurvivalThresholdDraft): number {
    return Math.max(0, (Number(row.amountRemaining) || 0) - (Number(row.pendingAmount) || 0));
  }

  thresholdHasPending(row: AidSurvivalThresholdDraft): boolean {
    return (Number(row.pendingAmount) || 0) > 0;
  }

  onThresholdReceivedChange(row: AidSurvivalThresholdDraft, value: number | string): void {
    const received = Math.max(0, Number(value) || 0);
    const remaining = Math.max(0, Number(row.amountRemaining) || 0);
    row.amountReceived = received;
    row.thresholdAmount = received + remaining;
  }

  onThresholdToBeReceivedChange(row: AidSurvivalThresholdDraft, value: number | string): void {
    const remaining = Math.max(0, Number(value) || 0);
    const received = Math.max(0, Number(row.amountReceived) || 0);
    row.amountRemaining = remaining;
    row.amountReceived = received;
    row.thresholdAmount = received + remaining;
  }

  addSurvivalThresholdRow(): void {
    const maxOrder = this.aidDraft.survivalThresholds.reduce(
      (max, row) => Math.max(max, Number(row.order) || 0),
      0
    );
    const month = currentSurvivalThresholdMonth();
    this.aidDraft.survivalThresholds = [
      ...this.aidDraft.survivalThresholds,
      {
        id: null,
        thresholdAmount: 0,
        amountRemaining: 0,
        amountReceived: 0,
        order: maxOrder + 1,
        year: month.year,
        month: month.month,
        monthLabel: formatSurvivalThresholdMonth(month.year, month.month)
      }
    ];
  }

  onThresholdMonthLabelChange(row: AidSurvivalThresholdDraft, value: string): void {
    row.monthLabel = value;
    const parsed = parseSurvivalThresholdMonth(value);
    row.year = parsed?.year ?? null;
    row.month = parsed?.month ?? null;
  }

  removeSurvivalThresholdRow(index: number): void {
    const row = this.aidDraft.survivalThresholds[index];
    if (!row) {
      return;
    }

    if (row.id != null) {
      this.aidDraft.removedThresholdIds = [...this.aidDraft.removedThresholdIds, row.id];
    }

    this.aidDraft.survivalThresholds = this.aidDraft.survivalThresholds.filter((_, i) => i !== index);
  }

  onSave(): void {
    if (!this.profile || this.actionLoading || !this.canEdit) {
      return;
    }

    let seasonAccounting: AidSeasonAccounting;
    try {
      seasonAccounting = this.buildSeasonAccountingPayload();
    } catch (error) {
      this.toastService.error(error instanceof Error ? error.message : 'Invalid aid statistic values.');
      return;
    }

    if (!this.seasonAccountingChanged(seasonAccounting)) {
      this.toastService.error(
        this.canDirectAidStatEdits
          ? 'Change at least one active reception value before saving.'
          : 'Change at least one active reception value before proposing.'
      );
      return;
    }

    this.actionLoading = true;
    this.updateActionButtons();
    this.crewmateService.proposeAidStatChange(this.userId, [
      { field: 'SeasonAccounting', newValue: JSON.stringify(seasonAccounting) }
    ]).subscribe({
      next: response => {
        this.actionLoading = false;
        if (!response.success) {
          this.toastService.error(
            response.message
              || (this.canDirectAidStatEdits
                ? 'Failed to save active reception changes'
                : 'Failed to submit active reception proposal')
          );
          if (response.proposalId) {
            void this.router.navigate(['/app/crew/proposals', response.proposalId]);
          }
          this.updateActionButtons();
          return;
        }

        this.toastService.success(
          response.message
            || (this.canDirectAidStatEdits
              ? 'Active reception changes saved'
              : 'Active reception proposal submitted')
        );
        if (response.proposalId) {
          void this.router.navigate(['/app/crew/proposals', response.proposalId]);
        } else {
          this.loadAll();
        }
      },
      error: err => {
        this.actionLoading = false;
        const apiMessage =
          err?.error?.message
          || err?.error?.Message
          || (typeof err?.error === 'string' ? err.error : null);
        this.toastService.error(
          apiMessage
            || (this.canDirectAidStatEdits
              ? 'Failed to save active reception changes'
              : 'Failed to submit active reception proposal')
        );
        this.updateActionButtons();
      }
    });
  }

  private loadAll(): void {
    this.loading = true;
    this.errorMessage = '';

    this.crewmateService.getCrewmateProfile(this.userId).subscribe({
      next: response => {
        if (!response.success || !response.profile) {
          this.profile = null;
          this.errorMessage = response.message || 'Failed to load crewmate profile';
          this.primaryButton = null;
          this.loading = false;
          return;
        }

        this.profile = response.profile;
        this.syncAidDraftFromProfile();
        this.updateActionButtons();
        this.loadReceptionEntries();
      },
      error: () => {
        this.loading = false;
        this.errorMessage = 'Failed to load crewmate profile';
        this.toastService.error(this.errorMessage);
      }
    });
  }

  private loadReceptionEntries(): void {
    this.giftService.getReceptionOrder(100).subscribe({
      next: entries => {
        this.receptionEntries = (entries ?? []).filter(entry => entry.userId === this.userId);
        this.loading = false;
      },
      error: () => {
        this.receptionEntries = [];
        this.loading = false;
      }
    });
  }

  private syncAidDraftFromProfile(): void {
    if (!this.profile) {
      return;
    }

    const money = (value: number | null | undefined) => value == null ? '' : String(value);
    const accounting = this.profile.seasonAccounting;
    const cycleReceived = accounting?.cycleReceived ?? this.profile.cycleReceived ?? 0;
    const cycleCap = accounting?.cycleCap ?? null;
    const cycleToBeReceived = cycleCap != null
      ? Math.max(0, cycleCap - cycleReceived)
      : 0;

    this.aidDraft = {
      cycleReceived: money(cycleReceived),
      cycleAmountToBeReceived: money(cycleToBeReceived),
      hasActiveCycle: !!(accounting?.hasActiveCycle ?? this.profile.hasActiveCycle),
      receptionOrder: accounting?.receptionOrder != null
        ? String(accounting.receptionOrder)
        : (this.profile.receptionOrder != null ? String(this.profile.receptionOrder) : ''),
      autoJoinSeasonOnStart: !!(accounting?.autoJoinSeasonOnStart ?? this.profile.autoJoinSeasonOnStart),
      survivalThresholds: (accounting?.survivalThresholds ?? []).map((row, index) => {
        const thresholdAmount = row.thresholdAmount ?? 0;
        const amountRemaining = row.amountRemaining ?? 0;
        const year = row.year ?? null;
        const month = row.month ?? null;
        return {
          id: row.id ?? null,
          thresholdAmount,
          amountRemaining,
          amountReceived: Math.max(0, thresholdAmount - amountRemaining),
          pendingAmount: Math.max(0, Number(row.pendingAmount) || 0),
          order: row.order ?? index + 1,
          year,
          month,
          monthLabel: formatSurvivalThresholdMonth(year, month)
        };
      }),
      removedThresholdIds: []
    };
  }

  private updateActionButtons(): void {
    if (!this.canEdit) {
      this.primaryButton = null;
      return;
    }

    this.primaryButton = {
      label: this.canDirectAidStatEdits ? 'Save' : 'Propose changes',
      type: 'primary',
      disabled: this.actionLoading,
      onClick: () => this.onSave()
    };
  }

  private buildSeasonAccountingPayload(): AidSeasonAccounting {
    const cycleReceived = Number(String(this.aidDraft.cycleReceived ?? '').trim() || '0');
    if (!Number.isFinite(cycleReceived) || cycleReceived < 0) {
      throw new Error('Enter a valid non-negative cycle amount received.');
    }

    const cycleToBeReceived = Number(String(this.aidDraft.cycleAmountToBeReceived ?? '').trim() || '0');
    if (!Number.isFinite(cycleToBeReceived) || cycleToBeReceived < 0) {
      throw new Error('Enter a valid non-negative cycle amount to be received.');
    }

    const cycleCap = cycleReceived + cycleToBeReceived;

    let receptionOrder: number | null = null;
    const orderRaw = String(this.aidDraft.receptionOrder ?? '').trim();
    if (orderRaw) {
      receptionOrder = Number(orderRaw);
      if (!Number.isInteger(receptionOrder) || receptionOrder < 1) {
        throw new Error('Reception order must be a whole number of 1 or greater.');
      }
    }

    const survivalThresholds = this.aidDraft.survivalThresholds.map((row, index) => {
      const amountReceived = Math.max(0, Number(row.amountReceived) || 0);
      const amountRemaining = Math.max(0, Number(row.amountRemaining) || 0);
      const thresholdAmount = amountReceived + amountRemaining;
      const order = Number(row.order);
      if (!Number.isFinite(amountReceived) || amountReceived < 0) {
        throw new Error('Survival threshold amounts received must be non-negative.');
      }
      if (!Number.isFinite(amountRemaining) || amountRemaining < 0) {
        throw new Error('Survival threshold amounts to be received must be non-negative.');
      }
      if (!Number.isInteger(order) || order < 1) {
        throw new Error(`Survival threshold #${index + 1}: order must be a whole number of 1 or greater.`);
      }

      const parsedMonth = parseSurvivalThresholdMonth(row.monthLabel)
        ?? (row.year != null && row.month != null ? { year: row.year, month: row.month } : null);
      if (row.monthLabel?.trim() && !parsedMonth) {
        throw new Error(`Survival threshold #${index + 1}: month must be MM/YYYY.`);
      }

      return {
        id: row.id ?? null,
        thresholdAmount,
        amountRemaining,
        order,
        year: parsedMonth?.year ?? null,
        month: parsedMonth?.month ?? null
      };
    });

    return {
      cycleReceived,
      cycleCap,
      hasActiveCycle: !!this.aidDraft.hasActiveCycle,
      receptionOrder,
      autoJoinSeasonOnStart: !!this.profile?.autoJoinSeasonOnStart,
      survivalThresholds,
      removedThresholdIds: [...this.aidDraft.removedThresholdIds]
    };
  }

  private seasonAccountingChanged(next: AidSeasonAccounting): boolean {
    const current = this.profile?.seasonAccounting;
    if (!current) {
      return true;
    }

    if (Math.abs((current.cycleReceived ?? 0) - next.cycleReceived) >= 0.0001) {
      return true;
    }

    const currentCap = current.cycleCap ?? null;
    const nextCap = next.cycleCap ?? null;
    if (currentCap == null && nextCap != null && nextCap > 0) {
      return true;
    }
    if (currentCap != null && nextCap != null && Math.abs(currentCap - nextCap) >= 0.0001) {
      return true;
    }
    if (!!current.hasActiveCycle !== next.hasActiveCycle) {
      return true;
    }
    if ((current.receptionOrder ?? null) !== (next.receptionOrder ?? null)) {
      return true;
    }
    if ((next.removedThresholdIds?.length ?? 0) > 0) {
      return true;
    }

    const currentRows = current.survivalThresholds ?? [];
    if (currentRows.length !== next.survivalThresholds.length) {
      return true;
    }

    for (let i = 0; i < next.survivalThresholds.length; i++) {
      const a = currentRows[i];
      const b = next.survivalThresholds[i];
      if ((a?.id ?? null) !== (b.id ?? null)) {
        return true;
      }
      if (Math.abs((a?.amountRemaining ?? 0) - b.amountRemaining) >= 0.0001) {
        return true;
      }
      if (Math.abs((a?.thresholdAmount ?? 0) - b.thresholdAmount) >= 0.0001) {
        return true;
      }
      if ((a?.order ?? i + 1) !== b.order) {
        return true;
      }
      if ((a?.year ?? null) !== (b.year ?? null) || (a?.month ?? null) !== (b.month ?? null)) {
        return true;
      }
    }

    return false;
  }
}
