/** Event start for display in the viewer's time zone, e.g. "Sat, Dec 27, 7:00 PM". */
export function formatEventStart(value: string | Date | null | undefined): string {
  if (!value) {
    return '';
  }
  const date = new Date(value);
  const sameYear = date.getFullYear() === new Date().getFullYear();
  return date.toLocaleString(undefined, {
    weekday: 'short',
    month: 'short',
    day: 'numeric',
    year: sameYear ? undefined : 'numeric',
    hour: 'numeric',
    minute: '2-digit'
  });
}

export function isUpcomingEvent(value: string | Date | null | undefined, now = Date.now()): boolean {
  return !!value && new Date(value).getTime() > now;
}

/** `<input type="datetime-local">` value (local wall time, minute precision) for a date. */
export function toDateTimeLocalValue(value: string | Date | null | undefined): string {
  if (!value) {
    return '';
  }
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) {
    return '';
  }
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`;
}

/** Parses a datetime-local value as local time and returns a UTC ISO string, or null if invalid. */
export function fromDateTimeLocalValue(value: string | null | undefined): string | null {
  if (!value) {
    return null;
  }
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? null : date.toISOString();
}

/**
 * Validates the composer's event field. Returns an error message, or null when OK.
 * An unchanged start (editing a past event's text) is allowed.
 */
export function eventStartError(
  makeEvent: boolean,
  localValue: string,
  originalIso?: string | null
): string | null {
  if (!makeEvent) {
    return null;
  }
  const iso = fromDateTimeLocalValue(localValue);
  if (!iso) {
    return 'Choose a date and time for the event.';
  }
  if (originalIso && new Date(originalIso).getTime() === new Date(iso).getTime()) {
    return null;
  }
  return new Date(iso).getTime() <= Date.now() ? 'Event time must be in the future.' : null;
}

/** "1 hour 30 minutes before", "Day of event", etc. */
export function describeReminder(minutesBefore: number): string {
  if (minutesBefore <= 0) {
    return 'At the start time';
  }
  const hours = Math.floor(minutesBefore / 60);
  const minutes = minutesBefore % 60;
  const parts: string[] = [];
  if (hours > 0) {
    parts.push(hours === 1 ? '1 hour' : `${hours} hours`);
  }
  if (minutes > 0) {
    parts.push(minutes === 1 ? '1 minute' : `${minutes} minutes`);
  }
  return `${parts.join(' ')} before`;
}
