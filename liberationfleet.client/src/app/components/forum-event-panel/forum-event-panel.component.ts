import { Component, Input, OnChanges, SimpleChanges, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ContentLikersDialogComponent } from '../content-likers-dialog/content-likers-dialog.component';
import { ToastService } from '../toast/toast.component';
import { ContentLiker } from '../../models/gift.model';
import { ForumEventScope, ForumEventService } from '../../services/forum-event.service';
import { describeReminder, formatEventStart, isUpcomingEvent } from '../../utils/forum-event.util';

/** Event details on a crew/fleet post: start time, attendance, and a personal reminder. */
@Component({
  selector: 'app-forum-event-panel',
  standalone: true,
  imports: [CommonModule, FormsModule, ContentLikersDialogComponent],
  templateUrl: './forum-event-panel.component.html',
  styleUrls: ['./forum-event-panel.component.css']
})
export class ForumEventPanelComponent implements OnChanges {
  @Input() scope: ForumEventScope = 'crew';
  @Input() spaceId = 0;
  @Input({ required: true }) postId!: number;
  @Input({ required: true }) eventStartsAt!: string;
  @Input() attendeeCount = 0;
  @Input() isAttending = false;
  @Input() reminderMinutesBefore: number | null = null;

  private readonly forumEvents = inject(ForumEventService);
  private readonly toast = inject(ToastService);

  savingAttendance = false;
  savingReminder = false;
  editingReminder = false;
  reminderHours = 1;
  reminderMinutes = 0;

  attendeesOpen = false;
  attendeesLoading = false;
  attendees: ContentLiker[] = [];

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['reminderMinutesBefore'] || changes['postId']) {
      this.editingReminder = false;
      this.syncReminderInputs();
    }
  }

  get startLabel(): string {
    return formatEventStart(this.eventStartsAt);
  }

  get isUpcoming(): boolean {
    return isUpcomingEvent(this.eventStartsAt);
  }

  get attendeeLabel(): string {
    return this.attendeeCount === 1 ? '1 attending' : `${this.attendeeCount} attending`;
  }

  get reminderLabel(): string | null {
    return this.reminderMinutesBefore == null ? null : describeReminder(this.reminderMinutesBefore);
  }

  get reminderInputMinutes(): number {
    const hours = Math.max(0, Math.floor(Number(this.reminderHours) || 0));
    const minutes = Math.max(0, Math.floor(Number(this.reminderMinutes) || 0));
    return hours * 60 + minutes;
  }

  /** Inline validation for the hours/minutes inputs, or null when OK. */
  get reminderError(): string | null {
    const minutes = Number(this.reminderMinutes) || 0;
    if (minutes > 59) {
      return 'Minutes must be 0–59.';
    }
    const remindAt = new Date(this.eventStartsAt).getTime() - this.reminderInputMinutes * 60_000;
    return remindAt <= Date.now() ? 'That reminder time has already passed.' : null;
  }

  toggleAttending(event: Event): void {
    const checkbox = event.target as HTMLInputElement;
    const attending = checkbox.checked;
    if (this.savingAttendance) {
      checkbox.checked = this.isAttending;
      return;
    }
    const previous = { attending: this.isAttending, count: this.attendeeCount };
    this.isAttending = attending;
    this.attendeeCount = Math.max(0, this.attendeeCount + (attending ? 1 : -1));
    this.savingAttendance = true;
    this.forumEvents.setAttending(this.scope, this.postId, attending).subscribe({
      next: result => {
        this.savingAttendance = false;
        if (result.success) {
          this.isAttending = result.attending;
          this.attendeeCount = result.attendeeCount;
          return;
        }
        this.revertAttendance(previous, checkbox);
        this.toast.error(result.message || 'Failed to update attendance');
      },
      error: err => {
        this.savingAttendance = false;
        this.revertAttendance(previous, checkbox);
        this.toast.error(err?.error?.message || 'Failed to update attendance');
      }
    });
  }

  openAttendees(): void {
    this.attendeesOpen = true;
    this.attendeesLoading = true;
    this.attendees = [];
    this.forumEvents.getAttendees(this.scope, this.postId).subscribe({
      next: items => {
        this.attendeesLoading = false;
        this.attendees = items;
      },
      error: err => {
        this.attendeesLoading = false;
        this.attendeesOpen = false;
        this.toast.error(err?.message ?? 'Failed to load attendees');
      }
    });
  }

  closeAttendees(): void {
    this.attendeesOpen = false;
    this.attendees = [];
  }

  startReminderEdit(): void {
    this.syncReminderInputs();
    this.editingReminder = true;
  }

  cancelReminderEdit(): void {
    this.editingReminder = false;
    this.syncReminderInputs();
  }

  saveReminder(): void {
    if (this.savingReminder || this.reminderError) {
      return;
    }
    this.submitReminder(this.reminderInputMinutes, 'Reminder set');
  }

  removeReminder(): void {
    if (this.savingReminder) {
      return;
    }
    this.submitReminder(null, 'Reminder removed');
  }

  private submitReminder(minutesBefore: number | null, successMessage: string): void {
    this.savingReminder = true;
    this.forumEvents.setReminder(this.scope, this.postId, minutesBefore).subscribe({
      next: result => {
        this.savingReminder = false;
        if (result.success) {
          this.reminderMinutesBefore = result.minutesBefore ?? null;
          this.editingReminder = false;
          this.syncReminderInputs();
          this.toast.success(successMessage);
          return;
        }
        this.toast.error(result.message || 'Failed to update reminder');
      },
      error: err => {
        this.savingReminder = false;
        this.toast.error(err?.error?.message || 'Failed to update reminder');
      }
    });
  }

  private revertAttendance(previous: { attending: boolean; count: number }, checkbox: HTMLInputElement): void {
    this.isAttending = previous.attending;
    this.attendeeCount = previous.count;
    checkbox.checked = previous.attending;
  }

  private syncReminderInputs(): void {
    const total = this.reminderMinutesBefore ?? 60;
    this.reminderHours = Math.floor(total / 60);
    this.reminderMinutes = total % 60;
  }
}
