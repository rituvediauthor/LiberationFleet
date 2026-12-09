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
import { LibraryRequestMessage } from '../../models/library.model';
import { formatDashboardTimestamp } from '../../utils/dashboard-preview.util';
import { preferSwipeCarousel } from '../../utils/haptic.util';
import { PreviewCarouselController } from '../../utils/preview-carousel.controller';

@Component({
  selector: 'app-library-request-message-preview',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './library-request-message-preview.component.html',
  styleUrl: './library-request-message-preview.component.css'
})
export class LibraryRequestMessagePreviewComponent implements OnChanges, AfterViewInit, OnDestroy {
  @Input() messages: LibraryRequestMessage[] = [];
  @Output() open = new EventEmitter<LibraryRequestMessage>();
  @ViewChild('viewport') viewport?: ElementRef<HTMLElement>;

  private readonly changeDetector = inject(ChangeDetectorRef);
  readonly carousel: PreviewCarouselController;
  private resizeObserver: ResizeObserver | null = null;
  viewportWidth = 1;
  useSwipe = preferSwipeCarousel();

  constructor() {
    this.carousel = new PreviewCarouselController({
      preferSwipe: () => this.useSwipe,
      onIndexChange: () => this.changeDetector.markForCheck()
    });
  }

  get hasCarouselControls(): boolean {
    return this.messages.length > 1;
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

  ngAfterViewInit(): void {
    this.measureViewport();
    if (typeof ResizeObserver !== 'undefined' && this.viewport?.nativeElement) {
      this.resizeObserver = new ResizeObserver(() => this.measureViewport());
      this.resizeObserver.observe(this.viewport.nativeElement);
    }
  }

  ngOnDestroy(): void {
    this.resizeObserver?.disconnect();
    this.resizeObserver = null;
  }

  ngOnChanges(changes: SimpleChanges): void {
    if (!changes['messages']) {
      return;
    }
    this.useSwipe = preferSwipeCarousel();
    this.carousel.setItemCount(this.messages.length);
    this.carousel.reset(0);
    setTimeout(() => this.measureViewport(), 0);
  }

  formatTime(date: string): string {
    return formatDashboardTimestamp(date);
  }

  onOpen(event: Event, message: LibraryRequestMessage): void {
    event.stopPropagation();
    this.open.emit(message);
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
    event.stopPropagation();
    this.measureViewport();
    this.carousel.onTouchStart(event, this.viewportWidth);
  }

  onTouchMove(event: TouchEvent): void {
    event.stopPropagation();
    this.carousel.onTouchMove(event);
  }

  onTouchEnd(event: TouchEvent): void {
    event.stopPropagation();
    this.carousel.onTouchEnd();
  }

  private measureViewport(): void {
    const width = this.viewport?.nativeElement?.clientWidth ?? 0;
    if (width > 0) {
      this.viewportWidth = width;
      this.changeDetector.markForCheck();
    }
  }
}
