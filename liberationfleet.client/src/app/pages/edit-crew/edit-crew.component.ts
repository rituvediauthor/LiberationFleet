import { Component, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router } from '@angular/router';
import { NavigationService } from '../../services/navigation.service';
import { PageLayoutComponent, ActionBarButton } from '../../components/page-layout/page-layout.component';
import { ConfirmDialogComponent } from '../../components/confirm-dialog/confirm-dialog.component';
import { EntityIdCardComponent } from '../../components/entity-id-card/entity-id-card.component';
import { CrewService } from '../../services/crew.service';
import { ToastService } from '../../components/toast/toast.component';
import { CryptoSessionService } from '../../services/crypto/crypto-session.service';
import { ProposalCryptoService } from '../../services/crypto/proposal-crypto.service';
import { NotificationContentService } from '../../services/notification-content.service';
import { Crew } from '../../models/crew.model';

@Component({
  selector: 'app-edit-crew',
  standalone: true,
  imports: [
    CommonModule,
    PageLayoutComponent,
    ConfirmDialogComponent,
    EntityIdCardComponent
  ],
  templateUrl: './edit-crew.component.html',
  styleUrl: './edit-crew.component.css'
})
export class EditCrewComponent implements OnInit {
  crew: Crew | null = null;
  loading = true;
  loadError = '';
  showLeaveDialog = false;
  backButton!: ActionBarButton;
  crewId = 0;
  imagePreviewUrl: string | null = null;

  private router = inject(Router);
  private navigation = inject(NavigationService);
  private crewService = inject(CrewService);
  private toastService = inject(ToastService);
  private cryptoSession = inject(CryptoSessionService);
  private proposalCrypto = inject(ProposalCryptoService);
  private notificationContent = inject(NotificationContentService);

  ngOnInit() {
    this.notificationContent.markVisited('/app/crew/edit');
    this.backButton = this.navigation.createBackButton(['/app/crew']);
    this.cryptoSession.unlocked$.subscribe(() => void this.refreshImagePreview());
    this.loadCrew();
  }

  get givingSeasonContributions(): number {
    return this.crew?.givingSeasonContributions ?? 0;
  }

  get libraryOfThingsContributions(): number {
    return this.crew?.libraryOfThingsContributions ?? 0;
  }

  get totalContributions(): number {
    return this.crew?.totalContributions
      ?? (this.givingSeasonContributions + this.libraryOfThingsContributions);
  }

  goTo(segment: string): void {
    void this.router.navigate(['/app/crew/edit', segment]);
  }

  onLeaveCrew() {
    this.showLeaveDialog = true;
  }

  onConfirmLeave() {
    this.showLeaveDialog = false;
    this.crewService.leaveCrew().subscribe({
      next: result => {
        this.crewService.clearMembershipCache();
        if (result.success) {
          this.toastService.success(result.message || 'You have left the crew.');
          void this.router.navigate(['/app/crew']);
          return;
        }
        this.toastService.error(result.message || 'Failed to leave crew');
        void this.router.navigate(['/app/crew']);
      },
      error: () => {
        this.crewService.clearMembershipCache();
        this.crewService.getMembership(true).subscribe({
          next: membership => {
            if (!membership?.hasCrew) {
              this.toastService.success('You have left the crew.');
            } else {
              this.toastService.error('Failed to leave crew');
            }
            void this.router.navigate(['/app/crew']);
          },
          error: () => {
            this.toastService.error('Failed to leave crew');
            void this.router.navigate(['/app/crew']);
          }
        });
      }
    });
  }

  onCancelLeave() {
    this.showLeaveDialog = false;
  }

  private loadCrew() {
    this.loading = true;
    this.loadError = '';
    this.crewService.getCurrentCrew().subscribe({
      next: result => {
        if (!result.success || !result.crew) {
          this.loadError = result.message || 'Failed to load crew';
          this.loading = false;
          return;
        }
        this.crew = result.crew;
        this.crewId = result.crew.id;
        void this.refreshImagePreview();
        this.loading = false;
      },
      error: () => {
        this.loadError = 'Failed to load crew';
        this.loading = false;
      }
    });
  }

  private async refreshImagePreview() {
    const imageResourceId = this.crew?.imageResourceId ?? null;
    if (!imageResourceId || !this.crewId || !this.cryptoSession.isUnlocked()) {
      this.imagePreviewUrl = null;
      return;
    }

    this.imagePreviewUrl = await this.proposalCrypto.decryptImageDataUrl(
      { crewId: this.crewId },
      imageResourceId,
      'ImageAsset'
    );
  }
}
