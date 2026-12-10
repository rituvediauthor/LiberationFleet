import { Component, OnDestroy, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ActivatedRoute, Router } from '@angular/router';
import { Subscription } from 'rxjs';
import { NavigationService } from '../../../services/navigation.service';
import { PageLayoutComponent, ActionBarButton } from '../../../components/page-layout/page-layout.component';
import { ContentBadgeComponent } from '../../../components/content-badge/content-badge.component';
import { CrewDashboardPreviewComponent } from '../../../components/crew-dashboard-preview/crew-dashboard-preview.component';
import { LibraryLotTabsComponent } from '../../../components/library-lot-tabs/library-lot-tabs.component';
import { NotificationService } from '../../../services/notification.service';
import { LibraryLotPreviewService } from '../../../services/library-lot-preview.service';
import { CrewService } from '../../../services/crew.service';
import { FleetService } from '../../../services/fleet.service';
import {
  CrewDashboardPreviewOpenTarget,
  LibraryDashboardPreview
} from '../../../models/crew-dashboard-preview.model';
import {
  LibraryLotScope,
  libraryLotParentHome,
  resolveLibraryLotScope
} from '../library-lot.util';

@Component({
  selector: 'app-library-hub',
  standalone: true,
  imports: [
    CommonModule,
    PageLayoutComponent,
    ContentBadgeComponent,
    CrewDashboardPreviewComponent,
    LibraryLotTabsComponent
  ],
  templateUrl: './library-hub.component.html',
  styleUrl: './library-hub.component.css'
})
export class LibraryHubComponent implements OnInit, OnDestroy {
  backButton!: ActionBarButton;
  scope: LibraryLotScope = 'crew';
  resourceCounts: Record<string, number> = {};
  crewId = 0;
  fleetId: number | null = null;
  fleetLibraryEnabled = true;
  fleetStatusLoading = false;
  fleetErrorMessage = '';

  customersPreview: LibraryDashboardPreview | null = null;
  myRequestsPreview: LibraryDashboardPreview | null = null;
  customersLoading = true;
  myRequestsLoading = true;

  private router = inject(Router);
  private route = inject(ActivatedRoute);
  private navigation = inject(NavigationService);
  private notificationService = inject(NotificationService);
  private lotPreview = inject(LibraryLotPreviewService);
  private crewService = inject(CrewService);
  private fleetService = inject(FleetService);
  private subscription?: Subscription;

  ngOnInit() {
    this.scope = resolveLibraryLotScope(this.route.snapshot.data['lotScope'] ?? this.route.snapshot.data['scope']);
    this.backButton = this.navigation.createBackButton(libraryLotParentHome(this.scope));

    this.notificationService.refreshBadges();
    this.subscription = this.notificationService.resourceCounts$.subscribe(counts => {
      this.resourceCounts = counts;
    });

    if (this.scope === 'fleet') {
      this.fleetStatusLoading = true;
      this.fleetService.getLibraryStatus().subscribe({
        next: status => {
          this.fleetStatusLoading = false;
          this.fleetLibraryEnabled = !!status.libraryOfThingsEnabled;
          if (!status.success) {
            this.fleetErrorMessage = status.message || 'Failed to load library status.';
            return;
          }
          if (!this.fleetLibraryEnabled) {
            this.fleetErrorMessage = 'Library of Things is not enabled for this fleet.';
          }
        },
        error: err => {
          this.fleetStatusLoading = false;
          this.fleetErrorMessage = err?.error?.message ?? err?.message ?? 'Failed to load library status.';
        }
      });
      this.fleetService.getCurrent().subscribe({
        next: result => {
          this.fleetId = result.fleet?.id ?? null;
        }
      });
    }

    this.crewService.getMembership().subscribe({
      next: membership => {
        this.crewId = membership.crewId ?? 0;
        void this.loadPreviews();
      },
      error: () => {
        this.customersLoading = false;
        this.myRequestsLoading = false;
      }
    });
  }

  ngOnDestroy() {
    this.subscription?.unsubscribe();
  }

  sectionBadgeCount(key: string): number {
    return this.resourceCounts[key] ?? 0;
  }

  openCustomers() {
    void this.router.navigate(['/app/crew/library-of-things/requests']);
  }

  openMyRequests() {
    void this.router.navigate(['/app/crew/library-of-things/requests/mine']);
  }

  openPreview(target: CrewDashboardPreviewOpenTarget) {
    if ('libraryKind' in target && target.libraryKind === 'request') {
      void this.router.navigate(['/app/crew/library-of-things/requests', target.request.requestId]);
    }
  }

  private async loadPreviews() {
    this.customersLoading = true;
    this.myRequestsLoading = true;
    try {
      const [customers, mine] = await Promise.all([
        this.lotPreview.loadIncomingRequestsPreview(this.crewId),
        this.lotPreview.loadMyRequestsPreview(this.crewId)
      ]);
      this.customersPreview = customers;
      this.myRequestsPreview = mine;
    } finally {
      this.customersLoading = false;
      this.myRequestsLoading = false;
    }
  }
}
