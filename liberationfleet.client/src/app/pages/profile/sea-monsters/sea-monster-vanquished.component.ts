import { Component, inject, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { PageLayoutComponent, ActionBarButton } from '../../../components/page-layout/page-layout.component';
import { NavigationService } from '../../../services/navigation.service';
import { SeaMonsterService } from '../../../services/sea-monster.service';
import {
  SeaMonster,
  formatMonsterMoney,
  monsterHealthLabel,
  monsterHealthPercent,
  SEA_MONSTER_MANAGE_BASE
} from '../../../models/sea-monster.model';

@Component({
  selector: 'app-sea-monster-vanquished',
  standalone: true,
  imports: [CommonModule, PageLayoutComponent],
  template: `
    <app-page-layout [backButton]="backButton">
      <div class="monster-page">
        <p *ngIf="loading" class="state-text">Loading sea monsters...</p>
        <article class="monster-card" *ngFor="let monster of monsters">
          <p class="monster-name">{{ monster.name }}</p>
          <div class="monster-hp" role="presentation">
            <div class="monster-hp-track">
              <div class="monster-hp-fill" [style.width.%]="hpPercent(monster)"></div>
            </div>
            <span class="monster-hp-label">
              <i class="fa-solid fa-heart" aria-hidden="true"></i>
              {{ hpLabel(monster) }}
            </span>
          </div>
          <p class="monster-meta" *ngIf="monster.monthlyLootAmount != null">
            Loot liberated: {{ formatMonsterMoney(monster.monthlyLootAmount) }}/month
          </p>
          <p class="monster-meta" *ngIf="monster.vanquishedAt">
            Vanquished {{ monster.vanquishedAt | date:'mediumDate' }}
          </p>
        </article>
        <p *ngIf="!loading && !monsters.length" class="state-text">No vanquished sea monsters.</p>
      </div>
    </app-page-layout>
  `,
  styleUrls: ['../../../styles/monster-health.css'],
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

  ngOnInit() {
    this.backButton = this.navigation.createBackButton([SEA_MONSTER_MANAGE_BASE]);
    this.seaMonsters.list().subscribe({
      next: result => {
        this.monsters = (result.items ?? []).filter(monster => monster.isVanquished);
        this.loading = false;
      },
      error: () => {
        this.loading = false;
      }
    });
  }

  hpPercent(monster: SeaMonster): number {
    return monsterHealthPercent(monster.amountNeeded, monster.amountRemaining);
  }

  hpLabel(monster: SeaMonster): string {
    return monsterHealthLabel(monster.amountNeeded, monster.amountRemaining);
  }
}
