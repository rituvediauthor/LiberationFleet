import { Component, EventEmitter, Input, Output } from '@angular/core';
import { CommonModule } from '@angular/common';
import { UserAvatarComponent } from '../user-avatar/user-avatar.component';
import {
  formatEntityEmergencyLevel,
  formatMoneyStat
} from '../../utils/entity-emergency-level.util';

export type EntityIdCardKind = 'crew' | 'fleet';

@Component({
  selector: 'app-entity-id-card',
  standalone: true,
  imports: [CommonModule, UserAvatarComponent],
  templateUrl: './entity-id-card.component.html',
  styleUrl: './entity-id-card.component.css'
})
export class EntityIdCardComponent {
  @Input({ required: true }) kind: EntityIdCardKind = 'crew';
  @Input({ required: true }) name!: string;
  @Input() imageResourceId: string | null | undefined;
  @Input() imagePreviewUrl: string | null | undefined;
  @Input() crewId: number | null | undefined;
  /** Crew: crewmates. Fleet: crewmates across fleet. */
  @Input() memberCount: number | null = null;
  /** Fleet only: number of crews. */
  @Input() crewCount: number | null = null;
  @Input() givingSeasonContributions: number | null = null;
  @Input() libraryOfThingsContributions: number | null = null;
  @Input() totalContributions: number | null = null;
  /** Crew only: whether the crew permits cross-crew giving. */
  @Input() allowCrossCrewGiving: boolean | null = null;
  @Input() emergencyMemberCount: number | null = null;
  @Input() emergencyLevelSum: number | null = null;
  /** Crew settings only. Null hides the sea-monster fields on other cards. */
  @Input() monsterCount: number | null = null;
  @Input() captiveWealth: number | null = null;
  @Input() vanquishedMonsterCount: number | null = null;
  @Input() liberatedWealth: number | null = null;
  /** When true, show an edit control overlapping the entity image. */
  @Input() showImageEdit = false;

  @Output() imageEdit = new EventEmitter<void>();

  get bannerLabel(): string {
    return this.kind === 'fleet' ? 'Fleet ID' : 'Crew ID';
  }

  get countLabel(): string {
    return this.kind === 'fleet' ? 'Crewmates' : 'Crewmates';
  }

  get countDisplay(): string {
    if (this.kind === 'fleet') {
      const crews = this.crewCount == null ? '—' : String(this.crewCount);
      const members = this.memberCount == null ? '—' : String(this.memberCount);
      return `${members} crewmates · ${crews} crews`;
    }
    return this.memberCount == null ? '—' : String(this.memberCount);
  }

  get givingSeasonDisplay(): string {
    return formatMoneyStat(this.givingSeasonContributions);
  }

  get lotDisplay(): string {
    return formatMoneyStat(this.libraryOfThingsContributions);
  }

  get totalDisplay(): string {
    if (this.totalContributions != null) {
      return formatMoneyStat(this.totalContributions);
    }
    const gs = Number(this.givingSeasonContributions) || 0;
    const lot = Number(this.libraryOfThingsContributions) || 0;
    return formatMoneyStat(gs + lot);
  }

  get crossCrewDisplay(): string {
    if (this.allowCrossCrewGiving == null) {
      return '—';
    }
    return this.allowCrossCrewGiving ? 'Allowed' : 'Not allowed';
  }

  get emergencyDisplay(): string {
    return formatEntityEmergencyLevel(
      this.emergencyLevelSum,
      this.emergencyMemberCount ?? this.memberCount
    );
  }

  get showMonsterStats(): boolean {
    return this.kind === 'crew' && this.monsterCount != null;
  }

  get captiveWealthDisplay(): string {
    return this.formatMonthly(this.captiveWealth);
  }

  get liberatedWealthDisplay(): string {
    return this.formatMonthly(this.liberatedWealth);
  }

  private formatMonthly(value: number | null): string {
    return `$${Number(value ?? 0).toFixed(2)}/month`;
  }
}
