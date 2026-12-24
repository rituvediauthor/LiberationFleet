import { TestBed } from '@angular/core/testing';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ForumEventService } from './forum-event.service';
import { provideHttpClient, withInterceptorsFromDi } from '@angular/common/http';

describe('ForumEventService', () => {
  let service: ForumEventService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
    imports: [],
    providers: [provideHttpClient(withInterceptorsFromDi()), provideHttpClientTesting()]
});
    service = TestBed.inject(ForumEventService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('loads upcoming crew events', () => {
    let result: Array<{ id: number }> | undefined;
    service.getUpcoming<{ id: number }>('crew').subscribe(items => (result = items));

    const req = httpMock.expectOne('/api/forums/events/upcoming');
    expect(req.request.method).toBe('GET');
    req.flush({ success: true, message: '', items: [{ id: 4 }] });

    expect(result).toEqual([{ id: 4 }]);
  });

  it('uses the fleet base path for fleet events', () => {
    service.getUpcoming('fleet').subscribe();
    httpMock.expectOne('/api/fleets/current/forums/events/upcoming').flush({ success: true, message: '', items: [] });
  });

  it('puts attendance', () => {
    service.setAttending('crew', 7, true).subscribe();

    const req = httpMock.expectOne('/api/forums/7/attending');
    expect(req.request.method).toBe('PUT');
    expect(req.request.body).toEqual({ attending: true });
    req.flush({ success: true, message: '', attending: true, attendeeCount: 1 });
  });

  it('loads attendees and errors when unsuccessful', () => {
    let error: unknown;
    service.getAttendees('fleet', 9).subscribe({ error: err => (error = err) });

    httpMock.expectOne('/api/fleets/current/forums/9/attendees')
      .flush({ success: false, message: 'This post is not an event.', items: [] });

    expect((error as Error).message).toBe('This post is not an event.');
  });

  it('sets and clears reminders', () => {
    service.setReminder('crew', 3, 90).subscribe();
    const setReq = httpMock.expectOne('/api/forums/3/reminder');
    expect(setReq.request.method).toBe('PUT');
    expect(setReq.request.body).toEqual({ minutesBefore: 90 });
    setReq.flush({ success: true, message: '', minutesBefore: 90 });

    service.setReminder('crew', 3, null).subscribe();
    const clearReq = httpMock.expectOne('/api/forums/3/reminder');
    expect(clearReq.request.body).toEqual({ minutesBefore: null });
    clearReq.flush({ success: true, message: '', minutesBefore: null });
  });
});
