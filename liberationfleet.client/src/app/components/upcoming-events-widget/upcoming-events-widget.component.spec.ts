import { ComponentFixture, TestBed, fakeAsync, flush } from '@angular/core/testing';
import { of } from 'rxjs';
import { UpcomingEventsWidgetComponent } from './upcoming-events-widget.component';
import { ForumEventService } from '../../services/forum-event.service';
import { ProposalCryptoService } from '../../services/crypto/proposal-crypto.service';
import { EncryptionContentService } from '../../services/encryption-content.service';
import { DiscussionListItem } from '../../models/crew-discussion.model';

describe('UpcomingEventsWidgetComponent', () => {
  let fixture: ComponentFixture<UpcomingEventsWidgetComponent>;
  let component: UpcomingEventsWidgetComponent;
  let forumEvents: jasmine.SpyObj<ForumEventService>;
  let crypto: jasmine.SpyObj<ProposalCryptoService>;

  const event = (id: number, hoursFromNow: number, title: string): Partial<DiscussionListItem> => ({
    id,
    title,
    eventStartsAt: new Date(Date.now() + hoursFromNow * 3_600_000).toISOString(),
    attendeeCount: id
  });

  beforeEach(async () => {
    forumEvents = jasmine.createSpyObj<ForumEventService>('ForumEventService', ['getUpcoming']);
    crypto = jasmine.createSpyObj<ProposalCryptoService>('ProposalCryptoService', ['decryptListItems']);
    crypto.decryptListItems.and.callFake(async items => items);

    await TestBed.configureTestingModule({
      imports: [UpcomingEventsWidgetComponent],
      providers: [
        { provide: ForumEventService, useValue: forumEvents },
        { provide: ProposalCryptoService, useValue: crypto },
        { provide: EncryptionContentService, useValue: { whenReady: () => Promise.resolve() } }
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(UpcomingEventsWidgetComponent);
    component = fixture.componentInstance;
  });

  function load(scope: 'crew' | 'fleet', spaceId: number) {
    fixture.componentRef.setInput('scope', scope);
    fixture.componentRef.setInput('spaceId', spaceId);
    fixture.detectChanges();
    flush();
    fixture.detectChanges();
  }

  it('renders nothing when there are no upcoming events', fakeAsync(() => {
    forumEvents.getUpcoming.and.returnValue(of([]));
    load('crew', 3);

    expect(fixture.nativeElement.querySelector('.events-widget')).toBeNull();
  }));

  it('shows only future events, soonest first', fakeAsync(() => {
    forumEvents.getUpcoming.and.returnValue(of([
      event(1, 48, 'Later'),
      event(2, -1, 'Already started'),
      event(3, 2, 'Soonest')
    ]));
    load('crew', 3);

    expect(component.events.map(e => e.title)).toEqual(['Soonest', 'Later']);
    const titles = Array.from(fixture.nativeElement.querySelectorAll('.event-title'))
      .map(el => (el as HTMLElement).textContent?.trim());
    expect(titles).toEqual(['Soonest', 'Later']);
    expect(fixture.nativeElement.textContent).toContain('Upcoming events');
  }));

  it('decrypts with the fleet scope for fleet spaces', fakeAsync(() => {
    forumEvents.getUpcoming.and.returnValue(of([event(1, 5, 'Fleet event')]));
    load('fleet', 9);

    expect(forumEvents.getUpcoming).toHaveBeenCalledWith('fleet');
    expect(crypto.decryptListItems).toHaveBeenCalledWith(jasmine.any(Array), { fleetId: 9 });
  }));

  it('emits the event when a slide is clicked', fakeAsync(() => {
    forumEvents.getUpcoming.and.returnValue(of([event(4, 5, 'Picnic')]));
    load('crew', 3);
    const opened: DiscussionListItem[] = [];
    component.open.subscribe(item => opened.push(item));

    (fixture.nativeElement.querySelector('.carousel-slide') as HTMLElement).click();

    expect(opened.map(item => item.id)).toEqual([4]);
  }));

  it('advances through events with the next control', fakeAsync(() => {
    forumEvents.getUpcoming.and.returnValue(of([event(1, 2, 'First'), event(2, 4, 'Second')]));
    load('crew', 3);

    component.showNext(new Event('click'));
    expect(component.activeIndex).toBe(1);
  }));
});
