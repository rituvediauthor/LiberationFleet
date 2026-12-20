import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, map } from 'rxjs';
import { ContentLiker, ContentLikersResponse } from '../models/gift.model';

export type ForumEventScope = 'crew' | 'fleet';

/** Raw upcoming event post; still encrypted until the caller decrypts it with the space key. */
export interface UpcomingForumEventsResponse<TItem> {
  success: boolean;
  message: string;
  items: TItem[];
}

export interface ForumEventAttendanceResponse {
  success: boolean;
  message: string;
  attending: boolean;
  attendeeCount: number;
}

export interface ForumEventReminderResponse {
  success: boolean;
  message: string;
  minutesBefore?: number | null;
}

/** Event endpoints shared by crew and fleet spaces. */
@Injectable({ providedIn: 'root' })
export class ForumEventService {
  private readonly http = inject(HttpClient);

  getUpcoming<TItem>(scope: ForumEventScope): Observable<TItem[]> {
    return this.http.get<UpcomingForumEventsResponse<TItem>>(`${this.base(scope)}/events/upcoming`).pipe(
      map(response => {
        if (!response.success) {
          throw new Error(response.message || 'Failed to load upcoming events');
        }
        return response.items ?? [];
      })
    );
  }

  setAttending(scope: ForumEventScope, postId: number, attending: boolean) {
    return this.http.put<ForumEventAttendanceResponse>(`${this.base(scope)}/${postId}/attending`, { attending });
  }

  getAttendees(scope: ForumEventScope, postId: number): Observable<ContentLiker[]> {
    return this.http.get<ContentLikersResponse>(`${this.base(scope)}/${postId}/attendees`).pipe(
      map(response => {
        if (!response.success) {
          throw new Error(response.message || 'Failed to load attendees');
        }
        return response.items ?? [];
      })
    );
  }

  /** Pass null to clear the reminder. */
  setReminder(scope: ForumEventScope, postId: number, minutesBefore: number | null) {
    return this.http.put<ForumEventReminderResponse>(`${this.base(scope)}/${postId}/reminder`, { minutesBefore });
  }

  private base(scope: ForumEventScope): string {
    return scope === 'crew' ? '/api/forums' : '/api/fleets/current/forums';
  }
}
