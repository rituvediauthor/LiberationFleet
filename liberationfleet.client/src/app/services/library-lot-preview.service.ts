import { Injectable, inject } from '@angular/core';
import { firstValueFrom, of } from 'rxjs';
import { catchError } from 'rxjs/operators';
import {
  LibraryDashboardPreview,
  LibraryDashboardPreviewItem,
  LibraryRequestDashboardPreview
} from '../models/crew-dashboard-preview.model';
import {
  LibraryOfferingKind,
  LibraryOfferingListItem,
  LibraryRequestListItem,
  LibraryTaskListItem,
  LibraryUnitListItem
} from '../models/library.model';
import { LibraryService } from './library.service';
import { FleetService } from './fleet.service';
import { LibraryCryptoService } from './crypto/library-crypto.service';
import { LibraryLotScope } from '../pages/library/library-lot.util';

const PREVIEW_LIMIT = 8;

@Injectable({
  providedIn: 'root'
})
export class LibraryLotPreviewService {
  private libraryService = inject(LibraryService);
  private fleetService = inject(FleetService);
  private libraryCrypto = inject(LibraryCryptoService);

  async loadIncomingRequestsPreview(crewId: number): Promise<LibraryDashboardPreview | null> {
    const items = await firstValueFrom(
      this.libraryService.getIncomingRequests().pipe(catchError(() => of([] as LibraryRequestListItem[])))
    );
    return this.toRequestPreview(items, crewId);
  }

  async loadMyRequestsPreview(crewId: number): Promise<LibraryDashboardPreview | null> {
    const items = await firstValueFrom(
      this.libraryService.getMyRequests().pipe(catchError(() => of([] as LibraryRequestListItem[])))
    );
    const openFirst = [...items].sort((a, b) => {
      const aStart = new Date(a.neededByStart).getTime();
      const bStart = new Date(b.neededByStart).getTime();
      return aStart - bStart;
    });
    return this.toRequestPreview(openFirst, crewId);
  }

  async loadUnitsPreview(
    scope: LibraryLotScope,
    kind: LibraryOfferingKind,
    crewId: number
  ): Promise<LibraryDashboardPreview | null> {
    const page = await this.fetchUnits(scope, kind);
    const enriched = crewId
      ? await this.libraryCrypto.enrichUnitListItems(page, crewId)
      : page;
    const items: LibraryDashboardPreviewItem[] = enriched
      .filter(unit => !!unit.title?.trim())
      .slice(0, PREVIEW_LIMIT)
      .map(unit => ({ libraryKind: 'unit' as const, unit }));
    return items.length ? { kind: 'library', items, hasMore: false } : null;
  }

  async loadFavoritesPreview(scope: LibraryLotScope, crewId: number): Promise<LibraryDashboardPreview | null> {
    const page = await firstValueFrom(
      this.libraryService.getFavorites({ limit: PREVIEW_LIMIT, offset: 0 }).pipe(
        catchError(() => of({ items: [] as LibraryUnitListItem[], hasMore: false }))
      )
    );
    const enriched = crewId
      ? await this.libraryCrypto.enrichUnitListItems(page.items ?? [], crewId)
      : (page.items ?? []);
    const items: LibraryDashboardPreviewItem[] = enriched
      .filter(unit => !!unit.title?.trim())
      .slice(0, PREVIEW_LIMIT)
      .map(unit => ({ libraryKind: 'unit' as const, unit }));
    void scope;
    return items.length ? { kind: 'library', items, hasMore: false } : null;
  }

  async loadDeadlineQuestsPreview(crewId: number): Promise<{ preview: LibraryDashboardPreview | null; count: number }> {
    const tasks = await firstValueFrom(
      this.libraryService.getTasks().pipe(catchError(() => of([] as LibraryTaskListItem[])))
    );
    const enriched = crewId
      ? await this.libraryCrypto.enrichTaskListItems(tasks, crewId)
      : tasks;
    return { preview: this.toQuestPreview(enriched), count: enriched.length };
  }

  async loadNoDeadlineQuestsPreview(crewId: number): Promise<{ preview: LibraryDashboardPreview | null; count: number }> {
    const tasks = await firstValueFrom(
      this.libraryService.getNoDeadlineTasks().pipe(catchError(() => of([] as LibraryTaskListItem[])))
    );
    const enriched = crewId
      ? await this.libraryCrypto.enrichTaskListItems(tasks, crewId)
      : tasks;
    return { preview: this.toQuestPreview(enriched), count: enriched.length };
  }

  async loadMyQuestsPreview(crewId: number, viewerUserId: number): Promise<LibraryDashboardPreview | null> {
    const [deadline, noDeadline] = await Promise.all([
      firstValueFrom(this.libraryService.getTasks().pipe(catchError(() => of([] as LibraryTaskListItem[])))),
      firstValueFrom(this.libraryService.getNoDeadlineTasks().pipe(catchError(() => of([] as LibraryTaskListItem[]))))
    ]);
    const mine = [...deadline, ...noDeadline].filter(task => task.creatorUserId === viewerUserId);
    const enriched = crewId
      ? await this.libraryCrypto.enrichTaskListItems(mine, crewId)
      : mine;
    return this.toQuestPreview(enriched);
  }

