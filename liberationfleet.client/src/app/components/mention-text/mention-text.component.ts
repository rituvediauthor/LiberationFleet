
import { Component, Input, OnChanges } from '@angular/core';
import { MentionTextMode, parseMentionSegments } from '../../utils/mention.util';
import { openExternalUrl, parseLinkSegments } from '../../utils/link.util';

interface RichTextSegment {
  type: 'text' | 'mention' | 'link';
  value: string;
  href?: string;
}

@Component({
    selector: 'app-mention-text',
    imports: [],
    template: `
    <span class="mention-text">
      @for (segment of segments; track $index) {
        @if (segment.type === 'mention') {
          <strong class="mention-highlight">{{ segment.value }}</strong>
        } @else if (segment.type === 'link') {
          <a
            class="text-link"
            [href]="segment.href"
            target="_blank"
            rel="noopener noreferrer nofollow ugc"
            (click)="openLink($event, segment.href!)"
            (mousedown)="$event.stopPropagation()"
            (touchstart)="$event.stopPropagation()">{{ segment.value }}</a>
        } @else {
          {{ segment.value }}
        }
      }
    </span>
  `
})
export class MentionTextComponent implements OnChanges {
  @Input() text = '';
  @Input() mode: MentionTextMode = 'display';
  /** Set false where @words are not mentions (e.g. direct messages, listings). */
  @Input() mentions = true;

  segments: RichTextSegment[] = [];

  ngOnChanges(): void {
    // Links first so an "@" inside a URL is never treated as a mention.
    this.segments = parseLinkSegments(this.text ?? '').flatMap<RichTextSegment>(segment =>
      segment.type === 'link' || !this.mentions
        ? [segment]
        : parseMentionSegments(segment.value, this.mode)
    );
  }

  openLink(event: MouseEvent, href: string): void {
    // Keep taps from also opening the message / comment menu underneath.
    event.stopPropagation();
    if (event.metaKey || event.ctrlKey || event.shiftKey || event.button !== 0) {
      return;
    }
    event.preventDefault();
    void openExternalUrl(href);
  }
}
