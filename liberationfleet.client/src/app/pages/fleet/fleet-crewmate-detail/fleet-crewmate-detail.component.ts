import { Component, OnInit, inject } from '@angular/core';

import { ActivatedRoute, Router } from '@angular/router';
import { NavigationService } from '../../../services/navigation.service';
import { PageLayoutComponent, ActionBarButton } from '../../../components/page-layout/page-layout.component';
import { ReportContentDialogComponent } from '../../../components/report-content-dialog/report-content-dialog.component';
import { KickReasonDialogComponent } from '../../../components/kick-reason-dialog/kick-reason-dialog.component';
import { CrewmateIdCardComponent } from '../../../components/crewmate-id-card/crewmate-id-card.component';
import { FleetService } from '../../../services/fleet.service';
import { CrewmateService } from '../../../services/crewmate.service';
import { ToastService } from '../../../components/toast/toast.component';
import { FleetCrewmateProfile } from '../../../models/fleet.model';
import { mapFriendshipState } from '../../../models/crewmate.model';

@Component({
    selector: 'app-fleet-crewmate-detail',
    imports: [
    PageLayoutComponent,
    ReportContentDialogComponent,
    KickReasonDialogComponent,
    CrewmateIdCardComponent
],
    templateUrl: './fleet-crewmate-detail.component.html',
    styleUrl: './fleet-crewmate-detail.component.css'
})
export class FleetCrewmateDetailComponent implements OnInit {
  profile: FleetCrewmateProfile | null = null;
  loading = true;
  errorMessage = '';
  actionLoading = false;
  showReportDialog = false;
  showKickDialog = false;
  reportMode: 'report' | 'block' = 'report';
  fleetId = 0;
  fleetName: string | null = null;
  backButton!: ActionBarButton;
  primaryButton: ActionBarButton | null = null;
  secondaryButton: ActionBarButton | null = null;

  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private navigation = inject(NavigationService);
  private fleetService = inject(FleetService);
  private crewmateService = inject(CrewmateService);
  private toastService = inject(ToastService);
  userId = 0;
  private backCrewId: number | null = null;

  ngOnInit() {
    const fromCrewId = Number(this.route.snapshot.queryParamMap.get('crewId'));
    this.backCrewId = Number.isFinite(fromCrewId) && fromCrewId >= 0 ? fromCrewId : null;
    this.backButton = this.navigation.createBackButton(
      this.backCrewId != null
        ? ['/app/fleet/crews', String(this.backCrewId)]
        : ['/app/fleet/crews']
    );

    this.userId = Number(this.route.snapshot.paramMap.get('userId'));
    if (!this.userId) {
      this.loading = false;
      this.errorMessage = 'Invalid crewmate.';
      return;
    }

    this.fleetService.getStatus().subscribe({
      next: status => {
        this.fleetId = status.fleetId ?? 0;
        this.fleetName = status.fleetName ?? null;
      }
    });

    this.loadProfile();
  }

  get isBlocked(): boolean {
    return this.profile?.friendshipState === 'blocked';
  }

  get showRemoval(): boolean {
    return !!this.profile?.isNoCrewMember
      && (!!this.profile.canProposeFleetKick || !!this.profile.pendingFleetKickProposalId);
  }

  goTo(segment: string): void {
    void this.router.navigate(['/app/fleet/crewmates', this.userId, segment], {
      queryParams: this.backCrewId != null ? { crewId: this.backCrewId } : undefined
    });
  }

  openHomeCrew(): void {
    void this.router.navigate(['/app/fleet/crews', this.profile?.homeCrewId ?? 0]);
  }

  openReport(mode: 'report' | 'block') {
    if (mode === 'block' && (this.isBlocked || !this.profile?.canSocialInteract)) {
      return;
    }
    this.reportMode = mode;
    this.showReportDialog = true;
  }

  onReportSubmitted(result: { blocked: boolean }) {
    this.showReportDialog = false;
    if (!result.blocked) {
      return;
    }
    this.leavePage();
  }

  onKickFromFleet(): void {
    const pendingId = this.profile?.pendingFleetKickProposalId;
    if (pendingId) {
      void this.router.navigate(['/app/fleet/proposals', pendingId]);
      return;
    }
    this.showKickDialog = true;
  }

  onConfirmKick(reason: string): void {
    this.showKickDialog = false;
    if (this.actionLoading) {
      return;
    }

    this.actionLoading = true;
    this.updateActionButtons();
    this.fleetService.kickMember(this.userId, reason).subscribe({
      next: response => {
        this.actionLoading = false;
        this.updateActionButtons();
        if (!response.success) {
          this.toastService.error(response.message || 'Failed to submit kick proposal');
          if (response.proposalId) {
            void this.router.navigate(['/app/fleet/proposals', response.proposalId]);
          }
          return;
        }
        this.toastService.success(response.message || 'Kick proposal submitted');
        if (response.proposalId) {
          void this.router.navigate(['/app/fleet/proposals', response.proposalId]);
        } else {
          this.loadProfile();
        }
      },
      error: () => {
        this.actionLoading = false;
        this.updateActionButtons();
        this.toastService.error('Failed to submit kick proposal');
      }
    });
  }

  private leavePage(): void {
    void this.router.navigate(
      this.backCrewId != null ? ['/app/fleet/crews', this.backCrewId] : ['/app/fleet/crews']
    );
  }

  private loadProfile() {
    this.loading = true;
    this.errorMessage = '';

    this.fleetService.getCrewmateProfile(this.userId).subscribe({
      next: response => {
        if (!response.success || !response.profile) {
          this.errorMessage = response.message || 'Failed to load profile';
          this.profile = null;
        } else {
          this.profile = response.profile;
          this.updateActionButtons();
        }
        this.loading = false;
      },
      error: () => {
        this.loading = false;
        this.errorMessage = 'Failed to load profile';
        this.toastService.error(this.errorMessage);
      }
    });
  }

  private updateActionButtons() {
    if (!this.profile || this.profile.isSelf || !this.profile.canSocialInteract) {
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
        this.primaryButton = null;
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

  private runAction(action: () => ReturnType<CrewmateService['requestFriendship']>) {
    if (!this.profile || this.actionLoading) {
      return;
    }

    this.actionLoading = true;
    this.updateActionButtons();

    action().subscribe({
      next: response => {
        if (response.success) {
          this.toastService.success(response.message);
          this.profile = {
            ...this.profile!,
            friendshipState: mapFriendshipState(response.friendshipState as unknown as number | string)
          };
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
