import { CommonModule } from '@angular/common';
import { Component, OnInit, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { PageLayoutComponent, ActionBarButton } from '../../../components/page-layout/page-layout.component';
import { NavigationService } from '../../../services/navigation.service';
import { CrewmateService } from '../../../services/crewmate.service';
import { ToastService } from '../../../components/toast/toast.component';
import {
  AidSeasonAccounting,
  AidSurvivalThresholdDraft,
  CrewmateAidStatField,
  CrewmateProfile,
  ProposeCrewmateAidStatChangeItem
} from '../../../models/crewmate.model';
import { formatSurvivalThresholdMonth, parseSurvivalThresholdMonth } from '../../../utils/survival-threshold-month.util';

@Component({
    selector: 'app-manage-aid-history',
    imports: [
        CommonModule,
        FormsModule,
        PageLayoutComponent
    ],
    templateUrl: './manage-aid-history.component.html',
    styleUrl: './manage-aid-history.component.css'
})
export class ManageAidHistoryComponent implements OnInit {
  profile: CrewmateProfile | null = null;
  loading = true;
  actionLoading = false;
  errorMessage = '';
  userId = 0;
  backButton!: ActionBarButton;
  primaryButton: ActionBarButton | null = null;

  aidDraft = {
    estimatedMonthlyContribution: '',
    lifetimeContributions: '',
    receptionThisYear: '',
    percentBoost: '',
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
  private toastService = inject(ToastService);

  get canEdit(): boolean {
    return !!this.profile?.canProposeAidStatEdits;
  }

  get canDirectAidStatEdits(): boolean {
    return !!this.profile?.isPlaceholderMember && !!this.profile?.canManagePlaceholders;
  }

  ngOnInit(): void {
    this.userId = Number(this.route.snapshot.paramMap.get('id'));
    this.backButton = this.navigation.createBackButton(['/app/crew/crewmates', String(this.userId)]);

    if (!this.userId) {
      this.loading = false;
      this.errorMessage = 'Invalid crewmate.';
      return;
    }

    this.loadProfile();
  }

  onSaveAidHistory(): void {
    if (!this.profile || this.actionLoading || !this.canEdit) {
      return;
    }

    let changes: ProposeCrewmateAidStatChangeItem[];
    try {
      changes = this.buildAidHistoryChanges();
    } catch (error) {
      this.toastService.error(error instanceof Error ? error.message : 'Invalid aid statistic values.');
      return;
    }

    if (changes.length === 0) {
      this.toastService.error(
        this.canDirectAidStatEdits
          ? 'Change at least one aid history value before saving.'
          : 'Change at least one aid history value before proposing.'
      );
      return;
    }

    this.actionLoading = true;
    this.updateActionButtons();
    this.crewmateService.proposeAidStatChange(this.userId, changes).subscribe({
      next: response => {
        this.actionLoading = false;
        if (!response.success) {
          this.toastService.error(
            response.message
              || (this.canDirectAidStatEdits
                ? 'Failed to save aid history'
                : 'Failed to submit aid history proposal')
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
              ? 'Aid history saved'
              : 'Aid history proposal submitted')
        );
        if (response.proposalId) {
          void this.router.navigate(['/app/crew/proposals', response.proposalId]);
        } else {
          this.loadProfile();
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
              ? 'Failed to save aid history'
              : 'Failed to submit aid history proposal')
        );
        this.updateActionButtons();
      }
    });
  }

  private loadProfile(): void {
    this.loading = true;
    this.errorMessage = '';

    this.crewmateService.getCrewmateProfile(this.userId).subscribe({
      next: response => {
        if (!response.success || !response.profile) {
          this.profile = null;
          this.errorMessage = response.message || 'Failed to load crewmate profile';
          this.primaryButton = null;
        } else {
          this.profile = response.profile;
          this.syncAidDraftFromProfile();
          this.updateActionButtons();
        }
        this.loading = false;
      },
      error: () => {
        this.loading = false;
        this.errorMessage = 'Failed to load crewmate profile';
        this.toastService.error(this.errorMessage);
      }
    });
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
      onClick: () => this.onSaveAidHistory()
    };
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
      estimatedMonthlyContribution: money(this.profile.estimatedMonthlyContribution),
      lifetimeContributions: money(this.profile.lifetimeContributions),
      receptionThisYear: money(this.profile.receptionThisYear),
      percentBoost: this.profile.percentBoost == null ? '' : String(this.profile.percentBoost),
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

  private buildAidHistoryChanges(): ProposeCrewmateAidStatChangeItem[] {
    if (!this.profile) {
      return [];
    }

    const changes: ProposeCrewmateAidStatChangeItem[] = [];
    const pushIfChanged = (
      field: CrewmateAidStatField,
      draft: string | number | null | undefined,
      current: number | null | undefined,
      options?: { integer?: boolean }
    ) => {
      const trimmed = String(draft ?? '').trim();
      if (!trimmed) {
        return;
      }

      const next = Number(trimmed);
      if (!Number.isFinite(next) || next < 0) {
        throw new Error(`Enter a valid non-negative value for ${field}.`);
      }

      if (options?.integer && !Number.isInteger(next)) {
        throw new Error('Percent boost must be a whole number.');
      }

      const currentValue = current ?? null;
      if (currentValue !== null && Math.abs(currentValue - next) < 0.0001) {
        return;
      }

      changes.push({
        field,
        newValue: options?.integer ? String(Math.round(next)) : next.toFixed(2)
      });
    };

    pushIfChanged(
      'EstimatedMonthlyContribution',
      this.aidDraft.estimatedMonthlyContribution,
      this.profile.estimatedMonthlyContribution
    );
    pushIfChanged(
      'LifetimeContributions',
      this.aidDraft.lifetimeContributions,
      this.profile.lifetimeContributions
    );
    pushIfChanged(
      'ReceptionThisYear',
      this.aidDraft.receptionThisYear,
      this.profile.receptionThisYear
    );
    pushIfChanged(
      'PercentBoost',
      this.aidDraft.percentBoost,
      this.profile.percentBoost,
      { integer: true }
    );

    const seasonAccounting = this.buildSeasonAccountingPayload();
    if (this.seasonAccountingChanged(seasonAccounting)) {
      changes.push({
        field: 'SeasonAccounting',
        newValue: JSON.stringify(seasonAccounting)
      });
    }

    return changes;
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
      if (!Number.isInteger(order) || order < 1) {
        throw new Error(`Survival threshold #${index + 1}: order must be a whole number of 1 or greater.`);
      }

      const parsedMonth = parseSurvivalThresholdMonth(row.monthLabel)
        ?? (row.year != null && row.month != null ? { year: row.year, month: row.month } : null);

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
      autoJoinSeasonOnStart: this.profile?.seasonStarted
        ? !!this.profile.autoJoinSeasonOnStart
        : !!this.aidDraft.autoJoinSeasonOnStart,
      survivalThresholds,
      removedThresholdIds: [...this.aidDraft.removedThresholdIds]
    };
  }

  private seasonAccountingChanged(next: AidSeasonAccounting): boolean {
    const current = this.profile?.seasonAccounting;
    if (!current) {
      return true;
    }

    return !!current.autoJoinSeasonOnStart !== next.autoJoinSeasonOnStart;
  }
}
