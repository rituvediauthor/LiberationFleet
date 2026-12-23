import { AfterViewInit, Component, ElementRef, OnDestroy, OnInit, ViewChild, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { NavigationService } from '../../../services/navigation.service';
import { Subject, debounceTime, distinctUntilChanged, takeUntil } from 'rxjs';
import { PageLayoutComponent, ActionBarButton } from '../../../components/page-layout/page-layout.component';
import { LibraryItemCardComponent } from '../../../components/library-item-card/library-item-card.component';
import { LibraryCategoryPickerComponent } from '../../../components/library-category-picker/library-category-picker.component';
import { LibraryService } from '../../../services/library.service';
import { LibraryCryptoService } from '../../../services/crypto/library-crypto.service';
import { CrewService } from '../../../services/crew.service';
import { ToastService } from '../../../components/toast/toast.component';
import { EncryptionContentService } from '../../../services/encryption-content.service';
import { NotificationContentService } from '../../../services/notification-content.service';
import {
  LibraryCategory,
  LibraryOfferingKind,
  LibraryOfferingListItem,
  LibraryPriorityTierAudienceMember,
  LibraryUnitListItem
} from '../../../models/library.model';
import { LibraryTierAudienceDialogComponent } from '../../../components/library-tier-audience-dialog/library-tier-audience-dialog.component';
import { FleetService } from '../../../services/fleet.service';

@Component({
  selector: 'app-library-my-offerings',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    PageLayoutComponent,
    LibraryItemCardComponent,
    LibraryCategoryPickerComponent,
    LibraryTierAudienceDialogComponent
  ],
  templateUrl: './library-my-offerings.component.html',
  styleUrl: './library-my-offerings.component.css'
})
export class LibraryMyOfferingsComponent implements OnInit, AfterViewInit, OnDestroy {
  @ViewChild('loadMoreSentinel') loadMoreSentinel?: ElementRef<HTMLElement>;

  backButton!: ActionBarButton;
  displayItems: { offering: LibraryOfferingListItem; card: LibraryUnitListItem }[] = [];
  categories: LibraryCategory[] = [];
  selectedCategoryIds: number[] = [];
  searchQuery = '';
  loading = true;
  loadingMore = false;
  hasMore = false;
  errorMessage = '';
  showFilters = false;
  crewId = 0;
  hasFleet = false;
  fleetId = 0;
  audienceDialogOpen = false;
  audienceDialogLoading = false;
  audienceDialogError: string | null = null;
  audienceDialogTitle = 'Who can see this?';
  audienceDialogSubtitle: string | null = null;
  audienceDialogItems: LibraryPriorityTierAudienceMember[] = [];
  audienceDialogCrewId: number | null = null;
  audienceDialogFleetId: number | null = null;
  private audienceLoadSeq = 0;

  private readonly pageSize = 30;
  private router = inject(Router);
  private route = inject(ActivatedRoute);
  kindFilter: LibraryOfferingKind | null = null;

  private navigation = inject(NavigationService);
  private libraryService = inject(LibraryService);
  private libraryCrypto = inject(LibraryCryptoService);
  private crewService = inject(CrewService);
  private toastService = inject(ToastService);
  private encryptionContent = inject(EncryptionContentService);
  private notificationContent = inject(NotificationContentService);
  private fleetService = inject(FleetService);
  private searchChanges$ = new Subject<string>();
  private destroy$ = new Subject<void>();
  private listObserver?: IntersectionObserver;
  private loadedOfferings: LibraryOfferingListItem[] = [];

  constructor() {
    this.backButton = this.navigation.createBackButton(['/app/crew/library-of-things/home/garage']);
  }

  ngOnInit() {
    const kind = this.route.snapshot.queryParamMap.get('kind');
    if (kind === 'Durable' || kind === 'Consumable' || kind === 'Service' || kind === 'Digital') {
      this.kindFilter = kind;
    }

    this.notificationContent.markVisited('/app/crew/library-of-things/mine');
    this.crewService.getMembership().subscribe({
      next: membership => {
        this.crewId = membership.crewId ?? 0;
        this.loadItems(true);
      },
      error: () => {
        this.loading = false;
        this.errorMessage = 'Failed to load crew membership.';
      }
    });

    this.fleetService.getCurrent().subscribe({
      next: result => {
        if (!result.success || !result.fleet) {
          this.hasFleet = false;
          this.fleetId = 0;
          return;
        }
        this.hasFleet = true;
        this.fleetId = result.fleet.id;
      },
      error: () => {
        this.hasFleet = false;
        this.fleetId = 0;
      }
    });

    this.libraryService.getCategories({ inUseOnly: true }).subscribe({
      next: categories => {
        this.categories = categories;
      },
      error: () => {
        this.toastService.error('Failed to load categories');
      }
    });

    this.searchChanges$
      .pipe(debounceTime(300), distinctUntilChanged(), takeUntil(this.destroy$))
      .subscribe(() => this.loadItems(true));
  }

