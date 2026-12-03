import { CommonModule } from '@angular/common';
import { Component, OnInit, inject } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { PageLayoutComponent, ActionBarButton } from '../../../components/page-layout/page-layout.component';
import { ConfirmDialogComponent } from '../../../components/confirm-dialog/confirm-dialog.component';
import { KickReasonDialogComponent } from '../../../components/kick-reason-dialog/kick-reason-dialog.component';
import { ReportContentDialogComponent } from '../../../components/report-content-dialog/report-content-dialog.component';
import { NavigationService } from '../../../services/navigation.service';
import { CrewmateService } from '../../../services/crewmate.service';
import { ToastService } from '../../../components/toast/toast.component';
import { CrewmateProfile } from '../../../models/crewmate.model';

@Component({
  selector: 'app-moderate-crewmate',
  standalone: true,
  imports: [
    CommonModule,
    PageLayoutComponent,
    ConfirmDialogComponent,
    KickReasonDialogComponent,
    ReportContentDialogComponent
  ],
  templateUrl: './moderate-crewmate.component.html',
  styleUrl: './moderate-crewmate.component.css'
})
export class ModerateCrewmateComponent implements OnInit {
  profile: CrewmateProfile | null = null;
  loading = true;
  actionLoading = false;
  errorMessage = '';
  userId = 0;
  showBlockDialog = false;
  showKickDialog = false;
  showKickFromSeasonDialog = false;
  showReportDialog = false;
  backButton!: ActionBarButton;

  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private navigation = inject(NavigationService);
  private crewmateService = inject(CrewmateService);
  private toastService = inject(ToastService);

  get isBlocked(): boolean {
    return this.profile?.friendshipState === 'blocked';
  }

  ngOnInit(): void {
    this.userId = Number(this.route.snapshot.paramMap.get('id'));
    this.backButton = this.navigation.createBackButton(['/app/crew/crewmates', String(this.userId)]);

    if (!this.userId) {
      this.loading = false;
      this.errorMessage = 'Invalid crewmate.';
      return;
    }

    this.loadProfile();
  }

  onBlockCrewmate(): void {
    if (this.isBlocked) {
      this.runFriendshipAction(() => this.crewmateService.unblockCrewmate(this.userId));
      return;
    }
    this.showBlockDialog = true;
  }

  onConfirmBlock(): void {
    this.showBlockDialog = false;
    this.runFriendshipAction(() => this.crewmateService.blockCrewmate(this.userId));
  }

  onCancelBlock(): void {
    this.showBlockDialog = false;
  }

  onReportCrewmate(): void {
    this.showReportDialog = true;
  }

  onReportDismissed(): void {
    this.showReportDialog = false;
  }

  onReportSubmitted(): void {
    this.showReportDialog = false;
  }

  onKickCrewmate(): void {
    this.showKickDialog = true;
  }

  onKickCrewmateFromSeason(): void {
    this.showKickFromSeasonDialog = true;
  }

  onConfirmKick(reason: string): void {
    this.showKickDialog = false;
    if (!this.profile || this.actionLoading) {
      return;
    }

    this.actionLoading = true;
    this.crewmateService.kickCrewmate(this.userId, reason).subscribe({
      next: response => {
        this.actionLoading = false;
        if (!response.success) {
          this.toastService.error(response.message || 'Failed to submit kick proposal');
          if (response.proposalId) {
            void this.router.navigate(['/app/crew/proposals', response.proposalId]);
          }
          return;
        }

        this.toastService.success(response.message || 'Kick proposal submitted');
        if (response.proposalId) {
          void this.router.navigate(['/app/crew/proposals', response.proposalId]);
        }
      },
      error: () => {
        this.actionLoading = false;
        this.toastService.error('Failed to submit kick proposal');
      }
    });
  }

  onConfirmKickFromSeason(reason: string): void {
    this.showKickFromSeasonDialog = false;
    if (!this.profile || this.actionLoading) {
      return;
    }

    this.actionLoading = true;
    this.crewmateService.kickCrewmateFromSeason(this.userId, reason).subscribe({
      next: response => {
        this.actionLoading = false;
        if (!response.success) {
          this.toastService.error(response.message || 'Failed to submit season kick proposal');
          if (response.proposalId) {
            void this.router.navigate(['/app/crew/proposals', response.proposalId]);
          }
          return;
        }

        this.toastService.success(response.message || 'Season kick proposal submitted');
        if (response.proposalId) {
          void this.router.navigate(['/app/crew/proposals', response.proposalId]);
        } else {
          this.loadProfile();
        }
      },
      error: () => {
        this.actionLoading = false;
        this.toastService.error('Failed to submit season kick proposal');
      }
    });
  }

  onCancelKick(): void {
    this.showKickDialog = false;
  }

  onCancelKickFromSeason(): void {
    this.showKickFromSeasonDialog = false;
  }

  private runFriendshipAction(action: () => ReturnType<CrewmateService['blockCrewmate']>): void {
    if (!this.profile || this.actionLoading) {
      return;
    }

    this.actionLoading = true;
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
      },
      error: () => {
        this.actionLoading = false;
        this.toastService.error('Action failed');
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
        } else if (response.profile.isSelf) {
          this.errorMessage = 'You cannot moderate your own profile.';
          this.profile = null;
        } else {
          this.profile = response.profile;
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
}
