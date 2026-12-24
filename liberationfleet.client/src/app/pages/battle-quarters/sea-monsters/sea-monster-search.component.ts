import { AfterViewInit, Component, ViewChild, inject } from '@angular/core';

import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { PageLayoutComponent, ActionBarButton } from '../../../components/page-layout/page-layout.component';
import { NavigationService } from '../../../services/navigation.service';
import { SeaMonsterService } from '../../../services/sea-monster.service';
import { MonsterMeterComponent } from '../../../components/monster-meter/monster-meter.component';
import {
  SeaMonster,
  SeaMonsterResultsReturnState,
  SEA_MONSTER_MANAGE_BASE,
  TREASURE_MAP_MANAGE_BASE,
  formatMonsterMoney,
  isTreasureMap
} from '../../../models/sea-monster.model';

export interface SeaMonsterCombatNavState {
  targetQueue: number[];
  attackAmount: number;
  returnTo?: string[];
}

const SEARCH_ROUTE = '/app/crew/battle-quarters/sea-monsters';

/** Waits for the restored cards to render before scrolling back to where the user left. */
export function restoreResultsScroll(pageLayout: PageLayoutComponent | undefined, scrollTop: number) {
  setTimeout(() => requestAnimationFrame(() => {
    const el = pageLayout?.scrollElement;
    if (el) {
      el.scrollTop = scrollTop;
    }
  }), 0);
}

@Component({
    selector: 'app-sea-monster-search',
    imports: [FormsModule, PageLayoutComponent, MonsterMeterComponent],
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
    
          @if (!hasResults) {
            <p class="page-note">
              This is where you come to give gifts outside of your usual monthly gift by attacking financial hurdles
              (sea monsters) or sailing toward assets the crew wants to acquire or maintain (treasure maps). Or you can
              record progress on your own. Enter the amount you intend to give and then search for a target. You will
              then be shown the monster(s) and treasure map(s) your gift will be most effective toward.
            </p>
          }
    
          @if (!hasResults) {
            <nav class="monster-nav" aria-label="Monster and treasure actions">
              <button type="button" class="menu-link" (click)="viewAll()">
                <span class="menu-icon-wrap">
                  <i class="fa-solid fa-list menu-icon" aria-hidden="true"></i>
                </span>
                <span class="menu-label">View all</span>
                <i class="fa-solid fa-angle-right menu-chevron" aria-hidden="true"></i>
              </button>
              <button type="button" class="menu-link" (click)="manage()">
                <span class="menu-icon-wrap">
                  <i class="fa-solid fa-dragon menu-icon" aria-hidden="true"></i>
                </span>
                <span class="menu-label">Manage my monsters</span>
                <i class="fa-solid fa-angle-right menu-chevron" aria-hidden="true"></i>
              </button>
              <button type="button" class="menu-link" (click)="manageMaps()">
                <span class="menu-icon-wrap">
                  <i class="fa-solid fa-map menu-icon" aria-hidden="true"></i>
                </span>
                <span class="menu-label">Manage my treasure maps</span>
                <i class="fa-solid fa-angle-right menu-chevron" aria-hidden="true"></i>
              </button>
            </nav>
          }
    
          @if (error) {
            <p class="state-text error">{{ error }}</p>
          }
    
          @if (hasResults) {
            <div class="results">
              @for (monster of results; track trackById($index, monster)) {
                <button
                  type="button"
                  class="monster-card"
                  [class.emergency]="monster.isEmergency"
                  (click)="openCombat(monster)">
                  <div class="monster-main">
                    @if (monster.combatantDisplayName) {
                      <span class="combatant">{{ monster.combatantDisplayName }}</span>
                    }
                    <span class="monster-name">
                      <i class="fa-solid" [class.fa-map]="isTreasureMap(monster)" [class.fa-dragon]="!isTreasureMap(monster)" aria-hidden="true"></i>
                      {{ monster.name }}
                    </span>
                    <app-monster-meter [needed]="monster.amountNeeded" [remaining]="monster.amountRemaining" [kind]="monster.kind"></app-monster-meter>
                    @if (monster.monthlyLootAmount != null) {
                      <span class="monster-meta">
                        {{ isTreasureMap(monster) ? 'Value' : 'Loot' }}: {{ formatMonsterMoney(monster.monthlyLootAmount) }}/month
                      </span>
                    }
                    @if (monster.isEmergency) {
                      <span class="emergency-tag">Emergency</span>
                    }
                  </div>
                  <i class="fa-solid fa-angle-right chevron" aria-hidden="true"></i>
                </button>
              }
            </div>
          }
        </div>
      </app-page-layout>
    `,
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
export class SeaMonsterSearchComponent implements AfterViewInit {
  amount = '';
  error = '';
  searching = false;
  results: SeaMonster[] = [];
  formatMonsterMoney = formatMonsterMoney;
  isTreasureMap = isTreasureMap;
  backButton!: ActionBarButton;
  findButton: ActionBarButton = {
    label: 'Find Target',
    type: 'primary',
    onClick: () => this.findTarget()
  };

  @ViewChild(PageLayoutComponent) pageLayout?: PageLayoutComponent;

  private router = inject(Router);
  private navigation = inject(NavigationService);
  private seaMonsters = inject(SeaMonsterService);
  private restoreScrollTop: number | null = null;

  constructor() {
    this.backButton = this.navigation.createBackButton(['/app/crew/battle-quarters']);
    const navState = this.router.getCurrentNavigation()?.extras.state as SeaMonsterResultsReturnState | undefined
      ?? (history.state as SeaMonsterResultsReturnState | undefined);
    const session = this.seaMonsters.takeResultsSession(SEARCH_ROUTE);
    if (navState?.restoreResults && session) {
      this.amount = session.amount;
      this.results = session.results;
      this.restoreScrollTop = session.scrollTop;
    }
    this.seaMonsters.list().subscribe({
      next: result => void this.seaMonsters.secureMine(result.items ?? [], result.crewId),
      error: () => undefined
    });
  }

  ngAfterViewInit() {
    const scrollTop = this.restoreScrollTop;
    this.restoreScrollTop = null;
    if (scrollTop != null) {
      restoreResultsScroll(this.pageLayout, scrollTop);
    }
  }

  trackById(_: number, monster: SeaMonster): number {
    return monster.id;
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
    this.seaMonsters.saveResultsSession({
      route: SEARCH_ROUTE,
      amount: this.amount,
      results: this.results,
      scrollTop: this.pageLayout?.scrollElement?.scrollTop ?? 0
    });
    const state: SeaMonsterCombatNavState = {
      targetQueue: queue,
      attackAmount: parsed
    };
    void this.router.navigate(
      ['/app/crew/battle-quarters/sea-monsters/combat', monster.id],
      { state }
    );
  }

  viewAll() {
    void this.router.navigate(['/app/crew/battle-quarters/sea-monsters/all']);
  }

  manage() {
    void this.router.navigate([SEA_MONSTER_MANAGE_BASE]);
  }

  manageMaps() {
    void this.router.navigate([TREASURE_MAP_MANAGE_BASE]);
  }
}
