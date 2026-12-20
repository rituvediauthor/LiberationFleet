import {
  AfterViewInit,
  ChangeDetectorRef,
  Component,
  ElementRef,
  EventEmitter,
  Input,
  OnChanges,
  OnDestroy,
  Output,
  SimpleChanges,
  ViewChild,
  inject
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { firstValueFrom } from 'rxjs';
import { DiscussionListItem } from '../../models/crew-discussion.model';
import { ProposalListItem } from '../../models/proposal.model';
import { ForumEventScope, ForumEventService } from '../../services/forum-event.service';
import { ProposalCryptoService } from '../../services/crypto/proposal-crypto.service';
import { EncryptionContentService } from '../../services/encryption-content.service';
import { preferSwipeCarousel } from '../../utils/haptic.util';
import { PreviewCarouselController } from '../../utils/preview-carousel.controller';
import { formatEventStart, isUpcomingEvent } from '../../utils/forum-event.util';

/**
 * Swipeable "Upcoming events" card for a crew or fleet space. Renders nothing when
 * the space has no future events.
 */
@Component({
  selector: 'app-upcoming-events-widget',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './upcoming-events-widget.component.html',
  styleUrls: ['./upcoming-events-widget.component.css']
})
export class UpcomingEventsWidgetComponent implements OnChanges, AfterViewInit, OnDestroy {
  @Input() scope: ForumEventScope = 'crew';
  /** Crew id or fleet id used to decrypt titles; the widget loads once this is set. */
  @Input() spaceId = 0;
  @Output() open = new EventEmitter<DiscussionListItem>();
  @ViewChild('viewport') viewport?: ElementRef<HTMLElement>;

  private readonly forumEvents = inject(ForumEventService);
  private readonly crypto = inject(ProposalCryptoService);
  private readonly encryptionContent = inject(EncryptionContentService);
  private readonly changeDetector = inject(ChangeDetectorRef);
  private resizeObserver: ResizeObserver | null = null;
  private loadSequence = 0;

  readonly carousel: PreviewCarouselController;
  events: DiscussionListItem[] = [];
  viewportWidth = 1;
  useSwipe = preferSwipeCarousel();

  constructor() {
    this.carousel = new PreviewCarouselController({
      preferSwipe: () => this.useSwipe,
      onIndexChange: () => this.changeDetector.markForCheck()
    });
  }

  get hasCarouselControls(): boolean {
    return this.events.length > 1;
  }

  get showDesktopArrows(): boolean {
    return this.hasCarouselControls && !this.useSwipe;
  }

  get trackTransform(): string {
    return this.carousel.trackTransform(this.viewportWidth);
  }

  get activeIndex(): number {
    return this.carousel.activeIndex;
  }

  ngOnChanges(changes: SimpleChanges): void {
    if ((changes['spaceId'] || changes['scope']) && this.spaceId > 0) {
      void this.reload();
    }
  }

  ngAfterViewInit(): void {
    this.observeViewport();
  }

  ngOnDestroy(): void {
    this.resizeObserver?.disconnect();
    this.resizeObserver = null;
    this.loadSequence++;
  }

  async reload(): Promise<void> {
    if (this.spaceId <= 0) {
      return;
    }
    const sequence = ++this.loadSequence;
    try {
      await this.encryptionContent.whenReady();
      const raw = await firstValueFrom(this.forumEvents.getUpcoming<DiscussionListItem>(this.scope));
      const scope = this.scope === 'crew' ? this.spaceId : { fleetId: this.spaceId };
      const decrypted = await this.crypto.decryptListItems(raw as unknown as ProposalListItem[], scope);
      if (sequence !== this.loadSequence) {
        return;
      }
      const now = Date.now();
      this.events = (decrypted as unknown as DiscussionListItem[])
        .filter(item => isUpcomingEvent(item.eventStartsAt, now))
        .sort((a, b) => new Date(a.eventStartsAt!).getTime() - new Date(b.eventStartsAt!).getTime());
    } catch {
      if (sequence !== this.loadSequence) {
        return;
      }
      this.events = [];
    }
    if (this.events.length === 0) {
      this.resizeObserver?.disconnect();
      this.resizeObserver = null;
    }
    this.useSwipe = preferSwipeCarousel();
    this.carousel.reset(0);
    this.carousel.setItemCount(this.events.length);
    this.changeDetector.markForCheck();
    // The viewport only exists once events render.
    setTimeout(() => {
      this.observeViewport();
      this.measureViewport();
    }, 0);
  }

  formatStart(item: DiscussionListItem): string {
    return formatEventStart(item.eventStartsAt);
  }

  attendeeLabel(item: DiscussionListItem): string {
    const count = item.attendeeCount ?? 0;
    return count === 1 ? '1 attending' : `${count} attending`;
  }

  onOpen(item?: DiscussionListItem): void {
    if (this.carousel.isDragging) {
      return;
    }
    const target = item ?? this.events[this.activeIndex];
    if (target) {
      this.open.emit(target);
    }
  }

  onKeydown(event: KeyboardEvent, item: DiscussionListItem): void {
    if (event.key === 'Enter' || event.key === ' ') {
      event.preventDefault();
      this.onOpen(item);
    } else if (event.key === 'ArrowRight') {
      this.carousel.showNext();
    } else if (event.key === 'ArrowLeft') {
      this.carousel.showPrevious();
    }
  }

  showPrevious(event: Event): void {
    event.stopPropagation();
    this.carousel.showPrevious();
  }

  showNext(event: Event): void {
    event.stopPropagation();
    this.carousel.showNext();
  }

  onTouchStart(event: TouchEvent): void {
    this.measureViewport();
    this.carousel.onTouchStart(event, this.viewportWidth);
  }

  onTouchMove(event: TouchEvent): void {
    this.carousel.onTouchMove(event);
  }

  onTouchEnd(): void {
    this.carousel.onTouchEnd();
  }

  trackById(_: number, item: DiscussionListItem): number {
    return item.id;
  }

  private observeViewport(): void {
    const element = this.viewport?.nativeElement;
    if (!element || this.resizeObserver || typeof ResizeObserver === 'undefined') {
      return;
    }
    this.resizeObserver = new ResizeObserver(() => this.measureViewport());
    this.resizeObserver.observe(element);
  }

  private measureViewport(): void {
    const width = this.viewport?.nativeElement?.clientWidth ?? 0;
    if (width > 0) {
      this.viewportWidth = width;
      this.changeDetector.markForCheck();
    }
  }
}
