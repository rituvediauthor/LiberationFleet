import { Component, EventEmitter, Input, Output } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { UserAvatarComponent } from '../user-avatar/user-avatar.component';
import { PriorityScoreAlgorithmsComponent } from '../priority-score-algorithms/priority-score-algorithms.component';
import { AccessibleDialogDirective } from '../../directives/accessible-dialog.directive';
import { IdCardMenuComponent } from '../id-card-menu/id-card-menu.component';
import { PriorityScoreBreakdown } from '../../models/profile.model';

@Component({
  selector: 'app-crewmate-id-card',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    UserAvatarComponent,
    PriorityScoreAlgorithmsComponent,
    AccessibleDialogDirective,
    IdCardMenuComponent
  ],
  templateUrl: './crewmate-id-card.component.html',
  styleUrl: './crewmate-id-card.component.css'
})
export class CrewmateIdCardComponent {
  @Input({ required: true }) username!: string;
  @Input() avatarResourceId: string | null | undefined;
  @Input() avatarPreviewUrl: string | null | undefined;
  @Input() crewId: number | null | undefined;
  @Input() roles: string[] = [];
  @Input() membershipStatus: boolean | null = null;
  @Input() priorityScore: number | null = null;
  @Input() libraryPriorityTier: number | null = null;
  @Input() inNeedOfAid: boolean | null = null;
  @Input() isSurvivalThresholdRecipient: boolean | null = null;
  @Input() votesInCrewProposals: boolean | null = null;
  @Input() crewName: string | null | undefined;
  @Input() fleetName: string | null | undefined;
  /** This crewmate's own monsters. Null hides the fields. */
  @Input() monsterCount: number | null = null;
  @Input() vanquishedMonsterCount: number | null = null;
  @Input() captiveWealth: number | null = null;
  @Input() isPlaceholderMember = false;
  @Input() isHonoraryMember = false;
  @Input() showHonoraryActions = false;
  @Input() honoraryActionDisabled = false;
  @Input() libraryOfThingsPriority: PriorityScoreBreakdown | null | undefined;
  @Input() givingSeasonPriority: PriorityScoreBreakdown | null | undefined;
  /** When true, show an edit control overlapping the avatar (profile hub only). */
  @Input() showAvatarEdit = false;
  /** When true, Votes in crew proposals is an editable checkbox (profile hub). */
  @Input() votesEditable = false;
  @Input() votesToggleDisabled = false;
  /** Shows a Report / Block user kebab beside the picture (other users only). */
  @Input() showModerationMenu = false;
  @Input() isBlocked = false;

  @Output() reportUser = new EventEmitter<void>();
  @Output() blockUser = new EventEmitter<void>();
  @Output() honoraryPromote = new EventEmitter<void>();
  @Output() honoraryRevert = new EventEmitter<void>();
  @Output() avatarEdit = new EventEmitter<void>();
  @Output() votesInCrewProposalsChange = new EventEmitter<boolean>();

  priorityInfoOpen = false;
  honoraryInfoOpen = false;
  votesInfoOpen = false;
  readonly closePriorityInfoBound = () => this.closePriorityInfo();
  readonly closeHonoraryInfoBound = () => this.closeHonoraryInfo();
  readonly closeVotesInfoBound = () => this.closeVotesInfo();

  get showMonsterStats(): boolean {
    return this.monsterCount != null;
  }

  get captiveWealthDisplay(): string {
    return `$${Number(this.captiveWealth ?? 0).toFixed(2)}/month`;
  }

  get showPriorityInfoButton(): boolean {
    return !!(this.libraryOfThingsPriority || this.givingSeasonPriority);
  }

  get membershipDisplay(): string {
    if (this.isHonoraryMember) {
      return 'Honorary Member';
    }
    if (this.membershipStatus == null) {
      return '—';
    }
    return this.membershipStatus ? 'Active' : 'Inactive';
  }

  get showHonoraryPromote(): boolean {
    return this.showHonoraryActions && !this.isHonoraryMember && this.membershipStatus === false;
  }

  get showHonoraryRevert(): boolean {
    return this.showHonoraryActions && this.isHonoraryMember;
  }

  get honoraryPromoteLabel(): string {
    return this.isPlaceholderMember ? 'Mark as financial member' : 'Propose honorary membership';
  }

  get roleDisplay(): string {
    if (this.isPlaceholderMember) {
      return this.roles.length ? `${this.roles.join(', ')} · Non-member` : 'Non-member';
    }
    return this.roles.length ? this.roles.join(', ') : 'None';
  }

  get priorityScoreDisplay(): string {
    if (this.priorityScore == null) {
      return '—';
    }
    return String(this.priorityScore);
  }

  get libraryPriorityTierDisplay(): string {
    if (this.libraryPriorityTier == null) {
      return '—';
    }
    return String(this.libraryPriorityTier);
  }

  openPriorityInfo(): void {
    if (!this.showPriorityInfoButton) {
      return;
    }
    this.priorityInfoOpen = true;
  }

  closePriorityInfo(): void {
    this.priorityInfoOpen = false;
  }

  onPriorityBackdropClick(event: MouseEvent): void {
    if (event.target === event.currentTarget) {
      this.closePriorityInfo();
    }
  }

  openHonoraryInfo(): void {
    this.honoraryInfoOpen = true;
  }

  closeHonoraryInfo(): void {
    this.honoraryInfoOpen = false;
  }

  onHonoraryBackdropClick(event: MouseEvent): void {
    if (event.target === event.currentTarget) {
      this.closeHonoraryInfo();
    }
  }

  openVotesInfo(): void {
    this.votesInfoOpen = true;
  }

  closeVotesInfo(): void {
    this.votesInfoOpen = false;
  }

  onVotesBackdropClick(event: MouseEvent): void {
    if (event.target === event.currentTarget) {
      this.closeVotesInfo();
    }
  }

  onVotesToggle(checked: boolean): void {
    if (!this.votesEditable || this.votesToggleDisabled) {
      return;
    }
    this.votesInCrewProposalsChange.emit(!!checked);
  }

  onHonoraryPromote(): void {
    if (this.honoraryActionDisabled || !this.showHonoraryPromote) {
      return;
    }
    this.honoraryPromote.emit();
  }

  onHonoraryRevert(): void {
    if (this.honoraryActionDisabled || !this.showHonoraryRevert) {
      return;
    }
    this.honoraryRevert.emit();
  }

  yesNo(value: boolean | null | undefined): string {
    if (value == null) {
      return '—';
    }
    return value ? 'Yes' : 'No';
  }
}
