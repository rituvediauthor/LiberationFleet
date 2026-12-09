import { Component, OnDestroy, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ActivatedRoute, Router } from '@angular/router';
import { Subscription } from 'rxjs';
import { NavigationService } from '../../../services/navigation.service';
import { PageLayoutComponent, ActionBarButton } from '../../../components/page-layout/page-layout.component';
import { ContentBadgeComponent } from '../../../components/content-badge/content-badge.component';
import { CrewDashboardPreviewComponent } from '../../../components/crew-dashboard-preview/crew-dashboard-preview.component';
import { LibraryLotTabsComponent } from '../../../components/library-lot-tabs/library-lot-tabs.component';
import { LibraryLotPreviewService } from '../../../services/library-lot-preview.service';
import { NotificationService } from '../../../services/notification.service';
import { CrewService } from '../../../services/crew.service';
import { FleetService } from '../../../services/fleet.service';
import { AuthService } from '../../../services/auth.service';
import {
  CrewDashboardPreviewOpenTarget,
  LibraryDashboardPreview
} from '../../../models/crew-dashboard-preview.model';
import { LibraryOfferingKind } from '../../../models/library.model';
import {
  LibraryLotScope,
  libraryLotHomePath,
  libraryLotParentHome,
  resolveLibraryLotScope
} from '../library-lot.util';

type GarageSection = 'quests' | 'durable' | 'consumable' | 'services' | 'digital';

@Component({
  selector: 'app-library-lot-garage-hub',
  standalone: true,
  imports: [
    CommonModule,
    PageLayoutComponent,
    ContentBadgeComponent,
    CrewDashboardPreviewComponent,
    LibraryLotTabsComponent
  ],
  templateUrl: './library-lot-garage-hub.component.html',
  styleUrl: '../library-hub/library-hub.component.css'
})
export class LibraryLotGarageHubComponent implements OnInit, OnDestroy {
  backButton!: ActionBarButton;
  scope: LibraryLotScope = 'crew';
  crewId = 0;
  fleetId: number | null = null;
  viewerUserId = 0;
  resourceCounts: Record<string, number> = {};

  previews: Record<GarageSection, LibraryDashboardPreview | null> = {
    quests: null,
    durable: null,
    consumable: null,
    services: null,
    digital: null
  };
  loading: Record<GarageSection, boolean> = {
    quests: true,
    durable: true,
    consumable: true,
    services: true,
    digital: true
  };

  private router = inject(Router);
  private route = inject(ActivatedRoute);
  private navigation = inject(NavigationService);
  private lotPreview = inject(LibraryLotPreviewService);
  private notificationService = inject(NotificationService);
  private crewService = inject(CrewService);
  private fleetService = inject(FleetService);
  private authService = inject(AuthService);
  private subscription?: Subscription;

  ngOnInit() {
    this.scope = resolveLibraryLotScope(this.route.snapshot.data['lotScope'] ?? this.route.snapshot.data['scope']);
    this.backButton = this.navigation.createBackButton(libraryLotParentHome(this.scope));
    this.viewerUserId = this.authService.getCurrentUserId() ?? 0;

    this.subscription = this.notificationService.resourceCounts$.subscribe(counts => {
      this.resourceCounts = counts;
    });
    this.notificationService.refreshBadges();

    if (this.scope === 'fleet') {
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
        (Object.keys(this.loading) as GarageSection[]).forEach(key => {
          this.loading[key] = false;
        });
      }
    });
  }

  ngOnDestroy() {
    this.subscription?.unsubscribe();
  }

  sectionBadgeCount(key: string): number {
    return this.resourceCounts[key] ?? 0;
  }

  createOffering() {
    void this.router.navigate(['/app/crew/library-of-things/offerings/create']);
  }

  openQuests() {
    void this.router.navigate(['/app/crew/library-of-things/tasks'], {
      queryParams: { mine: '1' }
    });
  }

  openKind(kind: LibraryOfferingKind) {
    void this.router.navigate(['/app/crew/library-of-things/mine'], {
      queryParams: { kind }
    });
  }

  openPreview(target: CrewDashboardPreviewOpenTarget) {
    if (!('libraryKind' in target)) {
      return;
    }
    if (target.libraryKind === 'quest') {
      void this.router.navigate(['/app/crew/library-of-things/tasks', target.task.taskId]);
      return;
    }
    if (target.libraryKind === 'unit') {
      if (target.unit.offeringId) {
        void this.router.navigate(['/app/crew/library-of-things/offerings', target.unit.offeringId, 'edit']);
        return;
      }
      void this.router.navigateByUrl(libraryLotHomePath(this.scope, 'garage'));
    }
  }

  private async loadPreviews() {
    const kinds: Array<{ section: Exclude<GarageSection, 'quests'>; kind: LibraryOfferingKind }> = [
      { section: 'durable', kind: 'Durable' },
      { section: 'consumable', kind: 'Consumable' },
      { section: 'services', kind: 'Service' },
      { section: 'digital', kind: 'Digital' }
    ];

    await Promise.all([
      (async () => {
        try {
          this.previews.quests = await this.lotPreview.loadMyQuestsPreview(this.crewId, this.viewerUserId);
        } finally {
          this.loading.quests = false;
        }
      })(),
      ...kinds.map(async ({ section, kind }) => {
        try {
          this.previews[section] = await this.lotPreview.loadMyOfferingsPreview(kind, this.crewId);
        } finally {
          this.loading[section] = false;
        }
      })
    ]);
  }
}
