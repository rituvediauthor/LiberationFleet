import { CommonModule } from '@angular/common';
import { Component, OnInit, inject } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { PageLayoutComponent, ActionBarButton } from '../../../components/page-layout/page-layout.component';
import { NavigationService } from '../../../services/navigation.service';
import { CrewmateService } from '../../../services/crewmate.service';
import { ToastService } from '../../../components/toast/toast.component';
import { CrewmateProfile } from '../../../models/crewmate.model';

@Component({
  selector: 'app-manage-roles',
  standalone: true,
  imports: [CommonModule, RouterLink, PageLayoutComponent],
  templateUrl: './manage-roles.component.html',
  styleUrl: './manage-roles.component.css'
})
export class ManageRolesComponent implements OnInit {
  profile: CrewmateProfile | null = null;
  loading = true;
  actionLoading = false;
  errorMessage = '';
  userId = 0;
  selectedRoles = new Set<string>();
  backButton!: ActionBarButton;
  primaryButton: ActionBarButton | null = null;
  secondaryButton: ActionBarButton | null = null;

  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private navigation = inject(NavigationService);
  private crewmateService = inject(CrewmateService);
  private toastService = inject(ToastService);

  get hasSelectedRoles(): boolean {
    return this.selectedRoles.size > 0;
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

  isRoleSelected(role: string): boolean {
    return this.selectedRoles.has(role);
  }

  toggleRoleSelection(role: string): void {
    if (this.selectedRoles.has(role)) {
      this.selectedRoles.delete(role);
    } else {
      this.selectedRoles.add(role);
    }
    this.updateActionButtons();
  }

  onNominate(): void {
    void this.router.navigate(['/app/crew/crewmates', this.userId, 'nominate-roles']);
  }

  onDemote(): void {
    if (!this.profile || this.actionLoading || this.selectedRoles.size === 0) {
      return;
    }

    this.actionLoading = true;
    this.updateActionButtons();
    this.crewmateService.demoteRoles(this.userId, [...this.selectedRoles]).subscribe({
      next: response => {
        this.actionLoading = false;
        if (!response.success) {
          this.toastService.error(response.message || 'Failed to update roles');
          if (response.proposalId) {
            void this.router.navigate(['/app/crew/proposals', response.proposalId]);
          }
          this.updateActionButtons();
          return;
        }

        this.toastService.success(
          response.message
            || (response.proposalId ? 'Demotion proposal submitted' : 'Roles updated')
        );
        this.selectedRoles.clear();
        if (response.proposalId) {
          void this.router.navigate(['/app/crew/proposals', response.proposalId]);
        } else {
          this.loadProfile();
        }
      },
      error: () => {
        this.actionLoading = false;
        this.toastService.error('Failed to update roles');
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
        } else {
          this.profile = response.profile;
          this.selectedRoles.clear();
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

    this.primaryButton = {
      label: 'Nominate roles',
      type: 'primary',
      disabled: this.actionLoading,
      onClick: () => this.onNominate()
    };

    this.secondaryButton = this.hasSelectedRoles
      ? {
          label: 'Demote selected',
          type: 'secondary',
          disabled: this.actionLoading,
          onClick: () => this.onDemote()
        }
      : null;
  }
}
