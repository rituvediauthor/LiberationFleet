import { Component, OnInit, inject } from '@angular/core';

import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { forkJoin, of } from 'rxjs';
import { catchError } from 'rxjs/operators';
import { PageLayoutComponent, ActionBarButton } from '../../../components/page-layout/page-layout.component';
import { CopyTextButtonComponent } from '../../../components/copy-text-button/copy-text-button.component';
import { NavigationService } from '../../../services/navigation.service';
import { SeaMonsterService } from '../../../services/sea-monster.service';
import { ProfileService } from '../../../services/profile.service';
import { CrewmateService } from '../../../services/crewmate.service';
import { ToastService } from '../../../components/toast/toast.component';
import { MonsterMeterComponent } from '../../../components/monster-meter/monster-meter.component';
import { SeaMonster, SeaMonsterResultsReturnState, formatMonsterMoney, isTreasureMap } from '../../../models/sea-monster.model';
import { CrewmatePaymentPlatform } from '../../../models/crewmate.model';
import { SeaMonsterCombatNavState } from './sea-monster-search.component';

@Component({
    selector: 'app-sea-monster-combat',
    imports: [FormsModule, PageLayoutComponent, CopyTextButtonComponent, MonsterMeterComponent],
    template: `
    <app-page-layout
      [showFallibleFooter]="false"
      [backButton]="backButton"
      [primaryButton]="attackButton"
      [parentTab]="treasure ? 'crew' : null"
      [locationHeader]="treasure ? 'Voyage to Treasure' : null">
      @if (!loading && monster) {
        <div class="combat-page">
          @if (monster.combatantDisplayName) {
            <p class="combatant">{{ monster.combatantDisplayName }}</p>
          }
          <h1 class="monster-title">{{ monster.name }}</h1>
          @if (monster.description) {
            <p class="description">{{ monster.description }}</p>
          }
          @if (monster.isEmergency) {
            <p class="emergency-tag">Emergency {{ treasure ? 'treasure map' : 'monster' }}</p>
          }
          <app-monster-meter
            [needed]="monster.amountNeeded"
            [remaining]="monster.amountRemaining"
            [kind]="monster.kind"
            [announce]="true">
          </app-monster-meter>
          @if (lootLine) {
            <p class="loot-line">{{ lootLine }}</p>
          }
          <label class="field">
            <span>{{ treasure ? 'Voyage' : 'Attack' }} amount ($)</span>
            <input type="text" inputmode="decimal" [(ngModel)]="amount" name="amount" [disabled]="attacking" />
            <span class="hint">The amount of money you sent to this crewmate</span>
          </label>
          @if (!isSelfMonster) {
            <div class="platforms">
              <p class="platforms-title">Recipient payment platforms</p>
              @for (p of recipientPlatforms; track p) {
                <div class="platform-row">
                  <span class="platform-name">{{ p.platformName }}</span>
                  <span class="platform-handle">{{ p.handle || '—' }}</span>
                  @if (p.handle) {
                    <app-copy-text-button
                      [value]="p.handle"
                      label="payment handle">
                    </app-copy-text-button>
                  }
                </div>
              }
              @if (!recipientPlatforms.length) {
                <p class="hint">No payment handles shared for this crewmate.</p>
              }
              @if (recipientPlatforms.length) {
                <label class="field">
                  <span>Platform used for this {{ treasure ? 'voyage' : 'attack' }}</span>
                  <select [(ngModel)]="platformId" name="platformId" [disabled]="attacking">
                    <option [ngValue]="''">Select platform</option>
                    @for (p of recipientPlatforms; track p) {
                      <option [ngValue]="p.platformId">{{ p.platformName }}</option>
                    }
                  </select>
                </label>
              }
            </div>
          }
          @if (isSelfMonster) {
            <p class="hint">
              Recording progress on your own {{ treasure ? 'treasure map' : 'monster' }}. This appears in the battle log but does not count as a crew contribution.
            </p>
          }
          @if (error) {
            <p class="state-text error">{{ error }}</p>
          }
        </div>
      }
      @if (loading) {
        <p class="state-text">Loading target…</p>
      }
      @if (!loading && loadError) {
        <p class="state-text error">{{ loadError }}</p>
      }
    </app-page-layout>
    `,
    styleUrls: ['./sea-monster-combat.component.css']
})
export class SeaMonsterCombatComponent implements OnInit {
  loading = true;
  loadError = '';
  error = '';
  attacking = false;
  monster: SeaMonster | null = null;
  recipientPlatforms: CrewmatePaymentPlatform[] = [];
  amount = '';
  platformId: number | '' = '';
  currentUserId = 0;
  targetQueue: number[] = [];
  returnTo: string[] = ['/app/crew/battle-quarters/sea-monsters'];
  backButton!: ActionBarButton;
  attackButton: ActionBarButton = {
    label: 'Attack',
    type: 'primary',
    onClick: () => this.attack()
  };

