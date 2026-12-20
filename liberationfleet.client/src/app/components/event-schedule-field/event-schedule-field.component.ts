import { Component, EventEmitter, Input, Output } from '@angular/core';
import { CommonModule } from '@angular/common';
import { toDateTimeLocalValue } from '../../utils/forum-event.util';

let nextFieldId = 0;

/** "Make Event" checkbox plus a local date/time picker, used by post create and edit forms. */
@Component({
  selector: 'app-event-schedule-field',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './event-schedule-field.component.html',
  styleUrls: ['./event-schedule-field.component.css']
})
export class EventScheduleFieldComponent {
  @Input() makeEvent = false;
  @Output() makeEventChange = new EventEmitter<boolean>();
  /** datetime-local value (local wall time). */
  @Input() startValue = '';
  @Output() startValueChange = new EventEmitter<string>();
  @Input() error: string | null = null;
  @Input() disabled = false;

  readonly fieldId = `event-start-${++nextFieldId}`;

  get minValue(): string {
    return toDateTimeLocalValue(new Date());
  }

  onToggle(event: Event): void {
    this.makeEvent = (event.target as HTMLInputElement).checked;
    this.makeEventChange.emit(this.makeEvent);
  }

  onStartInput(event: Event): void {
    this.startValue = (event.target as HTMLInputElement).value;
    this.startValueChange.emit(this.startValue);
  }
}
