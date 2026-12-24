import { AfterViewInit, Component, inject, OnInit, ViewChild } from '@angular/core';

import { Router } from '@angular/router';
import { PageLayoutComponent, ActionBarButton } from '../../../components/page-layout/page-layout.component';
import { NavigationService } from '../../../services/navigation.service';
import { SeaMonsterService } from '../../../services/sea-monster.service';
import { MonsterMeterComponent } from '../../../components/monster-meter/monster-meter.component';
import { SeaMonster, SeaMonsterResultsReturnState, formatMonsterMoney, isTreasureMap } from '../../../models/sea-monster.model';
import { SeaMonsterCombatNavState, restoreResultsScroll } from './sea-monster-search.component';

const SEARCH_BASE = '/app/crew/battle-quarters/sea-monsters';
const ALL_ROUTE = `${SEARCH_BASE}/all`;

@Component({
    selector: 'app-sea-monster-all',
    imports: [PageLayoutComponent, MonsterMeterComponent],
    template: `
    <app-page-layout [backButton]="backButton">
      <div class="all-page">
        @if (loading) {
          <p class="state-text">Loading crew monsters and treasure maps...</p>
        }
        @if (!loading && error) {
          <p class="state-text error">{{ error }}</p>
        }
        @for (monster of monsters; track trackById($index, monster)) {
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
              @if (monster.isEmergency) {
                <span class="emergency-tag">Emergency</span>
              }
              <app-monster-meter [needed]="monster.amountNeeded" [remaining]="monster.amountRemaining" [kind]="monster.kind"></app-monster-meter>
              <span class="monster-remaining">
                {{ formatMonsterMoney(monster.amountRemaining) }} {{ isTreasureMap(monster) ? 'to go' : 'remaining' }}
              </span>
              @if (monster.monthlyLootAmount != null) {
                <span class="monster-meta">
                  {{ isTreasureMap(monster) ? 'Value' : 'Loot' }}: {{ formatMonsterMoney(monster.monthlyLootAmount) }}/month
                </span>
              }
            </div>
            <i class="fa-solid fa-angle-right chevron" aria-hidden="true"></i>
          </button>
        }
        @if (!loading && !error && !monsters.length) {
          <p class="state-text">No active crew monsters or treasure maps right now.</p>
        }
      </div>
    </app-page-layout>
    `,
    styleUrls: ['./sea-monster-all.component.css']
})
export class SeaMonsterAllComponent implements OnInit, AfterViewInit {
  @ViewChild(PageLayoutComponent) pageLayout?: PageLayoutComponent;

  loading = true;
  private restoreScrollTop: number | null = null;
  error = '';
  monsters: SeaMonster[] = [];
  backButton!: ActionBarButton;
  formatMonsterMoney = formatMonsterMoney;
  isTreasureMap = isTreasureMap;

  private router = inject(Router);
  private navigation = inject(NavigationService);
  private seaMonsters = inject(SeaMonsterService);

  ngOnInit() {
    this.backButton = this.navigation.createBackButton([SEARCH_BASE]);
    const navState = this.router.getCurrentNavigation()?.extras.state as SeaMonsterResultsReturnState | undefined
      ?? (history.state as SeaMonsterResultsReturnState | undefined);
    const session = this.seaMonsters.takeResultsSession(ALL_ROUTE);
    if (navState?.restoreResults && session) {
      this.monsters = session.results;
      this.loading = false;
      this.restoreScrollTop = session.scrollTop;
    }
    this.seaMonsters.listCrew(true).subscribe({
      next: result => {
        if (!result.success) {
          this.error = result.message || 'Failed to load monsters and treasure maps.';
          this.loading = false;
          return;
        }
        this.monsters = result.items ?? [];
        this.loading = false;
      },
      error: () => {
        this.error = 'Failed to load crew monsters and treasure maps';
        this.loading = false;
      }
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

  openCombat(monster: SeaMonster) {
    this.seaMonsters.saveResultsSession({
      route: ALL_ROUTE,
      amount: '',
      results: this.monsters,
      scrollTop: this.pageLayout?.scrollElement?.scrollTop ?? 0
    });
    const state: SeaMonsterCombatNavState = {
      targetQueue: [monster.id],
      attackAmount: monster.amountRemaining,
      returnTo: [ALL_ROUTE]
    };
    void this.router.navigate([`${SEARCH_BASE}/combat`, monster.id], { state });
  }
}