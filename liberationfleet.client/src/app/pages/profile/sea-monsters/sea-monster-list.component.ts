import { Component, inject, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router } from '@angular/router';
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
  selector: 'app-sea-monster-list',
  standalone: true,
  imports: [CommonModule, PageLayoutComponent],
  template: `
    <app-page-layout [backButton]="backButton" [primaryButton]="reportButton">
      <div class="monster-page">
        <p *ngIf="loading" class="state-text">Loading sea monsters...</p>
        <p *ngIf="!loading && error" class="state-text error">{{ error }}</p>
        <button *ngIf="!loading && !error" type="button" class="menu-link" (click)="vanquished()">
          <span class="menu-icon-wrap">
            <i class="fa-solid fa-skull-crossbones menu-icon" aria-hidden="true"></i>
          </span>
          <span class="menu-label">Vanquished Monsters</span>
          <i class="fa-solid fa-angle-right menu-chevron" aria-hidden="true"></i>
        </button>
        <button
          type="button"
          class="monster-card"
          [class.emergency]="monster.isEmergency"
          *ngFor="let monster of active"
          (click)="edit(monster)">
          <span class="monster-main">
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
          </span>
          <i class="fa-solid fa-angle-right chevron" aria-hidden="true"></i>
        </button>
        <p *ngIf="!loading && !error && !active.length" class="state-text">No active sea monsters.</p>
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
  reportButton: ActionBarButton = {
    label: 'Report Sea Monster',
    type: 'primary',
    onClick: () => this.report()
  };
  formatMonsterMoney = formatMonsterMoney;

  private router = inject(Router);
  private navigation = inject(NavigationService);
  private seaMonsters = inject(SeaMonsterService);

  ngOnInit() {
    this.backButton = this.navigation.createBackButton(['/app/crew/battle-quarters/sea-monsters']);
    this.seaMonsters.list().subscribe({
      next: result => {
        this.active = (result.items ?? []).filter(monster => !monster.isVanquished);
        this.loading = false;
      },
      error: () => {
        this.error = 'Failed to load sea monsters';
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

  report() {
    void this.router.navigate([`${SEA_MONSTER_MANAGE_BASE}/new`]);
  }

  vanquished() {
    void this.router.navigate([`${SEA_MONSTER_MANAGE_BASE}/vanquished`]);
  }

  edit(monster: SeaMonster) {
    void this.router.navigate([SEA_MONSTER_MANAGE_BASE, monster.id]);
  }
}
