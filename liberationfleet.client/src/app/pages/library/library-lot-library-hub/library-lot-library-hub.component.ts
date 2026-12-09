import { Component, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ActivatedRoute, Router } from '@angular/router';
import { NavigationService } from '../../../services/navigation.service';
import { PageLayoutComponent, ActionBarButton } from '../../../components/page-layout/page-layout.component';
import { CrewDashboardPreviewComponent } from '../../../components/crew-dashboard-preview/crew-dashboard-preview.component';
import { LibraryLotTabsComponent } from '../../../components/library-lot-tabs/library-lot-tabs.component';
import { LibraryLotPreviewService } from '../../../services/library-lot-preview.service';
import { CrewService } from '../../../services/crew.service';
import { FleetService } from '../../../services/fleet.service';
import {
  CrewDashboardPreviewOpenTarget,
  LibraryDashboardPreview
} from '../../../models/crew-dashboard-preview.model';
import { LibraryOfferingKind } from '../../../models/library.model';
import {
  LibraryLotScope,
  libraryLotBrowsePath,
  libraryLotParentHome,
  resolveLibraryLotScope
} from '../library-lot.util';

type BrowseSection = 'durable' | 'consumable' | 'services' | 'digital' | 'favorites';

@Component({
  selector: 'app-library-lot-library-hub',
  standalone: true,
  imports: [CommonModule, PageLayoutComponent, CrewDashboardPreviewComponent, LibraryLotTabsComponent],
  templateUrl: './library-lot-library-hub.component.html',
  styleUrl: '../library-hub/library-hub.component.css'
})
export class LibraryLotLibraryHubComponent implements OnInit {
  backButton!: ActionBarButton;
  scope: LibraryLotScope = 'crew';
  crewId = 0;
  fleetId: number | null = null;

  previews: Record<BrowseSection, LibraryDashboardPreview | null> = {
    durable: null,
    consumable: null,
    services: null,
    digital: null,
    favorites: null
  };
  loading: Record<BrowseSection, boolean> = {
    durable: true,
    consumable: true,
    services: true,
    digital: true,
    favorites: true
  };

  private router = inject(Router);
  private route = inject(ActivatedRoute);
  private navigation = inject(NavigationService);
  private lotPreview = inject(LibraryLotPreviewService);
  private crewService = inject(CrewService);
  private fleetService = inject(FleetService);

  ngOnInit() {
    this.scope = resolveLibraryLotScope(this.route.snapshot.data['lotScope'] ?? this.route.snapshot.data['scope']);
    this.backButton = this.navigation.createBackButton(libraryLotParentHome(this.scope));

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
        (Object.keys(this.loading) as BrowseSection[]).forEach(key => {
          this.loading[key] = false;
        });
      }
    });
  }

  openSection(section: BrowseSection) {
    void this.router.navigateByUrl(libraryLotBrowsePath(this.scope, section));
  }

  openPreview(target: CrewDashboardPreviewOpenTarget) {
    if (!('libraryKind' in target) || target.libraryKind !== 'unit') {
      return;
    }
    if (this.scope === 'fleet') {
      void this.router.navigate(['/app/fleet/library/units', target.unit.unitId]);
      return;
    }
    void this.router.navigate(['/app/crew/library-of-things/units', target.unit.unitId]);
  }

  private async loadPreviews() {
    const kinds: Array<{ section: BrowseSection; kind: LibraryOfferingKind }> = [
      { section: 'durable', kind: 'Durable' },
      { section: 'consumable', kind: 'Consumable' },
      { section: 'services', kind: 'Service' },
      { section: 'digital', kind: 'Digital' }
    ];

    await Promise.all([
      ...kinds.map(async ({ section, kind }) => {
        try {
          this.previews[section] = await this.lotPreview.loadUnitsPreview(this.scope, kind, this.crewId);
        } finally {
          this.loading[section] = false;
        }
      }),
      (async () => {
        try {
          this.previews.favorites = await this.lotPreview.loadFavoritesPreview(this.scope, this.crewId);
        } finally {
          this.loading.favorites = false;
        }
      })()
    ]);
  }
}