  private monsterId = 0;
  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private navigation = inject(NavigationService);
  private seaMonsters = inject(SeaMonsterService);
  private profileService = inject(ProfileService);
  private crewmateService = inject(CrewmateService);
  private toast = inject(ToastService);

  ngOnInit() {
    this.monsterId = Number(this.route.snapshot.paramMap.get('id'));
    const navState = this.router.getCurrentNavigation()?.extras.state as SeaMonsterCombatNavState | undefined
      ?? (history.state as SeaMonsterCombatNavState | undefined);
    if (navState?.targetQueue?.length) {
      this.targetQueue = navState.targetQueue;
    }
    if (navState?.attackAmount != null) {
      this.amount = String(navState.attackAmount);
    }
    if (navState?.returnTo?.length) {
      this.returnTo = navState.returnTo;
    }

    this.backButton = this.navigation.createBackButton(this.returnTo);

    forkJoin({
      profile: this.profileService.getProfile(),
      crew: this.seaMonsters.listCrew(true),
      mine: this.seaMonsters.list()
    }).subscribe({
      next: ({ profile, crew, mine }) => {
        this.currentUserId = profile.id;
        const crewItems = crew.success ? (crew.items ?? []) : [];
        const mineItems = mine.success ? (mine.items ?? []).filter(m => !m.isVanquished) : [];
        this.monster =
          crewItems.find(item => item.id === this.monsterId)
          ?? mineItems.find(item => item.id === this.monsterId)
          ?? null;
        if (!this.monster) {
          this.loadError = 'Target not found, or already vanquished or claimed.';
          this.loading = false;
          return;
        }
        if (this.treasure) {
          this.attackButton = { ...this.attackButton, label: 'Voyage' };
        }
        if (!this.amount) {
          this.amount = String(this.monster.amountRemaining);
        }
        if (!this.targetQueue.length) {
          this.targetQueue = [this.monster.id];
        }

        if (this.isSelfMonster) {
          this.loading = false;
          return;
        }

        this.crewmateService.getCrewmateProfile(this.monster.userId).pipe(
          catchError(() => of(null))
        ).subscribe({
          next: response => {
            this.recipientPlatforms = response?.profile?.paymentPlatforms ?? [];
            this.loading = false;
          }
        });
      },
      error: () => {
        this.loadError = 'Failed to load combat details.';
        this.loading = false;
      }
    });
  }

  get isSelfMonster(): boolean {
    return !!this.monster?.userId && this.monster.userId === this.currentUserId;
  }

  get treasure(): boolean {
    return isTreasureMap(this.monster);
  }

  get lootLine(): string | null {
    const loot = this.monster?.monthlyLootAmount;
    if (loot == null || loot <= 0) {
      return null;
    }
    return `${this.treasure ? 'Value' : 'Loot'}: ${formatMonsterMoney(loot)}/month`;
  }

  attack() {
    if (!this.monster || this.attacking) {
      return;
    }
    const text = this.amount.trim();
    if (!/^\d+(\.\d{1,2})?$/.test(text) || Number(text) <= 0) {
      this.error = `Enter a valid ${this.treasure ? 'voyage' : 'attack'} amount.`;
      return;
    }
    const parsed = Number(text);
    if (parsed > this.monster.amountRemaining) {
      this.error = this.treasure
        ? 'Voyage cannot exceed what the treasure map still needs.'
        : 'Attack cannot exceed remaining health.';
      return;
    }
    if (!this.isSelfMonster && !this.platformId) {
      this.error = 'Select a payment platform.';
      return;
    }

    this.attacking = true;
    this.error = '';
    this.seaMonsters.attack(this.monster.id, {
      amount: parsed,
      crewPaymentPlatformId: this.isSelfMonster ? null : Number(this.platformId)
    }).subscribe({
      next: result => {
        this.attacking = false;
        if (!result.success) {
          this.error = result.message;
          return;
        }
        this.toast.success(result.message || (this.treasure ? 'Voyage recorded.' : 'Monster attacked.'));
        const updated = result.monster;
        if (updated && !updated.isVanquished && updated.amountRemaining > 0) {
          this.seaMonsters.applyProgress(updated);
          const state: SeaMonsterResultsReturnState = { restoreResults: true };
          void this.router.navigate(this.returnTo, { state });
          return;
        }
        this.goToNextTarget();
      },
      error: err => {
        this.attacking = false;
        this.error = err?.error?.message || (this.treasure ? 'Voyage failed.' : 'Attack failed.');
      }
    });
  }

  private goToNextTarget() {
    const remaining = this.targetQueue.filter(id => id !== this.monsterId);
    if (!remaining.length) {
      void this.router.navigate(this.returnTo);
      return;
    }
    const nextId = remaining[0];
    const state: SeaMonsterCombatNavState = {
      targetQueue: remaining,
      attackAmount: Number(this.amount) || 0,
      returnTo: this.returnTo
    };
    void this.router.navigate(['/app/crew/battle-quarters/sea-monsters/combat', nextId], { state });
  }
}
