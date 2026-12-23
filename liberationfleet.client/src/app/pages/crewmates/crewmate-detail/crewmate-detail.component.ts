import { Component, OnInit, ViewChild, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ActivatedRoute, Router } from '@angular/router';
import { NavigationService } from '../../../services/navigation.service';
import { PageLayoutComponent, ActionBarButton } from '../../../components/page-layout/page-layout.component';
import { CrewmateService } from '../../../services/crewmate.service';
import { ToastService } from '../../../components/toast/toast.component';
import { CrewmateIdCardComponent } from '../../../components/crewmate-id-card/crewmate-id-card.component';
import { FleetService } from '../../../services/fleet.service';
import { CrewmateFriendshipState, CrewmateProfile } from '../../../models/crewmate.model';
import { CrewService } from '../../../services/crew.service';
import { ModerateCrewmateComponent } from '../moderate-crewmate/moderate-crewmate.component';

@Component({
  selector: 'app-crewmate-detail',
  standalone: true,
  imports: [
    CommonModule,
    PageLayoutComponent,
    CrewmateIdCardComponent,
    ModerateCrewmateComponent
  ],
  templateUrl: './crewmate-detail.component.html',
  styleUrl: './crewmate-detail.component.css'
})
export class CrewmateDetailComponent implements OnInit {
  @ViewChild(ModerateCrewmateComponent) moderation?: ModerateCrewmateComponent;

  profile: CrewmateProfile | null = null;
  loading = true;
  errorMessage = '';
  actionLoading = false;
  crewId = 0;
  crewName: string | null = null;
  fleetName: string | null = null;
  backButton!: ActionBarButton;
  primaryButton: ActionBarButton | null = null;
  secondaryButton: ActionBarButton | null = null;
  userId = 0;

  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private navigation = inject(NavigationService);
  private crewmateService = inject(CrewmateService);
  private crewService = inject(CrewService);
  private fleetService = inject(FleetService);
  private toastService = inject(ToastService);

  get showRecovery(): boolean {
    return !!this.profile?.canClaimIdentity
      || (!!this.profile?.isPlaceholderMember && !!this.profile?.canManagePlaceholders)
      || (!!this.profile && !this.profile.isSelf && !this.profile.isPlaceholderMember);
  }

  get canDirectPlaceholderMembership(): boolean {
    return !!this.profile?.isPlaceholderMember && !!this.profile?.canManagePlaceholders;
  }

  get showHonoraryActions(): boolean {
    if (!this.profile) {
      return false;
    }
    if (this.profile.isHonoraryMember) {
      return true;
    }
    if (this.profile.membershipStatus === false) {
      return this.profile.isPlaceholderMember ? this.canDirectPlaceholderMembership : true;
    }
    return false;
  }

  get honoraryActionDisabled(): boolean {
    if (!this.profile || this.actionLoading) {
      return true;
    }
    if (this.profile.isHonoraryMember) {
      return !this.profile.isSelf
        && !!this.profile.pendingRoleChangeProposalId
        && !this.canDirectPlaceholderMembership;
    }
    return !!this.profile.pendingRoleChangeProposalId && !this.canDirectPlaceholderMembership;
  }

  ngOnInit(): void {
    this.backButton = this.navigation.createBackButton(['/app/crew/crewmates']);

    this.userId = Number(this.route.snapshot.paramMap.get('id'));
    if (!this.userId) {
      this.loading = false;
      this.errorMessage = 'Invalid crewmate.';
      return;
    }

    this.crewService.getMembership().subscribe({
      next: membership => {
        this.crewId = membership.crewId ?? 0;
        this.crewName = membership.crewName ?? null;
      }
    });

    this.fleetService.getStatus().subscribe({
      next: status => {
        this.fleetName = status.fleetName ?? null;
      }
    });

    this.loadProfile();
  }

  goTo(segment: string): void {
    void this.router.navigate(['/app/crew/crewmates', this.userId, segment]);
  }

  onFriendshipStateChange(state: CrewmateFriendshipState): void {
    if (!this.profile) {
      return;
    }
    this.profile = { ...this.profile, friendshipState: state };
    this.updateActionButtons();
  }

  reloadProfile(): void {
    this.loadProfile();
  }

  onHonoraryPromote(): void {
    if (!this.profile || this.honoraryActionDisabled || this.profile.isHonoraryMember) {
      return;
    }

    this.actionLoading = true;
    this.updateActionButtons();
    this.crewmateService.nominateRoles(this.userId, ['HonoraryMember']).subscribe({
      next: response => {
        this.actionLoading = false;
        if (!response.success) {
          this.toastService.error(
            response.message
              || (this.canDirectPlaceholderMembership
                ? 'Failed to mark as financial member'
                : 'Failed to propose honorary membership')
          );
          if (response.proposalId) {
            void this.router.navigate(['/app/crew/proposals', response.proposalId]);
          }
          this.updateActionButtons();
          return;
        }

        this.toastService.success(
          response.message
            || (this.canDirectPlaceholderMembership
              ? 'Placeholder marked as a financial member'
              : 'Honorary membership proposal submitted')
        );
        if (response.proposalId) {
          void this.router.navigate(['/app/crew/proposals', response.proposalId]);
        } else {
          this.loadProfile();
        }
      },
      error: () => {
        this.actionLoading = false;
        this.toastService.error(
          this.canDirectPlaceholderMembership
            ? 'Failed to mark as financial member'
            : 'Failed to propose honorary membership'
        );
        this.updateActionButtons();
      }
    });
  }

