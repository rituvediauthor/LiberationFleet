import { Component, inject, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ActivatedRoute } from '@angular/router';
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
    selector: 'app-sea-monster-vanquished',
    imports: [CommonModule, PageLayoutComponent, MonsterMeterComponent],
    template: `
    <app-page-layout [backButton]="backButton">
      <div class="monster-page">
        @if (loading) {
          <p class="state-text">Loading {{ treasure ? 'treasure maps' : 'sea monsters' }}...</p>
        }
        @for (monster of monsters; track monster) {
          <article class="monster-card">
            <p class="monster-name">{{ monster.name }}</p>
            <app-monster-meter [needed]="monster.amountNeeded" [remaining]="monster.amountRemaining" [kind]="kind"></app-monster-meter>
            @if (monster.monthlyLootAmount != null) {
              <p class="monster-meta">
                {{ treasure ? 'Value gained' : 'Loot liberated' }}: {{ formatMonsterMoney(monster.monthlyLootAmount) }}/month
              </p>
            }
            @if (monster.vanquishedAt) {
              <p class="monster-meta">
                {{ treasure ? 'Claimed' : 'Vanquished' }} {{ monster.vanquishedAt | date:'mediumDate' }}
              </p>
            }
          </article>
        }
        @if (!loading && !monsters.length) {
          <p class="state-text">
            {{ treasure ? 'No claimed treasure yet.' : 'No vanquished sea monsters.' }}
          </p>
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
    .monster-card {
      display: flex;
      flex-direction: column;
      gap: 8px;
      padding: 14px 16px;
      border: 1px solid var(--lf-color-border);
      border-radius: 12px;
      background: var(--lf-color-bg-surface);
    }
    .monster-name {
      margin: 0;
      font-size: 16px;
      font-weight: 600;
      color: var(--lf-color-text-primary);
    }
    .monster-meta {
      margin: 0;
      font-size: 12px;
      color: var(--lf-color-text-subtle);
    }
    .state-text { color: var(--lf-color-text-secondary); font-size: 14px; }
  `]
})
export class SeaMonsterVanquishedComponent implements OnInit {
  loading = true;
  monsters: SeaMonster[] = [];
  backButton!: ActionBarButton;
  formatMonsterMoney = formatMonsterMoney;

  private navigation = inject(NavigationService);
  private seaMonsters = inject(SeaMonsterService);
  private route = inject(ActivatedRoute);
  readonly kind: SeaMonsterKind = routeKind(this.route.snapshot.data);
  readonly treasure = this.kind === 'TreasureMap';

  ngOnInit() {
    this.backButton = this.navigation.createBackButton([manageBaseFor(this.kind)]);
    this.seaMonsters.list().subscribe({
      next: result => {
        this.monsters = (result.items ?? [])
          .filter(monster => monster.isVanquished && isTreasureMap(monster) === this.treasure);
        this.loading = false;
      },
      error: () => {
        this.loading = false;
      }
    });
  }
}