  async loadMyOfferingsPreview(
    kind: LibraryOfferingKind,
    crewId: number
  ): Promise<LibraryDashboardPreview | null> {
    const page = await firstValueFrom(
      this.libraryService.getMyOfferings({ limit: 40, offset: 0 }).pipe(
        catchError(() => of({ items: [] as LibraryOfferingListItem[], hasMore: false }))
      )
    );
    const matched = (page.items ?? []).filter(item => item.offeringKind === kind);
    const units = matched.map(offering => this.offeringToUnitCard(offering));
    const enriched = crewId
      ? await this.libraryCrypto.enrichUnitListItems(units, crewId)
      : units;
    const items: LibraryDashboardPreviewItem[] = enriched
      .filter(unit => !!unit.title?.trim())
      .slice(0, PREVIEW_LIMIT)
      .map(unit => ({ libraryKind: 'unit' as const, unit }));
    return items.length ? { kind: 'library', items, hasMore: false } : null;
  }

  private async fetchUnits(scope: LibraryLotScope, kind: LibraryOfferingKind): Promise<LibraryUnitListItem[]> {
    const options = { limit: PREVIEW_LIMIT, offset: 0 };
    if (scope === 'fleet' && kind !== 'Digital') {
      if (kind === 'Durable') {
        const page = await firstValueFrom(
          this.fleetService.getLibraryDurableUnits(options).pipe(
            catchError(() => of({ items: [] as LibraryUnitListItem[], hasMore: false }))
          )
        );
        return page.items ?? [];
      }
      const page = await firstValueFrom(
        this.fleetService.getLibraryStockUnits(kind, options).pipe(
          catchError(() => of({ items: [] as LibraryUnitListItem[], hasMore: false }))
        )
      );
      return page.items ?? [];
    }

    const loader =
      kind === 'Durable'
        ? this.libraryService.getDurableUnits(options)
        : kind === 'Consumable'
          ? this.libraryService.getConsumableUnits(options)
          : kind === 'Service'
            ? this.libraryService.getServicesUnits(options)
            : this.libraryService.getDigitalUnits(options);

    const page = await firstValueFrom(
      loader.pipe(catchError(() => of({ items: [] as LibraryUnitListItem[], hasMore: false })))
    );
    return page.items ?? [];
  }

  private async toRequestPreview(
    items: LibraryRequestListItem[],
    crewId: number
  ): Promise<LibraryDashboardPreview | null> {
    const sorted = [...items].sort((a, b) => {
      const aStart = new Date(a.neededByStart).getTime();
      const bStart = new Date(b.neededByStart).getTime();
      return aStart - bStart;
    });
    const enriched = crewId
      ? await this.libraryCrypto.enrichRequestListItems(sorted, crewId)
      : sorted;
    const previewItems: LibraryRequestDashboardPreview[] = enriched
      .slice(0, PREVIEW_LIMIT)
      .map(request => ({
        libraryKind: 'request' as const,
        request,
        startLabel: this.formatStartLabel(request.neededByStart)
      }));
    return previewItems.length
      ? { kind: 'library', items: previewItems, hasMore: false }
      : null;
  }

  private toQuestPreview(tasks: LibraryTaskListItem[]): LibraryDashboardPreview | null {
    const items: LibraryDashboardPreviewItem[] = tasks
      .filter(task => !!task.title?.trim())
      .slice(0, PREVIEW_LIMIT)
      .map(task => ({
        libraryKind: 'quest' as const,
        task,
        dueLabel: task.scheduleSummary?.trim()
          || (task.nextDueAt ? new Date(task.nextDueAt).toLocaleString() : '')
      }));
    return items.length ? { kind: 'library', items, hasMore: false } : null;
  }

  private formatStartLabel(value: string): string {
    const date = new Date(value);
    if (Number.isNaN(date.getTime())) {
      return '';
    }
    return date.toLocaleString();
  }

  private offeringToUnitCard(offering: LibraryOfferingListItem): LibraryUnitListItem {
    return {
      unitId: offering.unitId ?? offering.offeringId,
      offeringId: offering.offeringId,
      holderUserId: 0,
      holderUsername: 'You',
      title: offering.title,
      descriptionPreview: offering.descriptionPreview,
      categories: offering.categories,
      thumbnailResourceId: offering.thumbnailResourceId,
      thumbnailUrl: offering.thumbnailUrl,
      hasEncryptedContent: offering.hasEncryptedContent,
      isAdultContent: offering.isAdultContent,
      remainingStock: offering.remainingStock,
      quantityNotApplicable: offering.quantityNotApplicable,
      isOutOfStock: offering.isOutOfStock,
      offeringKind: offering.offeringKind,
      fulfillmentMode: offering.fulfillmentMode,
      visibility: offering.visibility
    };
  }
}
