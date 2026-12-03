import { CommonModule } from '@angular/common';
import { Component, OnInit, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { PageLayoutComponent, ActionBarButton } from '../../../components/page-layout/page-layout.component';
import { NavigationService } from '../../../services/navigation.service';
import { CrewmateService } from '../../../services/crewmate.service';
import { ToastService } from '../../../components/toast/toast.component';
import { CrewmateProfile } from '../../../models/crewmate.model';
import { forkJoin, of } from 'rxjs';

@Component({
  selector: 'app-manage-permissions',
  standalone: true,
  imports: [CommonModule, FormsModule, PageLayoutComponent],
  templateUrl: './manage-permissions.component.html',
  styleUrl: './manage-permissions.component.css'
})
export class ManagePermissionsComponent implements OnInit {
  profile: CrewmateProfile | null = null;
  loading = true;
  actionLoading = false;
  errorMessage = '';
  userId = 0;
  backButton!: ActionBarButton;
  primaryButton: ActionBarButton | null = null;

  overrideAttachments = false;
  overrideProposals = false;

  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private navigation = inject(NavigationService);
  private crewmateService = inject(CrewmateService);
  private toastService = inject(ToastService);

  get canOverrideAlone(): boolean {
    return !!this.profile?.canToggleCanAttachFiles;
  }

  get canEditOverrides(): boolean {
    return !!this.profile
      && (this.profile.canToggleCanAttachFiles
        || this.profile.canProposeAttachFilesGrant
        || this.profile.canProposeCreateProposalsGrant);
  }

  get canEditAttachmentOverride(): boolean {
    return !!this.profile
      && (this.profile.canToggleCanAttachFiles || this.profile.canProposeAttachFilesGrant);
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

  onOverrideDraftChange(): void {
    this.updateActionButtons();
  }

  onSubmitOverrides(): void {
    if (!this.profile || this.actionLoading || !this.canEditOverrides) {
      return;
    }

    const currentAttachOverride = this.currentAttachmentOverride();
    const currentProposalOverride = !!this.profile.canCreateProposals;
    const attachChanged = this.overrideAttachments !== currentAttachOverride;
    const proposalChanged = this.overrideProposals !== currentProposalOverride;

    if (!attachChanged && !proposalChanged) {
      this.toastService.error('Change at least one override before continuing.');
      return;
    }

    if (this.canOverrideAlone) {
      this.applyDirectOverrides(attachChanged, proposalChanged);
      return;
    }

    this.applyProposedOverrides(attachChanged, proposalChanged);
  }

  private applyDirectOverrides(attachChanged: boolean, proposalChanged: boolean): void {
    if (!this.profile) {
      return;
    }

    this.actionLoading = true;
    this.updateActionButtons();

    const attach$ = attachChanged && this.profile.canToggleCanAttachFiles
      ? this.crewmateService.toggleCanAttachFiles(this.userId, this.overrideAttachments)
      : of(null);

    const proposal$ = proposalChanged && this.overrideProposals && this.profile.canProposeCreateProposalsGrant
      ? this.crewmateService.proposeProposalPermission(this.userId)
      : of(null);

    forkJoin({ attach: attach$, proposal: proposal$ }).subscribe({
      next: result => {
        this.actionLoading = false;
        let navigated = false;

        if (result.attach && !result.attach.success) {
          this.toastService.error(result.attach.message || 'Failed to update attachment override');
          this.updateActionButtons();
          return;
        }

        if (result.proposal && !result.proposal.success) {
          this.toastService.error(result.proposal.message || 'Failed to submit proposal override');
          this.updateActionButtons();
          return;
        }

        if (result.attach?.success) {
          this.toastService.success(result.attach.message || 'Attachment override updated');
        }
        if (result.proposal?.success) {
          this.toastService.success(result.proposal.message || 'Proposal override submitted');
          if (result.proposal.proposalId) {
            navigated = true;
            void this.router.navigate(['/app/crew/proposals', result.proposal.proposalId]);
          }
        }

        if (!navigated) {
          this.loadProfile();
        }
      },
      error: () => {
        this.actionLoading = false;
        this.toastService.error('Failed to apply overrides');
        this.updateActionButtons();
      }
    });
  }

  private applyProposedOverrides(attachChanged: boolean, proposalChanged: boolean): void {
    if (!this.profile) {
      return;
    }

    const requests = [];
    if (attachChanged && this.overrideAttachments && this.profile.canProposeAttachFilesGrant) {
      requests.push(this.crewmateService.proposeAttachPermission(this.userId));
    }
    if (proposalChanged && this.overrideProposals && this.profile.canProposeCreateProposalsGrant) {
      requests.push(this.crewmateService.proposeProposalPermission(this.userId));
    }

    if (requests.length === 0) {
      this.toastService.error(
        'You can only propose turning overrides on. Select at least one eligible override.'
      );
      return;
    }

    this.actionLoading = true;
    this.updateActionButtons();
    forkJoin(requests).subscribe({
      next: responses => {
        this.actionLoading = false;
        const failed = responses.find(response => !response.success);
        if (failed) {
          this.toastService.error(failed.message || 'Failed to submit override proposal');
          this.updateActionButtons();
          return;
        }

        const proposalId = responses.find(response => !!response.proposalId)?.proposalId;
        this.toastService.success(
          responses[0]?.message || 'Override proposal submitted'
        );
        if (proposalId) {
          void this.router.navigate(['/app/crew/proposals', proposalId]);
        } else {
          this.loadProfile();
        }
      },
      error: () => {
        this.actionLoading = false;
        this.toastService.error('Failed to submit override proposal');
        this.updateActionButtons();
      }
    });
  }

  private currentAttachmentOverride(): boolean {
    if (!this.profile) {
      return false;
    }
    if (this.profile.attachmentsDenied) {
      return false;
    }
    return !!this.profile.canAttachFiles;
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
          this.overrideAttachments = this.currentAttachmentOverride();
          this.overrideProposals = !!response.profile.canCreateProposals;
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
    if (!this.canEditOverrides) {
      this.primaryButton = null;
      return;
    }

    this.primaryButton = {
      label: this.canOverrideAlone ? 'Override' : 'Propose Override',
      type: 'primary',
      disabled: this.actionLoading,
      onClick: () => this.onSubmitOverrides()
    };
  }
}
