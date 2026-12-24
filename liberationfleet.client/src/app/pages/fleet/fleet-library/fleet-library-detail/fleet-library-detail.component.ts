import { MentionTextComponent } from '../../../../components/mention-text/mention-text.component';
import { Component, OnInit, inject } from '@angular/core';

import { firstValueFrom } from 'rxjs';
import { ActivatedRoute, Router } from '@angular/router';
import { PageLayoutComponent, ActionBarButton } from '../../../../components/page-layout/page-layout.component';
import { LibraryImageCarouselComponent } from '../../../../components/library-image-carousel/library-image-carousel.component';
import { FleetService } from '../../../../services/fleet.service';
import { CrewService } from '../../../../services/crew.service';
import { LibraryCryptoService } from '../../../../services/crypto/library-crypto.service';
import { EncryptionContentService } from '../../../../services/encryption-content.service';
import { ToastService } from '../../../../components/toast/toast.component';
import { LibraryUnitDetail } from '../../../../models/library.model';
import { LibraryFavoriteButtonComponent } from '../../../../components/library-favorite-button/library-favorite-button.component';
import { NavigationService } from '../../../../services/navigation.service';
import { AdultContentGateComponent } from '../../../../components/adult-content-gate/adult-content-gate.component';
import { AdultContentService } from '../../../../services/adult-content.service';
import { AuthService } from '../../../../services/auth.service';
import { getUserIdFromToken } from '../../../../utils/jwt.util';

@Component({
    selector: 'app-fleet-library-detail',
    imports: [PageLayoutComponent, LibraryImageCarouselComponent, LibraryFavoriteButtonComponent, AdultContentGateComponent, MentionTextComponent],
    templateUrl: './fleet-library-detail.component.html',
    styleUrl: './fleet-library-detail.component.css'
})
export class FleetLibraryDetailComponent implements OnInit {
  backButton!: ActionBarButton;
  primaryActionButton: ActionBarButton | null = null;
  detail: LibraryUnitDetail | null = null;
  loading = true;
  errorMessage = '';
  unitId = 0;
  showAdultGate = false;
  private crewId = 0;
  private adultContentService = inject(AdultContentService);
  private authService = inject(AuthService);

  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private navigation = inject(NavigationService);
  private fleetService = inject(FleetService);
  private crewService = inject(CrewService);
  private libraryCrypto = inject(LibraryCryptoService);
  private encryptionContent = inject(EncryptionContentService);
  private toastService = inject(ToastService);

  ngOnInit() {
    const from = this.route.snapshot.queryParamMap.get('from') ?? 'durable';
    this.backButton = this.navigation.createBackButton([`/app/fleet/library/${from}`]);

    this.unitId = Number(this.route.snapshot.paramMap.get('unitId'));
    if (!this.unitId) {
      this.loading = false;
      this.errorMessage = 'Invalid item.';
      return;
    }

    this.crewService.getMembership().subscribe({
      next: membership => {
        this.crewId = membership.crewId ?? 0;
        this.loadDetail();
      },
      error: () => this.loadDetail()
    });
  }

  get carouselImages(): string[] {
    if (this.detail?.imageUrls?.length) {
      return this.detail.imageUrls;
    }
    return this.detail?.thumbnailUrl ? [this.detail.thumbnailUrl] : [];
  }

  get holderLabel(): string {
    if (this.detail?.offeringKind === 'Service') {
      return 'Offered by';
    }
    if (this.detail?.offeringKind === 'Consumable') {
      return 'From';
    }
    return 'Holder';
  }

  openFullDetail() {
    const from = this.route.snapshot.queryParamMap.get('from') ?? 'durable';
    void this.router.navigate(['/app/crew/library-of-things/units', this.unitId], {
      queryParams: { fromFleet: '1', from }
    });
  }

  private loadDetail() {
    this.fleetService.getLibraryUnit(this.unitId).subscribe({
      next: item => {
        void this.applyDetail(item);
      },
      error: err => {
        this.loading = false;
        this.errorMessage = err?.message ?? 'Failed to load item.';
        this.toastService.error(this.errorMessage);
      }
    });
  }

  onAdultGateConfirmed() {
    this.adultContentService.grantConsent(this.adultContentService.resourceKey('library', this.unitId));
    this.showAdultGate = false;
  }

  onAdultGateDeclined() {
    this.showAdultGate = false;
    this.backButton.onClick?.();
  }

  private async applyDetail(item: LibraryUnitDetail) {
    this.detail = item;
    const token = this.authService.getToken();
    const isOwn = !!token && getUserIdFromToken(token) === item.holderUserId;
    if (!isOwn && item.isAdultContent) {
      this.showAdultGate = await firstValueFrom(this.adultContentService.checkAgeGate(
        item.isAdultContent,
        this.adultContentService.resourceKey('library', this.unitId)
      ));
    }
    this.loading = false;
    this.updatePrimaryActionButton();

    try {
      await this.encryptionContent.whenReady();
      const decryptCrewId = item.crewId && item.crewId > 0 ? item.crewId : this.crewId;
      if (decryptCrewId <= 0 || (item.crewId && item.crewId !== this.crewId && this.crewId > 0)) {
        // Cross-crew fleet offerings cannot be decrypted with the viewer's crew key.
        return;
      }
      this.detail = await this.libraryCrypto.enrichUnitDetail(item, this.crewId || decryptCrewId);
      this.updatePrimaryActionButton();
    } catch {
      // Keep plaintext detail if enrichment fails.
    }
  }

  private updatePrimaryActionButton() {
    if (this.detail?.viewer?.canRecordAcquisition) {
      this.primaryActionButton = {
        label: 'Record acquisition',
        type: 'primary',
        onClick: () => this.openFullDetail()
      };
      return;
    }

    if (this.detail?.viewer?.canRequest) {
      this.primaryActionButton = {
        label: 'Request',
        type: 'primary',
        onClick: () => this.openFullDetail()
      };
      return;
    }

    this.primaryActionButton = null;
  }
}
