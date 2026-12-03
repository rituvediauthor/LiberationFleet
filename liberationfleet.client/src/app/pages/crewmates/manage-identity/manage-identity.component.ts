import { CommonModule } from '@angular/common';
import { Component, OnInit, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { PageLayoutComponent, ActionBarButton } from '../../../components/page-layout/page-layout.component';
import { NavigationService } from '../../../services/navigation.service';
import { CrewmateService } from '../../../services/crewmate.service';
import { ToastService } from '../../../components/toast/toast.component';
import { CrewmateListItem, CrewmateProfile } from '../../../models/crewmate.model';

@Component({
  selector: 'app-manage-identity',
  standalone: true,
  imports: [CommonModule, FormsModule, PageLayoutComponent],
  templateUrl: './manage-identity.component.html',
  styleUrl: './manage-identity.component.css'
})
export class ManageIdentityComponent implements OnInit {
  profile: CrewmateProfile | null = null;
  loading = true;
  actionLoading = false;
  errorMessage = '';
  userId = 0;
  mergeTargets: CrewmateListItem[] = [];
  mergeTargetUserId: number | null = null;
  backButton!: ActionBarButton;
  primaryButton: ActionBarButton | null = null;

  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private navigation = inject(NavigationService);
  private crewmateService = inject(CrewmateService);
  private toastService = inject(ToastService);

  get canMergePlaceholder(): boolean {
    return !!this.profile?.isPlaceholderMember && !!this.profile?.canManagePlaceholders;
  }

  get canRecoverOldAccount(): boolean {
    return !!this.profile && !this.profile.isSelf && !this.profile.isPlaceholderMember;
  }

  get showAnyIdentityAction(): boolean {
    return !!this.profile?.canClaimIdentity || this.canMergePlaceholder || this.canRecoverOldAccount;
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

  onClaimIdentity(): void {
    if (!this.profile?.canClaimIdentity || this.actionLoading) {
      return;
    }

    this.actionLoading = true;
    this.updateActionButtons();
    this.crewmateService.claimPlaceholderIdentity(this.userId).subscribe({
      next: response => {
        this.actionLoading = false;
        if (!response.success) {
          this.toastService.error(response.message || 'Failed to submit identity claim');
          if (response.proposalId) {
            void this.router.navigate(['/app/crew/proposals', response.proposalId]);
          }
          this.updateActionButtons();
          return;
        }

        this.toastService.success(response.message || 'Identity claim submitted');
        if (response.proposalId) {
          void this.router.navigate(['/app/crew/proposals', response.proposalId]);
        } else {
          this.updateActionButtons();
        }
      },
      error: () => {
        this.actionLoading = false;
        this.toastService.error('Failed to submit identity claim');
        this.updateActionButtons();
      }
    });
  }

  onMergePlaceholder(): void {
    if (!this.canMergePlaceholder || this.actionLoading) {
      return;
    }

    const targetUserId = Number(this.mergeTargetUserId);
    if (!Number.isFinite(targetUserId) || targetUserId <= 0) {
      this.toastService.error('Select a real crewmate to merge into.');
      return;
    }

    this.actionLoading = true;
    this.updateActionButtons();
    this.crewmateService.mergePlaceholderIntoUser(this.userId, targetUserId).subscribe({
      next: response => {
        this.actionLoading = false;
        if (!response.success) {
          this.toastService.error(response.message || 'Failed to merge placeholder');
          if (response.proposalId) {
            void this.router.navigate(['/app/crew/proposals', response.proposalId]);
          }
          this.updateActionButtons();
          return;
        }

        this.toastService.success(response.message || 'Placeholder merged');
        void this.router.navigate(['/app/crew/crewmates', targetUserId]);
      },
      error: err => {
        this.actionLoading = false;
        const apiMessage =
          err?.error?.message
          || err?.error?.Message
          || (typeof err?.error === 'string' ? err.error : null);
        this.toastService.error(apiMessage || 'Failed to merge placeholder');
        this.updateActionButtons();
      }
    });
  }

  onRecoverOldAccount(): void {
    if (!this.canRecoverOldAccount || this.actionLoading) {
      return;
    }

    void this.router.navigate(['/app/account-recovery', this.userId]);
  }

  onMergeTargetChange(): void {
    this.updateActionButtons();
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
        } else {
          this.profile = response.profile;
          this.loadMergeTargets();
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

  private loadMergeTargets(): void {
    if (!this.canMergePlaceholder) {
      this.mergeTargets = [];
      this.mergeTargetUserId = null;
      return;
    }

    this.crewmateService.getCrewmates().subscribe({
      next: response => {
        this.mergeTargets = (response.items ?? []).filter(
          item => !item.isPlaceholderMember && item.userId !== this.userId
        );
        this.updateActionButtons();
      },
      error: () => {
        this.mergeTargets = [];
        this.updateActionButtons();
      }
    });
  }

  private updateActionButtons(): void {
    if (this.canRecoverOldAccount) {
      this.primaryButton = {
        label: 'Start Recovery',
        type: 'primary',
        disabled: this.actionLoading,
        onClick: () => this.onRecoverOldAccount()
      };
      return;
    }

    this.primaryButton = null;
  }
}
