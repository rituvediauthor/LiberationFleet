import { Component, inject, OnInit } from '@angular/core';

import { ActivatedRoute, Router } from '@angular/router';
import { PageLayoutComponent, ActionBarButton } from '../../../components/page-layout/page-layout.component';
import { MonsterMeterComponent } from '../../../components/monster-meter/monster-meter.component';
import { NavigationService } from '../../../services/navigation.service';
import { SeaMonsterService } from '../../../services/sea-monster.service';
import {
  SeaMonster,
  SeaMonsterKind,
  formatMonsterMoney,
  isTreasureMap,
  manageBaseFor,
  routeKind
} from '../../../models/sea-monster.model';

@Component({
    selector: 'app-sea-monster-list',
    imports: [PageLayoutComponent, MonsterMeterComponent],
    template: `
    <app-page-layout [backButton]="backButton" [primaryButton]="reportButton">
      <div class="monster-page">
        @if (loading) {
          <p class="state-text">Loading {{ plural }}...</p>
        }
        @if (!loading && error) {
          <p class="state-text error">{{ error }}</p>
        }
        @if (!loading && !error) {
          <button type="button" class="menu-link" (click)="vanquished()">
            <span class="menu-icon-wrap">
              <i class="fa-solid menu-icon" [class.fa-skull-crossbones]="!treasure" [class.fa-gem]="treasure" aria-hidden="true"></i>
            </span>
            <span class="menu-label">{{ treasure ? 'Claimed Treasure' : 'Vanquished Monsters' }}</span>
            <i class="fa-solid fa-angle-right menu-chevron" aria-hidden="true"></i>
          </button>
        }
        @for (monster of active; track monster) {
          <button
            type="button"
            class="monster-card"
            [class.emergency]="monster.isEmergency"
            (click)="edit(monster)">
            <span class="monster-main">
              <span class="monster-name">{{ monster.name }}</span>
              <app-monster-meter [needed]="monster.amountNeeded" [remaining]="monster.amountRemaining" [kind]="kind"></app-monster-meter>
              @if (monster.monthlyLootAmount != null) {
                <span class="monster-meta">
                  {{ treasure ? 'Value' : 'Loot' }}: {{ formatMonsterMoney(monster.monthlyLootAmount) }}/month
                </span>
              }
              @if (monster.isEmergency) {
                <span class="emergency-tag">Emergency</span>
              }
            </span>
            <i class="fa-solid fa-angle-right chevron" aria-hidden="true"></i>
          </button>
        }
        @if (!loading && !error && !active.length) {
          <p class="state-text">No active {{ plural }}.</p>
        }
      </div>
    </app-page-layout>
    `,
    styles: [`
    .monster-page {
      display: flex;
      flex-direction: column;
      gap: 12px;
      width: 100%;
      max-width: var(--lf-content-max-width, 560px);
      margin: 0 auto;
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
      width: 28px;
      justify-content: center;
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
    }
    .menu-chevron,
    .chevron {
      color: var(--lf-color-text-subtle);
      flex-shrink: 0;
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
    .monster-card:hover {
      border-color: var(--lf-color-accent);
      background: var(--lf-color-accent-soft-bg-alt);
    }
    .monster-card.emergency {
      border-color: #b42318;
      background: rgba(180, 35, 24, 0.06);
    }
    .emergency-tag {
      font-size: 12px;
      font-weight: 700;
      color: #b42318;
    }
    .monster-main {
      display: flex;
      flex-direction: column;
      gap: 6px;
      flex: 1;
      min-width: 0;
    }
    .monster-name {
      font-size: 16px;
      font-weight: 600;
      color: var(--lf-color-text-primary);
    }
    .monster-meta {
      font-size: 12px;
      color: var(--lf-color-text-subtle);
    }
    .state-text { color: var(--lf-color-text-secondary); font-size: 14px; }
    .state-text.error { color: var(--lf-color-danger); }
  `]
})
export class SeaMonsterListComponent implements OnInit {
  loading = true;
  error = '';
  active: SeaMonster[] = [];
  backButton!: ActionBarButton;
  reportButton!: ActionBarButton;
  formatMonsterMoney = formatMonsterMoney;

  private router = inject(Router);
  private route = inject(ActivatedRoute);
  private navigation = inject(NavigationService);
  private seaMonsters = inject(SeaMonsterService);
  readonly kind: SeaMonsterKind = routeKind(this.route.snapshot.data);
  readonly treasure = this.kind === 'TreasureMap';
  readonly plural = this.treasure ? 'treasure maps' : 'sea monsters';
  private readonly base = manageBaseFor(this.kind);

  ngOnInit() {
    this.reportButton = {
      label: this.treasure ? 'Chart Treasure Map' : 'Report Sea Monster',
      type: 'primary',
      onClick: () => this.report()
    };
    this.backButton = this.navigation.createBackButton(['/app/crew/battle-quarters/sea-monsters']);
    this.seaMonsters.list().subscribe({
      next: result => {
        this.active = (result.items ?? [])
          .filter(monster => !monster.isVanquished && isTreasureMap(monster) === this.treasure);
        this.loading = false;
        void this.seaMonsters.secureMine(result.items ?? [], result.crewId);
      },
      error: () => {
        this.error = `Failed to load ${this.plural}`;
        this.loading = false;
      }
    });
  }

  report() {
    void this.router.navigate([`${this.base}/new`]);
  }

  vanquished() {
    void this.router.navigate([`${this.base}/${this.treasure ? 'claimed' : 'vanquished'}`]);
  }

  edit(monster: SeaMonster) {
    void this.router.navigate([this.base, monster.id]);
  }
}
