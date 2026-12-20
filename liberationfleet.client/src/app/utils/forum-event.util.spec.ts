import {
  describeReminder,
  eventStartError,
  fromDateTimeLocalValue,
  isUpcomingEvent,
  toDateTimeLocalValue
} from './forum-event.util';

describe('forum-event.util', () => {
  it('round-trips datetime-local values through UTC ISO strings', () => {
    const local = '2030-06-15T18:45';
    const iso = fromDateTimeLocalValue(local);
    expect(iso).toBe(new Date(2030, 5, 15, 18, 45).toISOString());
    expect(toDateTimeLocalValue(iso)).toBe(local);
  });

  it('returns empty or null for missing or invalid values', () => {
    expect(toDateTimeLocalValue(null)).toBe('');
    expect(toDateTimeLocalValue('not a date')).toBe('');
    expect(fromDateTimeLocalValue('')).toBeNull();
    expect(fromDateTimeLocalValue('garbage')).toBeNull();
  });

  it('detects upcoming events', () => {
    const now = Date.UTC(2030, 0, 1);
    expect(isUpcomingEvent(new Date(now + 60_000).toISOString(), now)).toBeTrue();
    expect(isUpcomingEvent(new Date(now - 60_000).toISOString(), now)).toBeFalse();
    expect(isUpcomingEvent(null, now)).toBeFalse();
  });

  it('validates the event start', () => {
    const future = toDateTimeLocalValue(new Date(Date.now() + 3_600_000));
    const past = toDateTimeLocalValue(new Date(Date.now() - 3_600_000));

    expect(eventStartError(false, '')).toBeNull();
    expect(eventStartError(true, '')).toBe('Choose a date and time for the event.');
    expect(eventStartError(true, future)).toBeNull();
    expect(eventStartError(true, past)).toBe('Event time must be in the future.');
  });

  it('allows an unchanged past start when editing', () => {
    const pastIso = fromDateTimeLocalValue(toDateTimeLocalValue(new Date(Date.now() - 3_600_000)))!;
    expect(eventStartError(true, toDateTimeLocalValue(pastIso), pastIso)).toBeNull();
  });

  it('describes reminder lead times', () => {
    expect(describeReminder(0)).toBe('At the start time');
    expect(describeReminder(1)).toBe('1 minute before');
    expect(describeReminder(60)).toBe('1 hour before');
    expect(describeReminder(150)).toBe('2 hours 30 minutes before');
  });
});
