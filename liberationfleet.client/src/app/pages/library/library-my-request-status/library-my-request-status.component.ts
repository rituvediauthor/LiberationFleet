import { Component, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ActivatedRoute, Router } from '@angular/router';
import { NavigationService } from '../../../services/navigation.service';
import { PageLayoutComponent, ActionBarButton } from '../../../components/page-layout/page-layout.component';
import { LibraryItemCardComponent } from '../../../components/library-item-card/library-item-card.component';
import { ContentBadgeComponent } from '../../../components/content-badge/content-badge.component';
import { LibraryRequestMessagePreviewComponent } from '../../../components/library-request-message-preview/library-request-message-preview.component';
import { NotificationService } from '../../../services/notification.service';
import { LibraryService } from '../../../services/library.service';
import { LibraryCryptoService } from '../../../services/crypto/library-crypto.service';
import { CrewService } from '../../../services/crew.service';
import { ToastService } from '../../../components/toast/toast.component';
import { EncryptionContentService } from '../../../services/encryption-content.service';
import { LibraryRequestListItem, LibraryRequestMessage } from '../../../models/library.model';

@Component({
  selector: 'app-library-my-request-status',
  standalone: true,
  imports: [
    CommonModule,
    PageLayoutComponent,
    LibraryItemCardComponent,
    ContentBadgeComponent,
    LibraryRequestMessagePreviewComponent
  ],
  templateUrl: './library-my-request-status.component.html',
  styleUrl: './library-my-request-status.component.css'
})
export class LibraryMyRequestStatusComponent implements OnInit {
  backButton!: ActionBarButton;
  items: LibraryRequestListItem[] = [];
  loading = true;
  errorMessage = '';
  crewId = 0;
  pageTitle = 'Requests';
  emptyMessage = 'No requests in this status.';
  resourceCounts: Record<string, number> = {};
  private statusFilter = 'Open';

  private router = inject(Router);
  private route = inject(ActivatedRoute);
  private navigation = inject(NavigationService);
  private libraryService = inject(LibraryService);
  private libraryCrypto = inject(LibraryCryptoService);
  private crewService = inject(CrewService);
  private toastService = inject(ToastService);
  private notificationService = inject(NotificationService);
  private encryptionContent = inject(EncryptionContentService);

  ngOnInit() {
    this.backButton = this.navigation.createBackButton(['/app/crew/library-of-things/requests/mine']);
    this.statusFilter = this.route.snapshot.data['requestStatus'] ?? 'Open';
    if (this.statusFilter === 'Fulfilled') {
      this.pageTitle = 'Fulfilled Requests';
      this.emptyMessage = 'You have no fulfilled requests.';
    } else {
      this.pageTitle = 'Pending Requests';
      this.emptyMessage = 'You have no pending requests.';
    }

    this.notificationService.refreshBadges();
    this.notificationService.resourceCounts$.subscribe(counts => {
      this.resourceCounts = counts;
    });

    this.crewService.getMembership().subscribe({
      next: membership => {
        this.crewId = membership.crewId ?? 0;
        this.loadItems();
      },
      error: () => {
        this.loading = false;
        this.errorMessage = 'Failed to load crew membership.';
      }
    });
  }

  requestBadgeCount(requestId: number): number {
    return this.resourceCounts[`library-request:${requestId}`] ?? 0;
  }

  openRequest(item: LibraryRequestListItem) {
    this.router.navigate(['/app/crew/library-of-things/requests', item.requestId], {
      queryParams: { from: this.statusFilter === 'Fulfilled' ? 'fulfilled' : 'pending' }
    });
  }

  openRequestChat(item: LibraryRequestListItem, _message?: LibraryRequestMessage) {
    void this.router.navigate(['/app/crew/library-of-things/requests', item.requestId, 'chat']);
  }

  toCardItem(item: LibraryRequestListItem) {
    return this.libraryCrypto.toListItem({
      unitId: item.unitId,
      offeringId: item.offeringId,
      crewId: item.crewId,
      crewName: item.crewName,
      holderUserId: item.holderUserId,
      holderUsername: item.holderUsername,
      title: item.title,
      descriptionPreview: item.fullPurpose ?? item.purposePreview,
      categories: item.categories,
      thumbnailResourceId: item.thumbnailResourceId,
      thumbnailUrl: item.thumbnailUrl,
      hasEncryptedContent: item.hasEncryptedContent,
      isAdultContent: item.isAdultContent,
      offeringKind: item.offeringKind,
      unitStatus: '',
      valuePerUnit: 0,
      unitLabel: null,
      viewer: { isHolder: false, canRequest: false }
    });
  }

  formatDateRange(item: LibraryRequestListItem): string {
    if (item.offeringKind === 'Consumable' || item.offeringKind === 'Digital') {
      return this.formatDate(item.createdAt);
    }
    return `${this.formatDate(item.neededByStart)} – ${this.formatDate(item.neededByEnd)}`;
  }

  private formatDate(value: string): string {
    return new Date(value).toLocaleDateString();
  }

  private loadItems() {
    this.loading = true;
    this.errorMessage = '';

    this.libraryService.getMyRequests().subscribe({
      next: items => {
        const filtered = items
          .filter(item => item.status === this.statusFilter)
          .sort((a, b) => new Date(a.neededByStart).getTime() - new Date(b.neededByStart).getTime());
        void this.applyItems(filtered);
      },
      error: err => {
        this.loading = false;
        this.errorMessage = err?.message ?? 'Failed to load requests';
        this.toastService.error(this.errorMessage);
      }
    });
  }

  private async applyItems(items: LibraryRequestListItem[]) {
    try {
      await this.encryptionContent.whenReady();
      this.items = await this.libraryCrypto.enrichRequestListItems(items, this.crewId);
    } catch {
      this.items = items;
    } finally {
      this.loading = false;
    }
  }
}
