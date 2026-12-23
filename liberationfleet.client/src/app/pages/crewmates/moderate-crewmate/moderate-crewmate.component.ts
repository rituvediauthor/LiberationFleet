import { CommonModule } from '@angular/common';
import { Component, EventEmitter, Input, Output, inject } from '@angular/core';
import { Router } from '@angular/router';
import { KickReasonDialogComponent } from '../../../components/kick-reason-dialog/kick-reason-dialog.component';
import { ReportContentDialogComponent } from '../../../components/report-content-dialog/report-content-dialog.component';
import { CrewmateService } from '../../../services/crewmate.service';
import { ToastService } from '../../../components/toast/toast.component';
import { CrewmateFriendshipState, CrewmateProfile } from '../../../models/crewmate.model';

/** Safety and removal actions shown inline on another crewmate's detail page. */
@Component({
  selector: 'app-moderate-crewmate',
  standalone: true,
  imports: [
    CommonModule,
    KickReasonDialogComponent,
    ReportContentDialogComponent
  ],
  templateUrl: './moderate-crewmate.component.html',
  styleUrl: './moderate-crewmate.component.css'
})
export class ModerateCrewmateComponent {
  @Input({ required: true }) profile!: CrewmateProfile;
  @Input({ required: true }) userId!: number;

  @Output() friendshipStateChange = new EventEmitter<CrewmateFriendshipState>();
  @Output() profileReload = new EventEmitter<void>();

  actionLoading = false;
  showKickDialog = false;
  showKickFromSeasonDialog = false;
  showReportDialog = false;
  reportMode: 'report' | 'block' = 'report';

  private router = inject(Router);
  private crewmateService = inject(CrewmateService);
  private toastService = inject(ToastService);

  get isBlocked(): boolean {
    return this.profile?.friendshipState === 'blocked';
  }

  openReport(): void {
    this.reportMode = 'report';
    this.showReportDialog = true;
  }

  openBlock(): void {
    this.reportMode = 'block';
    this.showReportDialog = true;
  }

  onBlockToggle(): void {
    if (!this.isBlocked) {
      this.openBlock();
      return;
    }
    if (this.actionLoading) {
      return;
    }
    this.actionLoading = true;
    this.crewmateService.unblockCrewmate(this.userId).subscribe({
      next: response => {
        this.actionLoading = false;
        if (response.success) {
          this.toastService.success(response.message);
          this.friendshipStateChange.emit(response.friendshipState);
        } else {
          this.toastService.error(response.message || 'Action failed');
        }
      },
      error: () => {
        this.actionLoading = false;
        this.toastService.error('Action failed');
      }
    });
  }

  onReportDismissed(): void {
    this.showReportDialog = false;
  }

  onReportSubmitted(result: { blocked: boolean }): void {
    this.showReportDialog = false;
    if (result.blocked) {
      this.friendshipStateChange.emit('blocked');
    }
  }

  onKickCrewmate(): void {
    this.showKickDialog = true;
  }

  onKickCrewmateFromSeason(): void {
    this.showKickFromSeasonDialog = true;
  }

  onConfirmKick(reason: string): void {
    this.showKickDialog = false;
    if (this.actionLoading) {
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
    if (this.actionLoading) {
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
          this.profileReload.emit();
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
}
