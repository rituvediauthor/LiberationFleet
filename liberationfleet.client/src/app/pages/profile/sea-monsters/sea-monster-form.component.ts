import { Component, inject, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { PageLayoutComponent, ActionBarButton } from '../../../components/page-layout/page-layout.component';
import { NavigationService } from '../../../services/navigation.service';
import { SeaMonsterService } from '../../../services/sea-monster.service';
import { ToastService } from '../../../components/toast/toast.component';
import { SeaMonster, SEA_MONSTER_MANAGE_BASE } from '../../../models/sea-monster.model';
import { CharCounterComponent } from '../../../components/char-counter/char-counter.component';
import { TextFieldLimits } from '../../../utils/text-field-limits';

@Component({
  selector: 'app-sea-monster-form',
  standalone: true,
  imports: [CommonModule, FormsModule, PageLayoutComponent, CharCounterComponent],
  template: `
    <app-page-layout [showFallibleFooter]="false" [backButton]="backButton" [primaryButton]="primaryButton">
      <form class="monster-page" *ngIf="!loading" (ngSubmit)="save()">
        <p *ngIf="error" class="state-text error">{{ error }}</p>
        <label>Name <input name="name" [(ngModel)]="name" /></label>
        <label class="stack">
          Description
          <textarea name="description" rows="3" [(ngModel)]="description" [maxlength]="descriptionMaxLength"></textarea>
          <app-char-counter [current]="description.length" [max]="descriptionMaxLength"></app-char-counter>
        </label>
        <label>Amount needed <input name="amountNeeded" [(ngModel)]="amountNeeded" inputmode="decimal" /></label>
        <label *ngIf="editing">Amount remaining <input name="amountRemaining" [(ngModel)]="amountRemaining" inputmode="decimal" /></label>
        <label>Minimum monthly payment <input name="minimum" [(ngModel)]="minimum" inputmode="decimal" /></label>
        <label>Monthly amount I will give to the crew upon vanquishing <input name="monthlyLoot" [(ngModel)]="monthlyLoot" inputmode="decimal" /></label>
        <label class="checkbox-row">
          <input type="checkbox" name="isEmergency" [(ngModel)]="isEmergency" />
          Flag as emergency
        </label>
        <label *ngIf="editing">Priority <input name="priority" [(ngModel)]="priority" inputmode="numeric" /></label>
      </form>
    </app-page-layout>
  `,
  styles: [`
    .monster-page { display: flex; flex-direction: column; gap: 12px; padding: 16px; }
    label { display: flex; flex-direction: column; gap: 4px; }
  label.stack { gap: 6px; }
    label.checkbox-row { flex-direction: row; align-items: center; gap: 8px; font-weight: 600; }
    input, textarea { border: 1px solid var(--border, #ccc); border-radius: 8px; padding: 10px; }
    .state-text.error { color: #a12626; }
  `]
})
export class SeaMonsterFormComponent implements OnInit {
  loading = true;
  editing = false;
  error = '';
  name = '';
  description = '';
  amountNeeded = '';
  amountRemaining = '';
  minimum = '';
  monthlyLoot = '';
  isEmergency = false;
  priority = '';
  readonly descriptionMaxLength = TextFieldLimits.shortPurpose;
  backButton!: ActionBarButton;
  saving = false;
  private original = '';
  private monsterId = 0;

  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private navigation = inject(NavigationService);
  private seaMonsters = inject(SeaMonsterService);
  private toast = inject(ToastService);

  ngOnInit() {
    this.backButton = this.navigation.createBackButton([SEA_MONSTER_MANAGE_BASE]);
    const id = this.route.snapshot.paramMap.get('id');
    if (!id) {
      this.loading = false;
      this.capture();
      return;
    }

    this.editing = true;
    this.monsterId = Number(id);
    this.seaMonsters.list().subscribe({
      next: result => {
        const monster = (result.items ?? []).find(item => item.id === this.monsterId && !item.isVanquished);
        if (!monster) {
          this.error = 'Monster not found.';
          this.loading = false;
          return;
        }
        this.apply(monster);
        this.loading = false;
      },
      error: () => {
        this.error = 'Failed to load sea monster';
        this.loading = false;
      }
    });
  }

  get dirty(): boolean {
    return this.snapshot() !== this.original;
  }

  get primaryButton(): ActionBarButton {
    if (this.editing) {
      return {
        label: 'Save',
        type: 'primary',
        disabled: this.saving || !this.dirty,
        onClick: () => this.save()
      };
    }

    return {
      label: 'Report Sea Monster',
      type: 'primary',
      disabled: this.saving,
      onClick: () => this.save()
    };
  }

  save() {
    if (this.saving || (this.editing && !this.dirty)) {
      return;
    }
    const needed = parseMoney(this.amountNeeded);
    const priorityText = this.priority.trim();
    const priority = priorityText === '' ? null : Number(priorityText);
    const minimum = this.minimum.trim() === '' ? null : parseMoney(this.minimum);
    const monthlyLoot = this.monthlyLoot.trim() === '' ? null : parseMoney(this.monthlyLoot);
    if (!this.name.trim() || needed == null || needed <= 0) {
      this.error = 'Check the name and amount needed.';
      return;
    }
    if (this.editing && (priority == null || !Number.isInteger(priority) || priority <= 0)) {
      this.error = 'Priority must be an integer greater than 0.';
      return;
    }
    if (minimum === undefined || (minimum != null && minimum < 0)) {
      this.error = 'Minimum monthly payment cannot be negative.';
      return;
    }
    if (monthlyLoot === undefined || (monthlyLoot != null && monthlyLoot < 0)) {
      this.error = 'Monthly loot amount cannot be negative.';
      return;
    }

    this.saving = true;
    if (!this.editing) {
      this.seaMonsters.create({
        name: this.name.trim(),
        description: this.description.trim() || null,
        amountNeeded: needed,
        priority: priority ?? undefined,
        minimumMonthlyPayment: minimum,
        monthlyLootAmount: monthlyLoot,
        isEmergency: this.isEmergency
      }).subscribe({
        next: result => {
          this.saving = false;
          if (!result.success) {
            this.error = result.message;
            return;
          }
          this.toast.success('Monster created.');
          void this.router.navigate([SEA_MONSTER_MANAGE_BASE]);
        },
        error: err => {
          this.saving = false;
          this.error = err?.error?.message || 'Could not create the monster';
        }
      });
      return;
    }

    const body: Record<string, unknown> = {};
    const original = JSON.parse(this.original) as FormSnapshot;
    if (this.name !== original.name) {
      body['name'] = this.name.trim();
    }
    if (this.amountNeeded !== original.amountNeeded) {
      body['amountNeeded'] = needed;
    }
    if (this.priority !== original.priority) {
      body['priority'] = priority;
    }
    if (this.minimum !== original.minimum) {
      body['minimumMonthlyPayment'] = minimum;
    }
    if (this.amountRemaining !== original.amountRemaining) {
      const remaining = parseMoney(this.amountRemaining);
      if (remaining == null || remaining < 0) {
        this.saving = false;
        this.error = 'Amount remaining must be from 0 through amount needed.';
        return;
      }
      body['amountRemaining'] = remaining;
    }
    if (this.description !== original.description) {
      body['description'] = this.description.trim() || null;
    }
    if (this.monthlyLoot !== original.monthlyLoot) {
      body['monthlyLootAmount'] = monthlyLoot;
    }
    if (this.isEmergency !== original.isEmergency) {
      body['isEmergency'] = this.isEmergency;
    }

    this.seaMonsters.update(this.monsterId, body).subscribe({
      next: result => {
        this.saving = false;
        if (!result.success || !result.monster) {
          this.error = result.message;
          return;
        }
        this.toast.success('Monster updated.');
        this.apply(result.monster);
      },
      error: err => {
        this.saving = false;
        this.error = err?.error?.message || 'Could not update the monster';
      }
    });
  }

  private apply(monster: SeaMonster) {
    this.name = monster.name;
    this.description = monster.description ?? '';
    this.amountNeeded = String(monster.amountNeeded);
    this.amountRemaining = String(monster.amountRemaining);
    this.minimum = monster.minimumMonthlyPayment == null ? '' : String(monster.minimumMonthlyPayment);
    this.monthlyLoot = monster.monthlyLootAmount == null ? '' : String(monster.monthlyLootAmount);
    this.isEmergency = !!monster.isEmergency;
    this.priority = String(monster.priority);
    this.capture();
  }

  private capture() {
    this.original = this.snapshot();
  }

  private snapshot() {
    return JSON.stringify({
      name: this.name,
      description: this.description,
      amountNeeded: this.amountNeeded,
      amountRemaining: this.amountRemaining,
      minimum: this.minimum,
      monthlyLoot: this.monthlyLoot,
      isEmergency: this.isEmergency,
      priority: this.priority
    });
  }
}

interface FormSnapshot {
  name: string;
  description: string;
  amountNeeded: string;
  amountRemaining: string;
  minimum: string;
  monthlyLoot: string;
  isEmergency: boolean;
  priority: string;
}

function parseMoney(raw: string): number | null | undefined {
  const text = raw.trim();
  if (!/^\d+(\.\d{1,2})?$/.test(text)) {
    return undefined;
  }
  return Number(text);
}