  onHonoraryRevert(): void {
    if (!this.profile || this.honoraryActionDisabled || !this.profile.isHonoraryMember) {
      return;
    }

    this.actionLoading = true;
    this.updateActionButtons();
    this.crewmateService.demoteRoles(this.userId, ['HonoraryMember']).subscribe({
      next: response => {
        this.actionLoading = false;
        if (!response.success) {
          this.toastService.error(response.message || 'Failed to update membership');
          if (response.proposalId) {
            void this.router.navigate(['/app/crew/proposals', response.proposalId]);
          }
          this.updateActionButtons();
          return;
        }

        this.toastService.success(
          response.message
            || (response.proposalId
              ? 'Honorary demotion proposal submitted'
              : (this.canDirectPlaceholderMembership
                ? 'Placeholder marked as a non-member'
                : 'Honorary membership removed'))
        );
        if (response.proposalId) {
          void this.router.navigate(['/app/crew/proposals', response.proposalId]);
        } else {
          this.loadProfile();
        }
      },
      error: () => {
        this.actionLoading = false;
        this.toastService.error('Failed to update membership');
        this.updateActionButtons();
      }
    });
  }

  private loadProfile(): void {
    this.loading = true;
    this.errorMessage = '';
    this.crewmateService.getCrewmateProfile(this.userId).subscribe({
      next: response => {
        if (!response.success || !response.profile) {
          this.errorMessage = response.message || 'Failed to load crewmate.';
          this.profile = null;
          this.primaryButton = null;
          this.secondaryButton = null;
        } else {
          this.profile = response.profile;
          this.updateActionButtons();
        }
        this.loading = false;
      },
      error: () => {
        this.loading = false;
        this.errorMessage = 'Failed to load crewmate.';
        this.toastService.error(this.errorMessage);
      }
    });
  }

  private updateActionButtons(): void {
    if (!this.profile) {
      this.primaryButton = null;
      this.secondaryButton = null;
      return;
    }

    if (this.profile.isSelf || this.profile.isPlaceholderMember) {
      this.primaryButton = null;
      this.secondaryButton = null;
      return;
    }

    if (this.profile.canSocialInteract === false && this.profile.friendshipState !== 'blocked') {
      this.primaryButton = null;
      this.secondaryButton = null;
      return;
    }

    const state = this.profile.friendshipState;
    const disabled = this.actionLoading;

    if (state === 'requestReceived') {
      this.primaryButton = {
        label: 'Accept',
        type: 'primary',
        disabled,
        onClick: () => this.runAction(() => this.crewmateService.acceptFriendship(this.userId))
      };
      this.secondaryButton = {
        label: 'Reject',
        type: 'secondary',
        disabled,
        onClick: () => this.runAction(() => this.crewmateService.rejectFriendship(this.userId))
      };
      return;
    }

    this.secondaryButton = null;

    switch (state) {
      case 'requestSent':
        this.primaryButton = {
          label: 'Cancel friend request',
          type: 'primary',
          disabled,
          onClick: () => this.runAction(() => this.crewmateService.cancelFriendshipRequest(this.userId))
        };
        break;
      case 'friends':
        this.primaryButton = {
          label: 'Unfriend',
          type: 'primary',
          disabled,
          onClick: () => this.runAction(() => this.crewmateService.unfriend(this.userId))
        };
        break;
      case 'blocked':
        this.primaryButton = {
          label: 'Unblock',
          type: 'primary',
          disabled,
          onClick: () => this.runAction(() => this.crewmateService.unblockCrewmate(this.userId))
        };
        break;
      default:
        this.primaryButton = {
          label: 'Request friendship',
          type: 'primary',
          disabled,
          onClick: () => this.runAction(() => this.crewmateService.requestFriendship(this.userId))
        };
        break;
    }
  }

  private runAction(action: () => ReturnType<CrewmateService['requestFriendship']>): void {
    if (!this.profile || this.actionLoading) {
      return;
    }

    this.actionLoading = true;
    this.updateActionButtons();

    action().subscribe({
      next: response => {
        if (response.success) {
          this.profile = {
            ...this.profile!,
            friendshipState: response.friendshipState
          };
          this.toastService.success(response.message);
        } else {
          this.toastService.error(response.message || 'Action failed');
        }
        this.actionLoading = false;
        this.updateActionButtons();
      },
      error: () => {
        this.actionLoading = false;
        this.toastService.error('Action failed');
        this.updateActionButtons();
      }
    });
  }
}
