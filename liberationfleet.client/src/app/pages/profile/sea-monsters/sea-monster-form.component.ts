import { Component, inject, OnInit } from '@angular/core';

import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { PageLayoutComponent, ActionBarButton } from '../../../components/page-layout/page-layout.component';
import { NavigationService } from '../../../services/navigation.service';
import { SeaMonsterService } from '../../../services/sea-monster.service';
import { ToastService } from '../../../components/toast/toast.component';
import { SeaMonsterCryptoService } from '../../../services/crypto/sea-monster-crypto.service';
import {
  SeaMonster,
  SeaMonsterEncryptedContentRequest,
  SeaMonsterKind,
  isTreasureMap,
  manageBaseFor,
  routeKind
} from '../../../models/sea-monster.model';
import { CharCounterComponent } from '../../../components/char-counter/char-counter.component';
import { TextFieldLimits } from '../../../utils/text-field-limits';

@Component({
    selector: 'app-sea-monster-form',
    imports: [FormsModule, PageLayoutComponent, CharCounterComponent],
    template: `
    <app-page-layout [showFallibleFooter]="false" [backButton]="backButton" [primaryButton]="primaryButton">
      @if (!loading) {
        <form class="monster-page" (ngSubmit)="save()">
          @if (error) {
            <p class="state-text error">{{ error }}</p>
          }
          <label>Name <input name="name" [(ngModel)]="name" /></label>
          <label class="stack">
            Description
            <textarea name="description" rows="3" [(ngModel)]="description" [maxlength]="descriptionMaxLength"></textarea>
            <app-char-counter [current]="description.length" [max]="descriptionMaxLength"></app-char-counter>
          </label>
          <label>Amount needed <input name="amountNeeded" [(ngModel)]="amountNeeded" inputmode="decimal" /></label>
          @if (editing) {
            <label>Amount remaining <input name="amountRemaining" [(ngModel)]="amountRemaining" inputmode="decimal" /></label>
          }
          @if (!treasure) {
            <label>Minimum monthly payment <input name="minimum" [(ngModel)]="minimum" inputmode="decimal" /></label>
          }
          <label>
            {{ treasure
            ? 'Potential monthly or per service value acquiring this treasure will bring or save the crew.'
            : 'Monthly amount I will give to the crew upon vanquishing' }}
            <input name="monthlyLoot" [(ngModel)]="monthlyLoot" inputmode="decimal" />
          </label>
          <label class="checkbox-row">
            <input type="checkbox" name="isEmergency" [(ngModel)]="isEmergency" />
            Flag as emergency
          </label>
          @if (editing) {
            <label>Priority <input name="priority" [(ngModel)]="priority" inputmode="numeric" /></label>
          }
        </form>
      }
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
  private crewId: number | null = null;
  private wasEncrypted = false;
  private nameUnavailable = false;
  private monsterCrypto = inject(SeaMonsterCryptoService);

  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private navigation = inject(NavigationService);
  private seaMonsters = inject(SeaMonsterService);
  private toast = inject(ToastService);
  readonly kind: SeaMonsterKind = routeKind(this.route.snapshot.data);
  readonly treasure = this.kind === 'TreasureMap';
  private readonly noun = this.treasure ? 'treasure map' : 'monster';
  private readonly base = manageBaseFor(this.kind);

  ngOnInit() {
    this.backButton = this.navigation.createBackButton([this.base]);
    const id = this.route.snapshot.paramMap.get('id');
    this.editing = !!id;
    this.monsterId = Number(id ?? 0);
    if (!this.monsterCrypto.isUnlocked()) {
      this.error = `Unlock encryption to ${this.editing ? 'edit' : 'create'} a ${this.noun}.`;
    }
    this.seaMonsters.list().subscribe({
      next: result => {
        this.crewId = result.crewId ?? null;
        if (!this.editing) {
          this.capture();
          this.loading = false;
          return;
        }
        const monster = (result.items ?? []).find(item =>
          item.id === this.monsterId && !item.isVanquished && isTreasureMap(item) === this.treasure);
        if (!monster) {
          this.error = this.treasure ? 'Treasure map not found.' : 'Monster not found.';
          this.loading = false;
          return;
        }
        this.apply(monster);
        this.loading = false;
      },
      error: () => {
        this.error = `Failed to load ${this.treasure ? 'treasure map' : 'sea monster'}`;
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
      label: this.treasure ? 'Chart Treasure Map' : 'Report Sea Monster',
      type: 'primary',
      disabled: this.saving,
      onClick: () => this.save()
    };
  }

  async save() {
    if (this.saving || (this.editing && !this.dirty)) {
      return;
    }
    if (!this.monsterCrypto.isUnlocked() || this.nameUnavailable) {
      this.error = `Unlock encryption to save this ${this.noun}.`;
      return;
    }
    if (this.description.length > this.descriptionMaxLength) {
      this.error = `Description cannot exceed ${this.descriptionMaxLength} characters.`;
      return;
    }
    const needed = parseMoney(this.amountNeeded);
    const priorityText = this.priority.trim();
    const priority = priorityText === '' ? null : Number(priorityText);
    const minimum = this.treasure || this.minimum.trim() === '' ? null : parseMoney(this.minimum);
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
      this.error = this.treasure ? 'Potential value cannot be negative.' : 'Monthly loot amount cannot be negative.';
      return;
    }

    this.saving = true;
    const original = JSON.parse(this.original) as FormSnapshot;
    const secretChanged = !this.editing
      || !this.wasEncrypted
      || this.name !== original.name
      || this.description !== original.description;
    let encrypted: SeaMonsterEncryptedContentRequest | null = null;
    if (secretChanged) {
      try {
        encrypted = await this.monsterCrypto.encrypt(this.crewId, { name: this.name, description: this.description });
      } catch {
        this.saving = false;
        this.error = 'Could not encrypt. Make sure encryption is unlocked and your crew key is ready.';
        return;
      }
    }

    if (!this.editing) {
      this.seaMonsters.create({
        kind: this.kind,
        encrypted: encrypted!,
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
          this.toast.success(this.treasure ? 'Treasure map charted.' : 'Monster created.');
          void this.router.navigate([this.base]);
        },
        error: err => {
          this.saving = false;
          this.error = err?.error?.message || `Could not create the ${this.noun}`;
        }
      });
      return;
    }

    const body: Record<string, unknown> = {};
    if (encrypted) {
      body['encrypted'] = encrypted;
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
        this.toast.success(this.treasure ? 'Treasure map updated.' : 'Monster updated.');
        this.apply(result.monster);
      },
      error: err => {
        this.saving = false;
        this.error = err?.error?.message || `Could not update the ${this.noun}`;
      }
    });
  }

  private apply(monster: SeaMonster) {
    this.wasEncrypted = !!monster.hasEncryptedContent;
    this.nameUnavailable = !!monster.nameUnavailable;
    if (this.nameUnavailable) {
      this.error = `Unlock encryption to edit this ${this.noun}.`;
    }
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
