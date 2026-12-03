import { Component, inject, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { NavigationService } from '../../services/navigation.service';
import { PageLayoutComponent, ActionBarButton } from '../../components/page-layout/page-layout.component';
import { CrewmateIdCardComponent } from '../../components/crewmate-id-card/crewmate-id-card.component';
import { AuthService } from '../../services/auth.service';
import { ProfileService } from '../../services/profile.service';
import { ToastService } from '../../components/toast/toast.component';
import { CrewService } from '../../services/crew.service';
import { FleetService } from '../../services/fleet.service';
import { CryptoSessionService } from '../../services/crypto/crypto-session.service';
import { EncryptedImageCacheService } from '../../services/encrypted-image-cache.service';
import { UserProfile } from '../../models/profile.model';
import { buildUpdateProfileRequest } from '../../utils/update-profile-request.util';

@Component({
  selector: 'app-profile',
  standalone: true,
  imports: [
    CommonModule,
    PageLayoutComponent,
    CrewmateIdCardComponent
  ],
  templateUrl: './profile.component.html',
  styleUrl: './profile.component.css'
})
export class ProfileComponent implements OnInit {
  profile: UserProfile | null = null;
  isLoading = true;
  loadError = '';
  backButton!: ActionBarButton;
  crewId = 0;
  crewName: string | null = null;
  fleetName: string | null = null;
  avatarPreviewUrl: string | null = null;
  votesSaving = false;
  private encryptionUnlocked = false;

  private router = inject(Router);
  private navigation = inject(NavigationService);
  private authService = inject(AuthService);
  private profileService = inject(ProfileService);
  private crewService = inject(CrewService);
  private fleetService = inject(FleetService);
  private cryptoSession = inject(CryptoSessionService);
  private images = inject(EncryptedImageCacheService);
  private toastService = inject(ToastService);

  ngOnInit() {
    this.backButton = this.navigation.createBackButton(['/app/profile']);

    this.crewService.getMembership().subscribe({
      next: membership => {
        this.crewId = membership.crewId ?? 0;
        this.crewName = membership.crewName ?? null;
        void this.refreshAvatarPreview();
      }
    });

    this.fleetService.getStatus().subscribe({
      next: status => {
        this.fleetName = status.fleetName ?? null;
      }
    });

    this.encryptionUnlocked = this.cryptoSession.isUnlocked();
    this.cryptoSession.unlocked$.subscribe(unlocked => {
      this.encryptionUnlocked = unlocked;
      void this.refreshAvatarPreview();
    });

    this.loadProfile();
  }

  get roles(): string[] {
    return this.profile?.roles ?? [];
  }

  get stats() {
    return this.profile?.stats;
  }

  goTo(segment: string): void {
    void this.router.navigate(['/app/profile/user', segment]);
  }

  onLogout() {
    this.authService.logout();
    void this.router.navigate(['/sign-in']);
  }

  async onVotesInCrewProposalsChange(votes: boolean): Promise<void> {
    if (!this.profile || this.votesSaving) {
      return;
    }
    const previous = this.profile.votesInCrewProposals ?? true;
    if (previous === votes) {
      return;
    }

    this.votesSaving = true;
    this.profile = { ...this.profile, votesInCrewProposals: votes };

    try {
      const payload = buildUpdateProfileRequest(this.profile, { votesInCrewProposals: votes });
      const result = await firstValueFrom(this.profileService.updateProfile(payload));
      if (!result.success || !result.profile) {
        this.profile = { ...this.profile, votesInCrewProposals: previous };
        this.toastService.error(result.message || 'Failed to update voting preference');
        return;
      }
      this.profile = result.profile;
      this.toastService.success(votes ? 'You will vote in crew proposals' : 'Opted out of crew proposal votes');
    } catch {
      this.profile = { ...this.profile, votesInCrewProposals: previous };
      this.toastService.error('Failed to update voting preference');
    } finally {
      this.votesSaving = false;
    }
  }

  private loadProfile() {
    this.isLoading = true;
    this.loadError = '';

    this.profileService.getProfile().subscribe({
      next: profile => {
        this.profile = profile;
        this.authService.updateCurrentUser({
          id: profile.id,
          username: profile.username,
          email: profile.email
        });
        void this.refreshAvatarPreview();
        this.isLoading = false;
      },
      error: () => {
        this.loadError = 'Unable to load profile. Please try again.';
        this.isLoading = false;
        this.toastService.error(this.loadError);
      }
    });
  }

  private async refreshAvatarPreview() {
    const resourceId = this.profile?.avatarResourceId ?? null;
    if (!resourceId || !this.encryptionUnlocked) {
      this.avatarPreviewUrl = null;
      return;
    }

    this.avatarPreviewUrl = await this.images.getDataUrl(
      {},
      resourceId,
      'ProfileAvatar'
    );
  }
}
