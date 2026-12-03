import { Component, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router } from '@angular/router';
import { NavigationService } from '../../../services/navigation.service';
import { PageLayoutComponent, ActionBarButton } from '../../../components/page-layout/page-layout.component';
import { ConfirmDialogComponent } from '../../../components/confirm-dialog/confirm-dialog.component';
import { EntityIdCardComponent } from '../../../components/entity-id-card/entity-id-card.component';
import { FleetService } from '../../../services/fleet.service';
import { CrewService } from '../../../services/crew.service';
import { ToastService } from '../../../components/toast/toast.component';
import { ProposalCryptoService } from '../../../services/crypto/proposal-crypto.service';
import { CryptoSessionService } from '../../../services/crypto/crypto-session.service';
import { NotificationContentService } from '../../../services/notification-content.service';
import { Fleet } from '../../../models/fleet.model';

@Component({
  selector: 'app-edit-fleet',
  standalone: true,
  imports: [
    CommonModule,
    PageLayoutComponent,
    ConfirmDialogComponent,
    EntityIdCardComponent
  ],
  templateUrl: './edit-fleet.component.html',
  styleUrl: './edit-fleet.component.css'
})
export class EditFleetComponent implements OnInit {
  fleet: Fleet | null = null;
  loading = true;
  loadError = '';
  isOrganizer = false;
  showLeaveDialog = false;
  backButton!: ActionBarButton;
  fleetId = 0;
  imagePreviewUrl: string | null = null;

  private router = inject(Router);
  private navigation = inject(NavigationService);
  private fleetService = inject(FleetService);
  private crewService = inject(CrewService);
  private toastService = inject(ToastService);
  private proposalCrypto = inject(ProposalCryptoService);
  private cryptoSession = inject(CryptoSessionService);
  private notificationContent = inject(NotificationContentService);

  ngOnInit() {
    this.notificationContent.markVisited('/app/fleet/edit');
    this.backButton = this.navigation.createBackButton(['/app/fleet']);

    this.crewService.getMembership().subscribe({
      next: membership => {
        this.isOrganizer = !!membership.isOrganizer;
      }
    });

    this.cryptoSession.unlocked$.subscribe(() => void this.refreshImagePreview());
    this.loadFleet();
  }

  get givingSeasonContributions(): number {
    return this.fleet?.givingSeasonContributions ?? 0;
  }

  get libraryOfThingsContributions(): number {
    return this.fleet?.libraryOfThingsContributions ?? 0;
  }

  get totalContributions(): number {
    return this.fleet?.totalContributions
      ?? (this.givingSeasonContributions + this.libraryOfThingsContributions);
  }

  goTo(segment: string): void {
    void this.router.navigate(['/app/fleet/edit', segment]);
  }

  onLeaveFleet() {
    this.showLeaveDialog = true;
  }

  onConfirmLeave() {
    this.showLeaveDialog = false;
    this.fleetService.leaveFleet().subscribe({
      next: result => {
        if (!result.success) {
          this.toastService.error(result.message || 'Failed to leave fleet');
          return;
        }

        if (result.proposalsSubmitted) {
          this.toastService.success(result.message || 'Leave-fleet proposal submitted');
          void this.router.navigate(['/app/crew/proposals/list/pending']);
          return;
        }

        this.toastService.success(result.message);
        void this.router.navigate(['/app/fleet']);
      },
      error: err => this.toastService.error(err?.error?.message || 'Failed to leave fleet')
    });
  }

  onCancelLeave() {
    this.showLeaveDialog = false;
  }

  private loadFleet() {
    this.loading = true;
    this.loadError = '';
    this.fleetService.getCurrent().subscribe({
      next: result => {
        if (!result.success || !result.fleet) {
          this.loadError = result.message || 'Failed to load fleet';
          this.loading = false;
          return;
        }
        this.fleet = result.fleet;
        this.fleetId = result.fleet.id;
        void this.refreshImagePreview();
        this.loading = false;
      },
      error: () => {
        this.loadError = 'Failed to load fleet';
        this.loading = false;
      }
    });
  }

  private async refreshImagePreview() {
    const imageResourceId = this.fleet?.imageResourceId ?? null;
    if (!imageResourceId || !this.fleetId || !this.cryptoSession.isUnlocked()) {
      this.imagePreviewUrl = null;
      return;
    }

    this.imagePreviewUrl = await this.proposalCrypto.decryptImageDataUrl(
      { fleetId: this.fleetId },
      imageResourceId,
      'ImageAsset'
    );
  }
}
