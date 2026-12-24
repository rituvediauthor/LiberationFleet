import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { ForumEventPanelComponent } from './forum-event-panel.component';
import { ForumEventService } from '../../services/forum-event.service';
import { ToastService } from '../toast/toast.component';
import { provideHttpClient, withInterceptorsFromDi } from '@angular/common/http';

describe('ForumEventPanelComponent', () => {
  let fixture: ComponentFixture<ForumEventPanelComponent>;
  let component: ForumEventPanelComponent;
  let forumEvents: jasmine.SpyObj<ForumEventService>;
  let toast: jasmine.SpyObj<ToastService>;

  const inHours = (hours: number) => new Date(Date.now() + hours * 3_600_000).toISOString();

  beforeEach(async () => {
    forumEvents = jasmine.createSpyObj<ForumEventService>('ForumEventService', ['setAttending', 'getAttendees', 'setReminder']);
    toast = jasmine.createSpyObj<ToastService>('ToastService', ['success', 'error']);

    await TestBed.configureTestingModule({
    imports: [ForumEventPanelComponent],
    providers: [
        provideRouter([]),
        { provide: ForumEventService, useValue: forumEvents },
        { provide: ToastService, useValue: toast },
        provideHttpClient(withInterceptorsFromDi()),
        provideHttpClientTesting()
    ]
}).compileComponents();

    fixture = TestBed.createComponent(ForumEventPanelComponent);
    component = fixture.componentInstance;
    component.scope = 'crew';
    component.spaceId = 5;
    component.postId = 11;
    component.eventStartsAt = inHours(24);
    component.attendeeCount = 2;
    fixture.detectChanges();
  });

  function attendingCheckbox(): HTMLInputElement {
    return fixture.nativeElement.querySelector('.attending-toggle input');
  }

  it('shows the attendee count and a View link', () => {
    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('2 attending');
    expect(text).toContain('View');
  });

  it('toggles attendance and adopts the server count', () => {
    forumEvents.setAttending.and.returnValue(of({ success: true, message: '', attending: true, attendeeCount: 5 }));

    const checkbox = attendingCheckbox();
    checkbox.checked = true;
    checkbox.dispatchEvent(new Event('change'));

    expect(forumEvents.setAttending).toHaveBeenCalledWith('crew', 11, true);
    expect(component.isAttending).toBeTrue();
    expect(component.attendeeCount).toBe(5);
  });

  it('reverts attendance when the request fails', () => {
    forumEvents.setAttending.and.returnValue(throwError(() => ({ error: { message: 'nope' } })));

    const checkbox = attendingCheckbox();
    checkbox.checked = true;
    checkbox.dispatchEvent(new Event('change'));

    expect(component.isAttending).toBeFalse();
    expect(component.attendeeCount).toBe(2);
    expect(checkbox.checked).toBeFalse();
    expect(toast.error).toHaveBeenCalledWith('nope');
  });

  it('opens the attendees dialog', () => {
    forumEvents.getAttendees.and.returnValue(of([]));
    component.openAttendees();
    expect(forumEvents.getAttendees).toHaveBeenCalledWith('crew', 11);
    expect(component.attendeesOpen).toBeTrue();
    expect(component.attendeesLoading).toBeFalse();
  });

  it('saves a reminder from hours and minutes', () => {
    forumEvents.setReminder.and.returnValue(of({ success: true, message: '', minutesBefore: 90 }));
    component.startReminderEdit();
    component.reminderHours = 1;
    component.reminderMinutes = 30;

    component.saveReminder();

    expect(forumEvents.setReminder).toHaveBeenCalledWith('crew', 11, 90);
    expect(component.reminderMinutesBefore).toBe(90);
    expect(component.reminderLabel).toBe('1 hour 30 minutes before');
    expect(component.editingReminder).toBeFalse();
  });

  it('rejects a reminder time that has already passed', () => {
    component.reminderHours = 48;
    component.reminderMinutes = 0;
    expect(component.reminderError).toBe('That reminder time has already passed.');

    component.saveReminder();
    expect(forumEvents.setReminder).not.toHaveBeenCalled();
  });

  it('removes a reminder', () => {
    component.reminderMinutesBefore = 30;
    forumEvents.setReminder.and.returnValue(of({ success: true, message: '', minutesBefore: null }));

    component.removeReminder();

    expect(forumEvents.setReminder).toHaveBeenCalledWith('crew', 11, null);
    expect(component.reminderMinutesBefore).toBeNull();
  });

  it('hides attendance and reminder controls for past events', () => {
    component.eventStartsAt = inHours(-2);
    fixture.detectChanges();

    expect(attendingCheckbox()).toBeNull();
    expect(fixture.nativeElement.querySelector('.event-reminder')).toBeNull();
    expect(fixture.nativeElement.textContent).toContain('Past event');
  });
});
