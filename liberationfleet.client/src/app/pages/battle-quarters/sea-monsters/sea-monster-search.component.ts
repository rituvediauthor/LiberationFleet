import { Component, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { PageLayoutComponent, ActionBarButton } from '../../../components/page-layout/page-layout.component';
import { NavigationService } from '../../../services/navigation.service';
import { SeaMonsterService } from '../../../services/sea-monster.service';
import {
  SeaMonster,
  formatMonsterMoney,
  monsterHealthLabel,
  monsterHealthPercent
} from '../../../models/sea-monster.model';

export interface SeaMonsterCombatNavState {
  targetQueue: number[];
  attackAmount: number;
  returnTo?: string[];
}

@Component({
  selector: 'app-sea-monster-search',
  standalone: true,
  imports: [CommonModule, FormsModule, PageLayoutComponent],
  template: `
    <app-page-layout [showFallibleFooter]="false" [backButton]="backButton" [primaryButton]="findButton">
      <div class="search-page">
        <label class="amount-field">
          <span class="field-label">Enter gift amount...</span>
          <input
            type="text"
            inputmode="decimal"
            [(ngModel)]="amount"
            name="amount"
            placeholder="0.00"
            [disabled]="searching" />
        </label>

        <p class="page-note" *ngIf="!hasResults">
          This is where you come to give gifts outside of your usual monthly gift by attacking financial hurdles
          directly. Or you can record progress you have made attacking your own financial hurdles. Enter the amount
          you intend to give and then search for a target. You will then be shown the monster(s) your attack will be
          most effective against.
        </p>

        <nav class="monster-nav" *ngIf="!hasResults" aria-label="Sea monster actions">
          <button type="button" class="menu-link" (click)="viewAll()">
            <span class="menu-icon-wrap">
              <i class="fa-solid fa-list menu-icon" aria-hidden="true"></i>
            </span>
            <span class="menu-label">View all monsters</span>
            <i class="fa-solid fa-angle-right menu-chevron" aria-hidden="true"></i>
          </button>
          <button type="button" class="menu-link" (click)="manage()">
            <span class="menu-icon-wrap">
              <i class="fa-solid fa-dragon menu-icon" aria-hidden="true"></i>
            </span>
            <span class="menu-label">Manage my monsters</span>
            <i class="fa-solid fa-angle-right menu-chevron" aria-hidden="true"></i>
          </button>
        </nav>

        <p *ngIf="error" class="state-text error">{{ error }}</p>

        <div class="results" *ngIf="hasResults">
          <button
            type="button"
            class="monster-card"
            [class.emergency]="monster.isEmergency"
            *ngFor="let monster of results"
            (click)="openCombat(monster)">
            <div class="monster-main">
              <span class="combatant" *ngIf="monster.combatantDisplayName">{{ monster.combatantDisplayName }}</span>
              <span class="monster-name">{{ monster.name }}</span>
              <div class="monster-hp" role="presentation">
                <div class="monster-hp-track">
                  <div class="monster-hp-fill" [style.width.%]="hpPercent(monster)"></div>
                </div>
                <span class="monster-hp-label">
                  <i class="fa-solid fa-heart" aria-hidden="true"></i>
                  {{ hpLabel(monster) }}
                </span>
              </div>
              <span class="monster-meta" *ngIf="monster.monthlyLootAmount != null">
                Loot: {{ formatMonsterMoney(monster.monthlyLootAmount) }}/month
              </span>
              <span class="emergency-tag" *ngIf="monster.isEmergency">Emergency</span>
            </div>
            <i class="fa-solid fa-angle-right chevron" aria-hidden="true"></i>
          </button>
        </div>
      </div>
    </app-page-layout>
  `,
  styleUrls: ['../../../styles/monster-health.css'],
  styles: [`
    .search-page {
      display: flex;
      flex-direction: column;
      gap: 16px;
      width: 100%;
      max-width: var(--lf-content-max-width, 560px);
      margin: 0 auto;
    }
    .page-note {
      margin: 0;
      font-size: 14px;
      color: var(--lf-color-text-secondary);
      line-height: 1.45;
    }
    .amount-field {
      display: flex;
      flex-direction: column;
      gap: 8px;
    }
    .field-label {
      font-size: 14px;
      font-weight: 600;
      color: var(--lf-color-text-body);
    }
    input {
      border: 1px solid var(--lf-color-border);
      border-radius: 10px;
      padding: 12px 14px;
      font-size: 16px;
    }
    .monster-nav {
      display: flex;
      flex-direction: column;
      gap: 10px;
    }
    .menu-link {
      display: flex;
      align-items: center;
      gap: 12px;
      width: 100%;
      padding: 14px 16px;
      border: 1px solid var(--lf-color-border);
      border-radius: 12px;
      background: var(--lf-color-bg-surface);
      text-align: left;
      cursor: pointer;
      color: inherit;
      font: inherit;
    }
    .menu-link:hover {
      border-color: var(--lf-color-accent);
      background: var(--lf-color-accent-soft-bg-alt);
    }
    .menu-icon-wrap {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      width: 28px;
      flex-shrink: 0;
    }
    .menu-icon {
      font-size: 18px;
      color: var(--lf-color-accent);
    }
    .menu-label {
      flex: 1;
      font-size: 16px;
      font-weight: 600;
      color: var(--lf-color-text-body);
    }
    .menu-chevron {
      color: var(--lf-color-text-subtle);
      flex-shrink: 0;
    }
    .results {
      display: flex;
      flex-direction: column;
      gap: 10px;
    }
    .monster-card {
      display: flex;
      align-items: center;
      gap: 12px;
      width: 100%;
      padding: 14px 16px;
      border: 1px solid var(--lf-color-border);
      border-radius: 12px;
      background: var(--lf-color-bg-surface);
      text-align: left;
      cursor: pointer;
    }
    .monster-card.emergency {
      border-color: #b42318;
      background: rgba(180, 35, 24, 0.06);
    }
    .monster-main {
      display: flex;
      flex-direction: column;
      gap: 6px;
      flex: 1;
      min-width: 0;
    }
    .combatant {
      font-size: 12px;
      color: var(--lf-color-text-subtle);
    }
    .monster-name {
      font-size: 16px;
      font-weight: 600;
    }
    .monster-meta {
      font-size: 12px;
      color: var(--lf-color-text-subtle);
    }
    .emergency-tag {
      font-size: 12px;
      font-weight: 700;
      color: #b42318;
    }
    .chevron { color: var(--lf-color-text-subtle); }
    .state-text.error { color: var(--lf-color-danger); font-size: 14px; margin: 0; }
  `]
})
export class SeaMonsterSearchComponent {
  amount = '';
  error = '';
  searching = false;
  results: SeaMonster[] = [];
  formatMonsterMoney = formatMonsterMoney;
  backButton!: ActionBarButton;
  findButton: ActionBarButton = {
    label: 'Find Target',
    type: 'primary',
    onClick: () => this.findTarget()
  };

  private router = inject(Router);
  private navigation = inject(NavigationService);
  private seaMonsters = inject(SeaMonsterService);

  constructor() {
    this.backButton = this.navigation.createBackButton(['/app/crew/battle-quarters']);
  }

  get hasResults(): boolean {
    return this.results.length > 0;
  }

  findTarget() {
    if (this.searching) {
      return;
    }
    const text = this.amount.trim();
    if (!/^\d+(\.\d{1,2})?$/.test(text) || Number(text) <= 0) {
      this.error = 'Enter an amount greater than 0 with at most two decimal places.';
      return;
    }
    this.error = '';
    this.searching = true;
    const parsed = Number(text);
    this.seaMonsters.findTargets(parsed).subscribe({
      next: result => {
        this.searching = false;
        if (!result.success) {
          this.error = result.message || 'Could not find targets.';
          this.results = [];
          return;
        }
        this.results = result.items ?? [];
        if (!this.results.length) {
          this.error = result.message || 'No targets found for that amount.';
        }
      },
      error: err => {
        this.searching = false;
        this.results = [];
        this.error = err?.error?.message || 'Could not find targets.';
      }
    });
  }

  openCombat(monster: SeaMonster) {
    const parsed = Number(this.amount.trim());
    const queue = this.results.map(item => item.id);
    const state: SeaMonsterCombatNavState = {
      targetQueue: queue,
      attackAmount: parsed
    };
    void this.router.navigate(
      ['/app/crew/battle-quarters/sea-monsters/combat', monster.id],
      { state }
    );
  }

  hpPercent(monster: SeaMonster): number {
    return monsterHealthPercent(monster.amountNeeded, monster.amountRemaining);
  }

  hpLabel(monster: SeaMonster): string {
    return monsterHealthLabel(monster.amountNeeded, monster.amountRemaining);
  }

  viewAll() {
    void this.router.navigate(['/app/crew/battle-quarters/sea-monsters/all']);
  }

  manage() {
    void this.router.navigate(['/app/crew/battle-quarters/sea-monsters/manage']);
  }
}