  ngAfterViewInit() {
    this.setupLoadMoreObserver();
  }

  ngOnDestroy() {
    this.listObserver?.disconnect();
    this.destroy$.next();
    this.destroy$.complete();
  }

  onSearchChange() {
    this.searchChanges$.next(this.searchQuery);
  }

  toggleFilters() {
    this.showFilters = !this.showFilters;
  }

  onCategoriesChange(categoryIds: number[]) {
    this.selectedCategoryIds = categoryIds;
    this.loadItems(true);
  }

  openItem(item: LibraryOfferingListItem) {
    if (this.canEdit(item)) {
      void this.router.navigate(['/app/crew/library-of-things/offerings', item.offeringId, 'edit']);
      return;
    }

    if (item.unitId) {
      void this.router.navigate(['/app/crew/library-of-things/units', item.unitId], {
        queryParams: { from: 'mine' }
      });
    }
  }

  canOpen(offering: LibraryOfferingListItem): boolean {
    return this.canEdit(offering) || !!offering.unitId;
  }

  canEdit(offering: LibraryOfferingListItem): boolean {
    return offering.offeringKind === 'Consumable'
      || offering.offeringKind === 'Service'
      || offering.offeringKind === 'Digital';
  }

  kindLabel(kind: string): string {
    switch (kind) {
      case 'Consumable':
        return 'Consumable';
      case 'Service':
        return 'Service';
      case 'Digital':
        return 'Digital';
      default:
        return 'Durable';
    }
  }

  fulfillmentLabel(mode: string): string {
    return mode === 'OnDemand' ? 'On demand' : 'On request';
  }

  visibilityLabel(visibility: string | undefined): string {
    return visibility === 'FleetWide' ? 'Fleet-wide' : 'Crew only';
  }

  canViewAudience(offering: LibraryOfferingListItem): boolean {
    return offering.offeringKind === 'Consumable'
      || offering.offeringKind === 'Service'
      || offering.offeringKind === 'Digital';
  }

  openAudience(event: Event, offering: LibraryOfferingListItem) {
    event.stopPropagation();
    if (!this.canViewAudience(offering)) {
      return;
    }

    const seq = ++this.audienceLoadSeq;
    // Visibility audience: everyone who can browse the listing under its visibility
    // setting. Exact tier matching is only for stock-pool previews on create/edit.
    const isService = offering.offeringKind === 'Service';
    const matchMode = 'MinimumOrHigher' as const;
    const tier = isService ? (offering.minimumViewerTier ?? 1) : 1;
    const fleetWide = offering.visibility === 'FleetWide' && this.hasFleet;
    this.audienceDialogOpen = true;
    this.audienceDialogLoading = true;
    this.audienceDialogError = null;
    this.audienceDialogItems = [];
    this.audienceDialogCrewId = this.crewId > 0 ? this.crewId : null;
    this.audienceDialogFleetId = fleetWide ? this.fleetId : null;
    this.audienceDialogTitle = isService && tier > 1
      ? `Who can see this (Tier ${tier}+)?`
      : 'Who can see this?';
    if (isService && tier > 1) {
      this.audienceDialogSubtitle = fleetWide
        ? `Fleet members whose LoT priority tier is ${tier} or higher. Blocked members are excluded.`
        : `Crewmates whose LoT priority tier is ${tier} or higher. Blocked members are excluded.`;
    } else if (fleetWide) {
      this.audienceDialogSubtitle =
        'Everyone in your fleet who can browse this offering. Priority tiers affect fulfillment order and stock pools, not whether the listing appears.';
    } else {
      this.audienceDialogSubtitle =
        'Everyone in your crew who can browse this offering. Priority tiers affect fulfillment order and stock pools, not whether the listing appears.';
    }

    this.libraryService.getPriorityTierAudience({
      tier,
      matchMode,
      visibility: fleetWide ? 'FleetWide' : 'CrewOnly'
    }).subscribe({
      next: result => {
        if (seq !== this.audienceLoadSeq) {
          return;
        }
        this.audienceDialogLoading = false;
        if (!result.success) {
          this.audienceDialogError = result.message || 'Failed to load audience';
          return;
        }
        this.audienceDialogItems = result.items ?? [];
        this.audienceDialogCrewId = result.crewId ?? this.audienceDialogCrewId;
        this.audienceDialogFleetId = result.fleetId ?? this.audienceDialogFleetId;
      },
      error: err => {
        if (seq !== this.audienceLoadSeq) {
          return;
        }
        this.audienceDialogLoading = false;
        this.audienceDialogError = err?.error?.message || err?.message || 'Failed to load audience';
      }
    });
  }

