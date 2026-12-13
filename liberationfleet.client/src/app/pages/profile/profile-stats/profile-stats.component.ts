import { Component, OnInit, inject } from '@angular/core';
import { AsyncPipe, CommonModule } from '@angular/common';
import { Router } from '@angular/router';
import { NavigationService } from '../../../services/navigation.service';
import { PageLayoutComponent, ActionBarButton } from '../../../components/page-layout/page-layout.component';
import { ProfileService } from '../../../services/profile.service';
import { ToastService } from '../../../components/toast/toast.component';
import { UserProfile } from '../../../models/profile.model';
import { navigateToDonate, shouldShowDonateCtas$ } from '../../../utils/donation-nav.util';

@Component({
  selector: 'app-profile-stats',
  standalone: true,
  imports: [CommonModule, AsyncPipe, PageLayoutComponent],
  templateUrl: './profile-stats.component.html',
  styleUrls: ['../profile-panel.css']
})
export class ProfileStatsComponent implements OnInit {
  profile: UserProfile | null = null;
  isLoading = true;
  loadError = '';
  backButton!: ActionBarButton;
  readonly currentYear = new Date().getFullYear();
  readonly showDonateCta$ = shouldShowDonateCtas$();

  private router = inject(Router);
  private navigation = inject(NavigationService);
  private profileService = inject(ProfileService);
  private toastService = inject(ToastService);

  ngOnInit(): void {
    this.backButton = this.navigation.createBackButton(['/app/profile/user']);
    this.loadProfile();
  }

  get stats() {
    return this.profile?.stats;
  }

  goToDonate(event?: Event) {
    event?.preventDefault();
    navigateToDonate(this.router);
  }

  private loadProfile() {
    this.isLoading = true;
    this.loadError = '';
    this.profileService.getProfile().subscribe({
      next: profile => {
        this.profile = profile;
        this.isLoading = false;
      },
      error: () => {
        this.loadError = 'Unable to load stats. Please try again.';
        this.isLoading = false;
        this.toastService.error(this.loadError);
      }
    });
  }
}
