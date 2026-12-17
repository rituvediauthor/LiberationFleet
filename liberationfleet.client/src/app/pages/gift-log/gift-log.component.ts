import {
  AfterViewInit,
  ChangeDetectorRef,
  Component,
  ElementRef,
  inject,
  OnDestroy,
  OnInit,
  QueryList,
  ViewChild,
  ViewChildren
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { FleetService } from '../../services/fleet.service';
import { GiftService } from '../../services/gift.service';
import { CrewService } from '../../services/crew.service';
import { CrewmateService } from '../../services/crewmate.service';
import { GiftLogCryptoService } from '../../services/crypto/gift-log-crypto.service';
import { AuthService } from '../../services/auth.service';
import { ToastService } from '../../components/toast/toast.component';
import { GiftLogEntry, GiftVerificationAction, ContentLiker, GiftLogPage } from '../../models/gift.model';
import { CrewMembershipStatus } from '../../models/crew.model';
import { EncryptionContentService, EncryptionReloadHandle } from '../../services/encryption-content.service';
import { NavigationService } from '../../services/navigation.service';
import { NotificationContentService } from '../../services/notification-content.service';
import { NotificationTargetDirective } from '../../directives/notification-target.directive';
import {
  clearNotificationHighlightParams,
  readNotificationHighlightId
} from '../../utils/notification-deep-link.util';
import { LocationHeaderComponent } from '../../components/location-header/location-header.component';
import { ForumEngagementBarComponent } from '../../components/forum-engagement-bar/forum-engagement-bar.component';
import { ContentLikersDialogComponent } from '../../components/content-likers-dialog/content-likers-dialog.component';
import { injectLocationHeaderInfo } from '../../utils/inject-location-header';
import { LocationHeaderInfo } from '../../utils/location-header.util';
import { PullRefreshController } from '../../utils/pull-refresh.controller';
import { truncateNotificationPreview } from '../../utils/notification-preview.util';
import { mergeGiftLogEntryPreserveEngagement } from '../../utils/gift-log-engagement.util';
import { Observable, map } from 'rxjs';

export type GiftLogScope = 'crew' | 'fleet';

@Component({
  selector: 'app-gift-log',
  standalone: true,
  imports: [CommonModule, FormsModule, LocationHeaderComponent, NotificationTargetDirective, ForumEngagementBarComponent, ContentLikersDialogComponent],
  templateUrl: './gift-log.component.html',
  styleUrl: './gift-log.component.css'
})
export class GiftLogComponent implements OnInit, AfterViewInit, OnDestroy {
  @ViewChild('logContainer') logContainer?: ElementRef<HTMLDivElement>;
  @ViewChildren('loadMoreSentinel') loadMoreSentinels?: QueryList<ElementRef<HTMLElement>>;

  entries: GiftLogEntry[] = [];
  activeUserId = 0;
  loading = true;
  loadingMore = false;
  hasMore = false;
  errorMessage = '';
  verifyingGiftId: number | null = null;
  crewId = 0;
  canExportCrewData = false;
  userInSeason = false;
  seasonStarted = false;
  canRecordFleetGift = false;
  scope: GiftLogScope = 'crew';
  completionPlatformSelections: Record<number, number | ''> = {};
  likingEntryId: number | null = null;
  likersDialogOpen = false;
  likersDialogLoading = false;
  likersDialogItems: ContentLiker[] = [];
  likersDialogTitle = 'Liked by';
  locationHeaderInfo: LocationHeaderInfo | null = injectLocationHeaderInfo();
  highlightId: number | null = null;
  notifyPrefix = '/app/crew/gift-log';
  pullDistance = 0;
  refreshing = false;

  private readonly pageSize = 25;
  private intersectionObserver?: IntersectionObserver;
  private sentinelChangesSubscription?: { unsubscribe(): void };
  private scrollToBottomOnNextRender = false;
  private highlightSeekPagesLeft = 0;
  private highlightSeekActive = false;
  private readonly cdr = inject(ChangeDetectorRef);
  private readonly pullRefresh = new PullRefreshController({
    edges: ['bottom'],
    isBusy: () => this.loading || this.loadingMore || this.refreshing,
    onRefresh: () => this.refreshFromBottom(),
    onDistanceChange: (distance) => {
      this.pullDistance = distance;
      this.cdr.markForCheck();
    }
  });

  private router = inject(Router);
  private route = inject(ActivatedRoute);
  private navigation = inject(NavigationService);
  private notificationContent = inject(NotificationContentService);
  private giftService = inject(GiftService);
  private fleetService = inject(FleetService);
  private crewService = inject(CrewService);
  private crewmateService = inject(CrewmateService);
  private giftLogCrypto = inject(GiftLogCryptoService);
  private authService = inject(AuthService);
  private toastService = inject(ToastService);
  private encryptionContent = inject(EncryptionContentService);
  private encryptionReload?: EncryptionReloadHandle;

  get isFleetScope(): boolean {
    return this.scope === 'fleet';
  }

  ngOnInit() {
    this.scope = this.route.snapshot.data['giftLogScope'] === 'fleet' ? 'fleet' : 'crew';
    this.notifyPrefix = this.isFleetScope ? '/app/fleet/gift-log' : '/app/crew/gift-log';
    this.highlightId = readNotificationHighlightId(this.route);
    clearNotificationHighlightParams(this.router, this.route);
    if (this.highlightId) {
      this.highlightSeekPagesLeft = 5;
      this.highlightSeekActive = true;
    }
    this.notificationContent.markVisited(this.notifyPrefix);
    this.encryptionReload = this.encryptionContent.watchForUnlockAfterInitialLoad(() => this.loadGiftLog());

    this.authService.currentUser$.subscribe(user => {
      this.activeUserId = user?.id ?? 0;
    });

    if (this.isFleetScope) {
      this.bootstrapFleetGiftLog();
      return;
    }

    // Prefer membership for fast path when season is already known started; if cached
    // as not started, re-check /api/season/status (season can start mid-session).
    // When season is started, still refresh userInSeason — joining mid-session leaves
    // a stale membership cache with isInSeason=false.
    this.crewService.getMembership().subscribe({
      next: async membership => {
        if (!membership.seasonStarted) {
          this.giftService.getSeasonStatus().subscribe({
            next: status => {
              if (!status.seasonStarted) {
                if (this.router.url.split('?')[0] === '/app/crew/gift-log') {
                  void this.router.navigate(['/app/crew/season-setup'], { replaceUrl: true });
                }
                return;
              }
              this.crewService.clearMembershipCache();
              void this.bootstrapGiftLogAfterSeasonConfirmed({
                ...membership,
                seasonStarted: true,
                isInSeason: !!status.userInSeason
              } as CrewMembershipStatus);
            },
            error: () => {
              if (this.router.url.split('?')[0] === '/app/crew/gift-log') {
                void this.router.navigate(['/app/crew/season-setup'], { replaceUrl: true });
              }
            }
          });
          return;
        }

        this.giftService.getSeasonStatus().subscribe({
          next: status => {
            const inSeason = !!status.userInSeason;
            if (inSeason !== !!membership.isInSeason) {
              this.crewService.clearMembershipCache();
            }
            void this.bootstrapGiftLogAfterSeasonConfirmed({
              ...membership,
              seasonStarted: true,
              isInSeason: inSeason
            } as CrewMembershipStatus);
          },
          error: () => {
            void this.bootstrapGiftLogAfterSeasonConfirmed(membership);
          }
        });
      },
      error: () => {
        this.errorMessage = 'Failed to load crew membership';
        this.loading = false;
      }
    });
  }

  private bootstrapFleetGiftLog() {
    this.seasonStarted = true;
    this.userInSeason = true;
    this.crewService.getMembership().subscribe({
      next: async membership => {
        this.crewId = membership.crewId ?? 0;
        await this.encryptionContent.whenReady();
        this.loadGiftLog();
        this.encryptionReload?.markInitialLoadDone();
      },
      error: () => {
        this.errorMessage = 'Failed to load crew membership';
        this.loading = false;
      }
    });
    this.fleetService.getStatus().subscribe({
      next: status => {
        this.canRecordFleetGift = !!status.hasFleet && !!status.allowCrossCrewGiving;
      },
      error: () => {
        this.canRecordFleetGift = false;
      }
    });
  }

  private async bootstrapGiftLogAfterSeasonConfirmed(membership: CrewMembershipStatus) {
    this.userInSeason = !!membership.isInSeason;
    this.seasonStarted = true;
    this.crewId = membership.crewId ?? 0;
    this.canExportCrewData = !!membership.canExportCrewData;
    await this.encryptionContent.whenReady();
    this.loadGiftLog();
    this.encryptionReload?.markInitialLoadDone();
  }

  ngAfterViewInit() {
    this.intersectionObserver = new IntersectionObserver(
      entries => {
        if (entries.some(entry => entry.isIntersecting)) {
          this.loadOlderEntries();
        }
      },
      { root: this.logContainer?.nativeElement, threshold: 0.01 }
    );

    this.sentinelChangesSubscription = this.loadMoreSentinels?.changes.subscribe(() => {
      this.observeLoadMoreSentinel();
      if (this.scrollToBottomOnNextRender) {
        this.scrollToBottomOnNextRender = false;
        this.scrollToBottom();
      }
    });

    this.bindPullRefresh();
  }

  ngOnDestroy() {
    this.intersectionObserver?.disconnect();
    this.sentinelChangesSubscription?.unsubscribe();
    this.encryptionReload?.subscription.unsubscribe();
    this.pullRefresh.unbind();
  }

  get loadMoreTriggerIndex(): number {
    return this.entries.length > 9 ? 9 : 0;
  }

  isHighlighted(entry: GiftLogEntry): boolean {
    return !this.isCelebration(entry) && this.giftService.isUserRelated(entry, this.activeUserId);
  }

  isCelebration(entry: GiftLogEntry): boolean {
    const type = (entry.type || '').toLowerCase();
    return type === 'seasonstarted'
      || type === 'cyclestarted'
      || type === 'cyclecompleted'
      || type === 'survivalthresholdsrefreshed';
  }

  categoryLabel(entry: GiftLogEntry): string {
    switch (entry.customGiftCategory) {
      case 'cycle':
        return 'Cycle';
      case 'survivalThreshold':
        return 'Survival threshold';
      case 'emergency':
        return 'Emergency';
      case 'payback':
        return 'Pay-back';
      case 'representative':
        return 'Representative';
      case 'other':
        return 'Other';
      default:
        return '';
    }
  }

  formatTimestamp(date: Date): string {
    return new Date(date).toLocaleString(undefined, {
      month: 'short',
      day: 'numeric',
      hour: 'numeric',
      minute: '2-digit'
    });
  }

  goBack() {
    this.navigation.back([this.isFleetScope ? '/app/fleet' : '/app/crew/battle-quarters']);
  }

  goToRecordGift() {
    void this.router.navigate([this.isFleetScope ? '/app/fleet/gift-log/record' : '/app/crew/gift-log/record']);
  }

  goToJoinSeason() {
    void this.router.navigate(['/app/crew/join-season']);
  }

  goToSeasonInfo() {
    void this.router.navigate(['/app/crew/gift-log/season-info']);
  }

  openGiftDetail(entry: GiftLogEntry) {
    void this.router.navigate([this.isFleetScope ? '/app/fleet/gift-log' : '/app/crew/gift-log', entry.id]);
  }

  toggleEntryLike(entry: GiftLogEntry) {
    if (this.likingEntryId === entry.id) {
      return;
    }
    this.likingEntryId = entry.id;
    const notificationPreview = truncateNotificationPreview(entry.message);
    this.giftService.toggleGiftLike(entry.id, notificationPreview).subscribe({
      next: response => {
        this.likingEntryId = null;
        if (!response.success) {
          this.toastService.error(response.message || 'Failed to update like');
          return;
        }
        this.entries = this.entries.map(item =>
          item.id === entry.id
            ? { ...item, likedByCurrentUser: response.liked, likeCount: response.likeCount }
            : item);
      },
      error: () => {
        this.likingEntryId = null;
        this.toastService.error('Failed to update like');
      }
    });
  }

  openEntryLikers(entry: GiftLogEntry) {
    this.likersDialogTitle = 'Liked by';
    this.likersDialogOpen = true;
    this.likersDialogLoading = true;
    this.likersDialogItems = [];
    this.giftService.getGiftLikers(entry.id).subscribe({
      next: items => {
        this.likersDialogLoading = false;
        this.likersDialogItems = items;
      },
      error: err => {
        this.likersDialogLoading = false;
        this.likersDialogOpen = false;
        this.toastService.error(err?.message ?? 'Failed to load likers');
      }
    });
  }

  closeLikersDialog() {
    this.likersDialogOpen = false;
    this.likersDialogItems = [];
  }

  exportGiftLog() {
    this.crewmateService.exportGiftLog().subscribe({
      next: async response => {
        if (!response.success) {
          this.toastService.error(
            response.message
              || (this.isFleetScope ? 'Failed to export gift log' : 'Failed to export battle log')
          );
          return;
        }

        let entries = response.items ?? [];
        if (this.crewId > 0) {
          try {
            await this.encryptionContent.whenReady();
            entries = await this.giftLogCrypto.decryptEntries(entries, this.crewId);
          } catch {
            // Fall back to whatever plaintext fields the export already includes.
          }
        }

        const csv = this.toGiftLogCsv(entries);
        this.downloadBlob(
          new Blob([csv], { type: 'text/csv;charset=utf-8' }),
          this.isFleetScope ? 'gift-log.csv' : 'battle-log.csv'
        );
      },
      error: () => this.toastService.error(
        this.isFleetScope ? 'Failed to export gift log' : 'Failed to export battle log'
      )
    });
  }

  canCompleteTransfer(entry: GiftLogEntry): boolean {
    const platformId = this.completionPlatformSelections[entry.id];
    return !!platformId;
  }

  hasAction(entry: GiftLogEntry, action: GiftVerificationAction): boolean {
    return entry.availableActions?.includes(action) ?? false;
  }

  verifyGift(entry: GiftLogEntry, action: GiftVerificationAction) {
    if (this.verifyingGiftId) return;

    let paymentPlatformId: number | undefined;
    if (action === 'completeTransfer') {
      paymentPlatformId = Number(this.completionPlatformSelections[entry.id]);
      if (!paymentPlatformId) {
        this.toastService.error('Select a payment platform before completing this gift.');
        return;
      }
    }

    this.verifyingGiftId = entry.id;
    this.giftService.verifyGift(entry.id, action, paymentPlatformId).subscribe({
      next: async result => {
        this.verifyingGiftId = null;
        if (!result.success) {
          this.toastService.error(result.message || 'Failed to update gift');
          return;
        }

        this.toastService.success(result.message || 'Gift updated');
        delete this.completionPlatformSelections[entry.id];

        if (result.entry) {
          this.applyUpdatedEntry(result.entry);
          if (this.crewId > 0) {
            try {
              await this.giftLogCrypto.encryptAndStoreEntry(result.entry, this.crewId);
            } catch {
              // Encryption backfill is best-effort; UI already reflects the verified state.
            }
          }
        } else {
          this.clearVerificationUi(entry.id);
        }

        this.reloadGiftLogQuietly();
      },
      error: () => {
        this.verifyingGiftId = null;
        this.toastService.error('Failed to update gift');
        // Verification may have committed server-side before a post-save failure.
        this.reloadGiftLogQuietly();
      }
    });
  }

  private applyUpdatedEntry(updated: GiftLogEntry) {
    const normalized: GiftLogEntry = {
      ...updated,
      timestamp: updated.timestamp instanceof Date ? updated.timestamp : new Date(updated.timestamp),
      availableActions: updated.availableActions ?? [],
      completionPlatformOptions: updated.completionPlatformOptions ?? [],
      displayFlag: updated.displayFlag ?? null
    };

    const index = this.entries.findIndex(e => e.id === normalized.id);
    if (index < 0) {
      return;
    }

    const next = [...this.entries];
    next[index] = mergeGiftLogEntryPreserveEngagement(next[index], normalized);
    this.entries = next;
    this.applyCompletionDefaults([next[index]]);
  }

  private clearVerificationUi(giftId: number) {
    const index = this.entries.findIndex(e => e.id === giftId);
    if (index < 0) {
      return;
    }

    const next = [...this.entries];
    next[index] = {
      ...next[index],
      availableActions: [],
      completionPlatformOptions: [],
      displayFlag: null,
      status: next[index].status === 'unverified' ? 'completed' : next[index].status
    };
    this.entries = next;
  }

  private fetchLogPage(options?: {
    limit?: number;
    beforeCreatedAt?: string;
    beforeId?: number;
  }): Observable<GiftLogPage> {
    if (this.isFleetScope) {
      return this.fleetService.getGiftLog(options).pipe(
        map(result => {
          if (!result.success) {
            throw new Error(result.message || 'Failed to load gift log');
          }
          return {
            items: (result.items ?? []).map(entry => ({
              ...entry,
              timestamp: entry.timestamp instanceof Date ? entry.timestamp : new Date(entry.timestamp)
            })),
            hasMore: !!result.hasMore
          };
        })
      );
    }

    return this.giftService.getLogs(options);
  }

  private async decryptPageItems(items: GiftLogEntry[]): Promise<GiftLogEntry[]> {
    if (this.crewId <= 0) {
      return items;
    }

    // Fleet log includes other crews' gifts; only home-crew envelopes are decryptable.
    const homeCrewItems = items.filter(entry => !entry.crewId || entry.crewId === this.crewId);
    const otherCrewItems = items.filter(entry => entry.crewId && entry.crewId !== this.crewId);
    const decryptedHome = await this.giftLogCrypto.decryptEntries(homeCrewItems, this.crewId);
    void this.giftLogCrypto.backfillUnencryptedEntries(decryptedHome, this.crewId, this.activeUserId);

    if (!this.isFleetScope || otherCrewItems.length === 0) {
      return decryptedHome;
    }

    const byId = new Map<number, GiftLogEntry>();
    for (const entry of decryptedHome) {
      byId.set(entry.id, entry);
    }
    for (const entry of otherCrewItems) {
      byId.set(entry.id, entry);
    }
    return items.map(entry => byId.get(entry.id) ?? entry);
  }

  private reloadGiftLogQuietly() {
    this.fetchLogPage({ limit: this.pageSize }).subscribe({
      next: async page => {
        try {
          const items = await this.decryptPageItems(page.items);
          this.entries = items;
          this.hasMore = page.hasMore;
          this.applyCompletionDefaults(page.items);
          setTimeout(() => this.observeLoadMoreSentinel(), 0);
        } catch {
          // Keep the optimistic local update if a background refresh fails.
        }
      },
      error: () => {
        // Keep the optimistic local update if a background refresh fails.
      }
    });
  }

  private loadGiftLog() {
    this.loading = true;
    this.loadingMore = false;
    this.errorMessage = '';

    this.fetchLogPage({ limit: this.pageSize }).subscribe({
      next: async page => {
        try {
          const items = await this.decryptPageItems(page.items);
          this.entries = items;
          this.hasMore = page.hasMore;
          this.applyCompletionDefaults(page.items);
          this.scrollToBottomOnNextRender = !this.highlightSeekActive;
          setTimeout(() => {
            this.observeLoadMoreSentinel();
            this.bindPullRefresh();
            if (!this.highlightSeekActive) {
              this.scrollToBottom();
            }
            this.continueHighlightSeek();
          }, 0);
        } catch {
          this.errorMessage = 'Failed to decrypt gift log';
        } finally {
          this.loading = false;
          this.refreshing = false;
          this.pullRefresh.reset();
        }
      },
      error: err => {
        this.loading = false;
        this.refreshing = false;
        this.pullRefresh.reset();
        this.errorMessage = err?.message ?? 'Failed to load gift log';
      }
    });
  }

  private refreshFromBottom() {
    if (this.loading || this.loadingMore || this.refreshing) {
      return;
    }
    this.refreshing = true;
    this.fetchLogPage({ limit: this.pageSize }).subscribe({
      next: async page => {
        try {
          const items = await this.decryptPageItems(page.items);
          this.entries = items;
          this.hasMore = page.hasMore;
          this.applyCompletionDefaults(page.items);
          setTimeout(() => {
            this.observeLoadMoreSentinel();
            this.bindPullRefresh();
            this.scrollToBottom();
          }, 0);
        } catch {
          this.toastService.error('Failed to refresh gift log');
        } finally {
          this.refreshing = false;
          this.pullRefresh.reset();
        }
      },
      error: err => {
        this.refreshing = false;
        this.pullRefresh.reset();
        this.toastService.error(err?.message ?? 'Failed to refresh gift log');
      }
    });
  }

  private bindPullRefresh() {
    this.pullRefresh.bind(this.logContainer?.nativeElement ?? null);
  }

  private loadOlderEntries(options?: { forHighlightSeek?: boolean }) {
    if (this.loading || this.loadingMore || !this.hasMore || this.entries.length === 0) {
      return;
    }

    const oldest = this.entries[0];
    const container = this.logContainer?.nativeElement;
    const previousScrollHeight = container?.scrollHeight ?? 0;
    const previousScrollTop = container?.scrollTop ?? 0;

    this.loadingMore = true;
    this.fetchLogPage({
      limit: this.pageSize,
      beforeCreatedAt: oldest.timestamp.toISOString(),
      beforeId: oldest.id
    }).subscribe({
      next: async page => {
        const items = await this.decryptPageItems(page.items);
        this.applyCompletionDefaults(items);
        this.entries = [...items, ...this.entries];
        this.hasMore = page.hasMore;
        this.loadingMore = false;

        if (container && !options?.forHighlightSeek) {
          requestAnimationFrame(() => {
            container.scrollTop = previousScrollTop + (container.scrollHeight - previousScrollHeight);
            this.observeLoadMoreSentinel();
          });
        } else if (options?.forHighlightSeek) {
          this.observeLoadMoreSentinel();
          this.continueHighlightSeek();
        }
      },
      error: () => {
        this.loadingMore = false;
        if (!options?.forHighlightSeek) {
          this.toastService.error('Failed to load older gifts');
        }
        this.highlightSeekActive = false;
      }
    });
  }

  private continueHighlightSeek() {
    if (!this.highlightSeekActive || !this.highlightId) {
      return;
    }

    if (this.entries.some(entry => entry.id === this.highlightId)) {
      this.highlightSeekActive = false;
      return;
    }

    if (this.highlightSeekPagesLeft <= 0 || !this.hasMore) {
      this.highlightSeekActive = false;
      return;
    }

    this.highlightSeekPagesLeft -= 1;
    this.loadOlderEntries({ forHighlightSeek: true });
  }

  private applyCompletionDefaults(entries: GiftLogEntry[]) {
    entries.forEach(entry => {
      if (
        entry.availableActions?.includes('completeTransfer')
        && (entry.completionPlatformOptions?.length ?? 0) > 0
        && this.completionPlatformSelections[entry.id] == null
      ) {
        this.completionPlatformSelections[entry.id] = entry.completionPlatformOptions![0].id;
      }
    });
  }

  private observeLoadMoreSentinel() {
    if (!this.intersectionObserver || !this.hasMore) {
      return;
    }

    this.intersectionObserver.disconnect();
    const sentinel = this.loadMoreSentinels?.first?.nativeElement;
    if (sentinel) {
      this.intersectionObserver.observe(sentinel);
    }
  }

  private scrollToBottom() {
    const el = this.logContainer?.nativeElement;
    if (!el) {
      return;
    }

    requestAnimationFrame(() => {
      el.scrollTop = el.scrollHeight;
    });
  }

  private downloadBlob(blob: Blob, filename: string) {
    const url = URL.createObjectURL(blob);
    const anchor = document.createElement('a');
    anchor.href = url;
    anchor.download = filename;
    anchor.click();
    URL.revokeObjectURL(url);
    this.toastService.success('Export downloaded.');
  }

  private toGiftLogCsv(entries: GiftLogEntry[]): string {
    const header = [
      'Timestamp',
      'Type',
      'Category',
      'Giver',
      'Recipient',
      'Middleman',
      'Amount',
      'Platform',
      'Message',
      'Status'
    ];
    const rows = entries.map(entry => [
      this.csvCell(entry.timestamp instanceof Date ? entry.timestamp.toISOString() : String(entry.timestamp ?? '')),
      this.csvCell(entry.type),
      this.csvCell(this.categoryLabel(entry)),
      this.csvCell(entry.giverName),
      this.csvCell(entry.recipientName),
      this.csvCell(entry.middlemanName ?? ''),
      this.csvCell(String(entry.amount ?? '')),
      this.csvCell(entry.platform),
      this.csvCell(entry.message),
      this.csvCell(entry.status ?? '')
    ].join(','));
    return [header.join(','), ...rows].join('\r\n');
  }

  private csvCell(value: string): string {
    const text = value ?? '';
    if (/[",\r\n]/.test(text)) {
      return `"${text.replace(/"/g, '""')}"`;
    }
    return text;
  }
}
