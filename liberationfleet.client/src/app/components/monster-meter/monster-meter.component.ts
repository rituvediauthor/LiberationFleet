import { ChangeDetectionStrategy, Component, Input } from '@angular/core';
import {
  SeaMonsterKind,
  monsterHealthLabel,
  monsterHealthPercent,
  treasureProgressLabel,
  treasureProgressPercent
} from '../../models/sea-monster.model';

/** Sea monster: health bar that drains as it is attacked. Treasure map: progress bar that fills with each voyage. */
@Component({
  selector: 'app-monster-meter',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div
      class="monster-hp"
      [class.treasure]="treasure"
      [attr.role]="announce ? 'meter' : 'presentation'"
      [attr.aria-valuemin]="announce ? 0 : null"
      [attr.aria-valuemax]="announce ? needed : null"
      [attr.aria-valuenow]="announce ? (treasure ? needed - remaining : remaining) : null"
      [attr.aria-label]="announce ? (treasure ? 'Progress, ' : 'Health, ') + label : null">
      <div class="monster-hp-track">
        <div class="monster-hp-fill" [style.width.%]="percent">
          <i
            class="fa-solid monster-hp-direction"
            [class.fa-angles-left]="!treasure"
            [class.fa-angles-right]="treasure"
            aria-hidden="true"></i>
        </div>
      </div>
      <span class="monster-hp-label">
        <i class="fa-solid" [class.fa-heart]="!treasure" [class.fa-coins]="treasure" aria-hidden="true"></i>
        {{ label }}
      </span>
    </div>
  `,
  styleUrls: ['../../styles/monster-health.css'],
  styles: [`
    :host { display: block; }
    .treasure .monster-hp-track { background: #8c7a55; }
    .treasure .monster-hp-fill { background: #d4a017; }
    .treasure .monster-hp-direction { color: #a67c0c; }
  `]
})
export class MonsterMeterComponent {
  @Input() needed = 0;
  @Input() remaining = 0;
  @Input() kind: SeaMonsterKind | null | undefined = 'SeaMonster';
  /** Expose as an ARIA meter (detail pages); lists keep it presentational. */
  @Input() announce = false;

  get treasure(): boolean {
    return this.kind === 'TreasureMap';
  }

  get percent(): number {
    return this.treasure
      ? treasureProgressPercent(this.needed, this.remaining)
      : monsterHealthPercent(this.needed, this.remaining);
  }

  get label(): string {
    return this.treasure
      ? treasureProgressLabel(this.needed, this.remaining)
      : monsterHealthLabel(this.needed, this.remaining);
  }
}