  closeAudienceDialog() {
    this.audienceLoadSeq++;
    this.audienceDialogOpen = false;
    this.audienceDialogLoading = false;
    this.audienceDialogError = null;
    this.audienceDialogItems = [];
  }

  private setupLoadMoreObserver() {
    this.listObserver?.disconnect();
    const sentinel = this.loadMoreSentinel?.nativeElement;
    if (!sentinel || !this.hasMore) {
      return;
    }

    this.listObserver = new IntersectionObserver(entries => {
      if (entries.some(entry => entry.isIntersecting)) {
        this.loadMore();
      }
    }, { threshold: 0.1 });

    this.listObserver.observe(sentinel);
  }

  private loadItems(reset: boolean) {
    if (reset) {
      this.loading = true;
      this.errorMessage = '';
      this.displayItems = [];
      this.loadedOfferings = [];
      this.hasMore = false;
    } else {
      this.loadingMore = true;
    }

    this.libraryService.getMyOfferings({
      search: this.searchQuery,
      categoryIds: [...this.selectedCategoryIds],
      limit: this.pageSize,
      offset: reset ? 0 : this.loadedOfferings.length
    }).subscribe({
      next: page => {
        void this.applyPage(page, reset);
      },
      error: err => {
        this.loading = false;
        this.loadingMore = false;
        this.errorMessage = err?.message ?? 'Failed to load your offerings';
        this.toastService.error(this.errorMessage);
      }
    });
  }

  private loadMore() {
    if (this.loading || this.loadingMore || !this.hasMore) {
      return;
    }
    this.loadItems(false);
  }

  private async applyPage(page: { items: LibraryOfferingListItem[]; hasMore: boolean }, reset: boolean) {
    const pageItems = this.kindFilter
      ? page.items.filter(item => item.offeringKind === this.kindFilter)
      : page.items;
    const items = reset ? pageItems : [...this.loadedOfferings, ...pageItems];
    this.loadedOfferings = items;
    this.hasMore = page.hasMore;

    const newRows = pageItems.map(offering => ({
      offering,
      card: this.buildBasicCard(offering)
    }));

    this.displayItems = reset ? newRows : [...this.displayItems, ...newRows];
    this.loading = false;
    this.loadingMore = false;
    setTimeout(() => this.setupLoadMoreObserver(), 0);

    void this.enrichRows(newRows);
  }

  private async enrichRows(rows: { offering: LibraryOfferingListItem; card: LibraryUnitListItem }[]) {
    const listItems = rows
      .filter(row => row.offering.unitId)
      .map(row => this.buildBasicCard(row.offering));

    if (listItems.length === 0) {
      return;
    }

    try {
      await this.encryptionContent.whenReady();
      if (this.crewId <= 0) {
        return;
      }

      const enriched = await this.libraryCrypto.enrichUnitListItems(listItems, this.crewId);
      const enrichedByUnitId = new Map(enriched.map(item => [item.unitId, item]));

      for (const row of rows) {
        if (row.offering.unitId) {
          const match = enrichedByUnitId.get(row.offering.unitId);
          if (match) {
            row.card = match;
          }
        }
      }

      this.displayItems = [...this.displayItems];
    } catch {
      // Keep basic cards if enrichment fails.
    }
  }

  private buildBasicCard(offering: LibraryOfferingListItem): LibraryUnitListItem {
    return {
      unitId: offering.unitId ?? 0,
      offeringId: offering.offeringId,
      holderUserId: 0,
      holderUsername: 'You',
      title: offering.title,
      descriptionPreview: offering.descriptionPreview,
      categories: offering.categories,
      thumbnailResourceId: offering.thumbnailResourceId,
      hasEncryptedContent: offering.hasEncryptedContent,
      isAdultContent: offering.isAdultContent,
      remainingStock: offering.remainingStock,
      quantityNotApplicable: offering.quantityNotApplicable,
      isOutOfStock: offering.isOutOfStock,
      offeringKind: offering.offeringKind,
      fulfillmentMode: offering.fulfillmentMode
    };
  }
}
