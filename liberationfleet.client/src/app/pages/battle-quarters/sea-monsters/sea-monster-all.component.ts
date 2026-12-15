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
  monsterHealthPercent
} from '../../../models/sea-monster.model';
import { SeaMonsterCombatNavState } from './sea-monster-search.component';

@Component({
  selector: 'app-sea-monster-all',
  standalone: true,
  imports: [CommonModule, PageLayoutComponent],
  template: `
    <app-page-layout [backButton]="backButton">
      <div class="all-page">
        <p *ngIf="loading" class="state-text">Loading crew monsters...</p>
        <p *ngIf="!loading && error" class="state-text error">{{ error }}</p>
        <button
          type="button"
          class="monster-card"
          [class.emergency]="monster.isEmergency"
          *ngFor="let monster of monsters"
          (click)="openCombat(monster)">
          <div class="monster-main">
            <span class="combatant" *ngIf="monster.combatantDisplayName">{{ monster.combatantDisplayName }}</span>
            <span class="monster-name">{{ monster.name }}</span>
            <span class="emergency-tag" *ngIf="monster.isEmergency">Emergency</span>
            <div
              class="monster-hp"
              role="presentation">
              <div class="monster-hp-track">
                <div class="monster-hp-fill" [style.width.%]="hpPercent(monster)"></div>
              </div>
              <span class="monster-hp-label">
                <i class="fa-solid fa-heart" aria-hidden="true"></i>
                {{ hpLabel(monster) }}
              </span>
            </div>
            <span class="monster-remaining">{{ formatMonsterMoney(monster.amountRemaining) }} remaining</span>
            <span class="monster-meta" *ngIf="monster.monthlyLootAmount != null">
              Loot: {{ formatMonsterMoney(monster.monthlyLootAmount) }}/month
            </span>
          </div>
          <i class="fa-solid fa-angle-right chevron" aria-hidden="true"></i>
        </button>
        <p *ngIf="!loading && !error && !monsters.length" class="state-text">No active crew monsters right now.</p>
      </div>
    </app-page-layout>
  `,
  styleUrls: ['./sea-monster-all.component.css', '../../../styles/monster-health.css']
})
export class SeaMonsterAllComponent implements OnInit {
  loading = true;
  error = '';
  monsters: SeaMonster[] = [];
  backButton!: ActionBarButton;
  formatMonsterMoney = formatMonsterMoney;

  private router = inject(Router);
  private navigation = inject(NavigationService);
  private seaMonsters = inject(SeaMonsterService);

  ngOnInit() {
    this.backButton = this.navigation.createBackButton(['/app/crew/battle-quarters/sea-monsters']);
    this.seaMonsters.listCrew(true).subscribe({
      next: result => {
        if (!result.success) {
          this.error = result.message || 'Failed to load monsters.';
          this.loading = false;
          return;
        }
        this.monsters = result.items ?? [];
        this.loading = false;
      },
      error: () => {
        this.error = 'Failed to load crew monsters';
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

  openCombat(monster: SeaMonster) {
    const state: SeaMonsterCombatNavState = {
      targetQueue: [monster.id],
      attackAmount: monster.amountRemaining,
      returnTo: ['/app/crew/battle-quarters/sea-monsters/all']
    };
    void this.router.navigate(['/app/crew/battle-quarters/sea-monsters/combat', monster.id], { state });
  }
}