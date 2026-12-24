import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable, Subject, map, of, shareReplay, tap, throwError } from 'rxjs';
import { catchError } from 'rxjs/operators';
import {
  CreateFleetRequest,
  CrewLookupResponse,
  FleetCrewDetailResponse,
  FleetCrewListResponse,
  FleetCrewmateProfileResponse,
  FleetCrewOperationResponse,
  FleetEmergencyListResponse,
  FleetGiftLogResponse,
  FleetJoinRequestListResponse,
  FleetJoinRequestOperationResponse,
  FleetLibraryStatus,
  FleetNextAidResponse,
  FleetOperationResult,
  FleetReceptionOrderResponse,
  FleetRecordGiftsRequest,
  FleetRecordGiftsResponse,
  FleetRuleDetailResponse,
  FleetRuleListResponse,
  FleetRuleOperationResponse,
  FleetSearchResult,
  FleetStatus,
  InviteCrewToFleetResponse,
  PublicFleetRulesResponse,
  SearchFleetsRequest,
  SubmitFleetJoinRequestBody,
  UpdateFleetRequest,
  WriteFleetRuleBody
} from '../models/fleet.model';
import { mapFriendshipState } from '../models/crewmate.model';
import { ChatRoomListResponse } from '../models/chat.model';
import { GiftLogQueryOptions } from '../models/gift.model';
import {
  LibraryOfferingKind,
  LibraryUnitDetail,
  LibraryUnitDetailResponse,
  LibraryUnitListPage,
  LibraryUnitListResponse
} from '../models/library.model';
import {
  CreateFleetForumCommentRequest,
  CreateFleetForumRequest,
  FleetForumCommentRepliesResponse,
  FleetForumDetailResponse,
  FleetForumLikeToggleResponse,
  FleetForumListResponse,
  FleetForumOperationResponse,
  UpdateFleetForumCommentRequest,
  UpdateFleetForumRequest
} from '../models/fleet-forum.model';
import { AppStorageService } from './storage/app-storage.service';
import { FLEET_STATUS_CACHE_STORAGE_KEY } from './storage/storage-keys';
import {
  clearUserScopedJson,
  readUserScopedJson,
  writeUserScopedJson
} from './storage/user-scoped-snapshot';

@Injectable({
  providedIn: 'root'
})
export class FleetService {
  private readonly apiUrl = '/api/fleets';
  private statusRequest$: Observable<FleetStatus> | null = null;
  private readonly statusChangedSubject = new Subject<void>();
  /** Emits when the session fleet status cache is cleared or replaced. */
  readonly statusChanged$ = this.statusChangedSubject.asObservable();

  private readonly storage = inject(AppStorageService);

  constructor(private http: HttpClient) {}

  /**
   * Session-cached fleet status. Concurrent callers share one in-flight request.
   * Pass forceRefresh after join/leave/settings changes.
   * Errors are not sticky-cached — a later call can retry.
   */
  getStatus(forceRefresh = false): Observable<FleetStatus> {
    if (forceRefresh) {
      this.clearStatusCache();
    }
    if (!this.statusRequest$) {
      this.statusRequest$ = this.http.get<FleetStatus>(`${this.apiUrl}/status`).pipe(
        tap(status => this.persistStatus(status)),
        catchError(err => {
          this.statusRequest$ = null;
          return throwError(() => err);
        }),
        shareReplay({ bufferSize: 1, refCount: false })
      );
    }
    return this.statusRequest$;
  }

  clearStatusCache(): void {
    this.statusRequest$ = null;
    this.statusChangedSubject.next();
  }

  /** Replace the session cache after a successful save (avoids an extra GET). */
  setCachedStatus(status: FleetStatus): void {
    this.statusRequest$ = of(status).pipe(shareReplay({ bufferSize: 1, refCount: false }));
    this.persistStatus(status);
    this.statusChangedSubject.next();
  }

  /** Last successful fleet status for this signed-in user. Null if none or another account. */
  peekPersistedStatus(): FleetStatus | null {
    return readUserScopedJson<FleetStatus>(this.storage, FLEET_STATUS_CACHE_STORAGE_KEY);
  }

  clearSessionCache(): void {
    this.statusRequest$ = null;
    clearUserScopedJson(this.storage, FLEET_STATUS_CACHE_STORAGE_KEY);
  }

  private persistStatus(status: FleetStatus): void {
    writeUserScopedJson(this.storage, FLEET_STATUS_CACHE_STORAGE_KEY, status);
  }

  acceptRules(acceptedRuleIds: number[]): Observable<FleetOperationResult> {
    return this.http.post<FleetOperationResult>(`${this.apiUrl}/accept-rules`, { acceptedRuleIds }).pipe(
      tap(result => {
        if (result.success) {
          this.clearStatusCache();
        }
      })
    );
  }

  lookupCrewByJoinCode(joinCode: string): Observable<CrewLookupResponse> {
    return this.http.get<CrewLookupResponse>(`${this.apiUrl}/lookup-crew`, {
      params: { joinCode: joinCode.trim().toUpperCase() }
    });
  }

  inviteCrew(joinCode: string): Observable<InviteCrewToFleetResponse> {
    return this.http.post<InviteCrewToFleetResponse>(`${this.apiUrl}/invite-crew`, {
      joinCode: joinCode.trim().toUpperCase()
    }).pipe(
      tap(result => {
        if (result.success) {
          this.clearStatusCache();
        }
      })
    );
  }

  create(request: CreateFleetRequest): Observable<FleetOperationResult> {
    return this.http.post<FleetOperationResult>(this.apiUrl, request).pipe(
      tap(result => {
        if (result.success) {
          this.clearStatusCache();
        }
      })
    );
  }

  search(request: SearchFleetsRequest): Observable<FleetSearchResult> {
    return this.http.post<FleetSearchResult>(`${this.apiUrl}/search`, request);
  }

  getPublicRules(fleetId: number): Observable<PublicFleetRulesResponse> {
    return this.http.get<PublicFleetRulesResponse>(`${this.apiUrl}/${fleetId}/public-rules`);
  }

  getPublicRulesByJoinCode(joinCode: string): Observable<PublicFleetRulesResponse> {
    return this.http.get<PublicFleetRulesResponse>(`${this.apiUrl}/public-rules`, {
      params: { joinCode: joinCode.trim().toUpperCase() }
    });
  }

  submitJoinRequest(body: SubmitFleetJoinRequestBody): Observable<FleetJoinRequestOperationResponse> {
    return this.http.post<FleetJoinRequestOperationResponse>(`${this.apiUrl}/join-request`, body);
  }

  getMyJoinRequests(): Observable<FleetJoinRequestListResponse> {
    return this.http.get<FleetJoinRequestListResponse>(`${this.apiUrl}/join-requests/mine`);
  }

  getCurrent(): Observable<FleetOperationResult> {
    return this.http.get<FleetOperationResult>(`${this.apiUrl}/current`);
  }

  updateCurrent(request: UpdateFleetRequest): Observable<FleetOperationResult> {
    return this.http.put<FleetOperationResult>(`${this.apiUrl}/current`, request).pipe(
      tap(result => {
        if (!result.success) {
          return;
        }
        if (result.fleet && !result.proposalsSubmitted) {
          // Silent clear — caller refreshes via setCachedStatus after image invalidation.
          this.statusRequest$ = null;
          return;
        }
        this.clearStatusCache();
      })
    );
  }

  leaveFleet(): Observable<FleetOperationResult> {
    return this.http.post<FleetOperationResult>(`${this.apiUrl}/leave`, {}).pipe(
      tap(result => {
        if (result.success) {
          this.clearStatusCache();
        }
      })
    );
  }

  getCrews(): Observable<FleetCrewListResponse> {
    return this.http.get<FleetCrewListResponse>(`${this.apiUrl}/current/crews`);
  }

  getCrewDetail(crewId: number): Observable<FleetCrewDetailResponse> {
    return this.http.get<FleetCrewDetailResponse>(`${this.apiUrl}/current/crews/${crewId}`);
  }

  getCrewmateProfile(userId: number): Observable<FleetCrewmateProfileResponse> {
    return this.http.get<FleetCrewmateProfileResponse>(`${this.apiUrl}/current/crewmates/${userId}`).pipe(
      map(response => {
        if (!response.profile) {
          return response;
        }
        return {
          ...response,
          profile: {
            ...response.profile,
            paymentPlatforms: response.profile.paymentPlatforms ?? [],
            friendshipState: mapFriendshipState(
              response.profile.friendshipState as unknown as number | string
            ),
            canSocialInteract: response.profile.canSocialInteract !== false
          }
        };
      })
    );
  }

  kickCrew(crewId: number, reason: string): Observable<FleetCrewOperationResponse> {
    return this.http.post<FleetCrewOperationResponse>(`${this.apiUrl}/current/crews/${crewId}/kick`, { reason });
  }

  kickMember(userId: number, reason: string): Observable<FleetCrewOperationResponse> {
    return this.http.post<FleetCrewOperationResponse>(`${this.apiUrl}/current/crewmates/${userId}/kick`, { reason });
  }

  joinCrew(crewId: number, acceptedRuleIds: number[] = []): Observable<FleetCrewOperationResponse> {
    return this.http.post<FleetCrewOperationResponse>(`${this.apiUrl}/current/crews/${crewId}/join`, {
      acceptedRuleIds
    });
  }

  getGiftLog(options?: GiftLogQueryOptions): Observable<FleetGiftLogResponse> {
    const params: Record<string, string> = {};
    if (options?.limit != null) {
      params['limit'] = String(options.limit);
    }
    if (options?.beforeCreatedAt) {
      params['beforeCreatedAt'] = options.beforeCreatedAt;
    }
    if (options?.beforeId != null) {
      params['beforeId'] = String(options.beforeId);
    }
    return this.http.get<FleetGiftLogResponse>(`${this.apiUrl}/current/gift-log`, { params });
  }

  getReceptionOrder(): Observable<FleetReceptionOrderResponse> {
    return this.http.get<FleetReceptionOrderResponse>(`${this.apiUrl}/current/reception-order`);
  }

  recordGifts(request: FleetRecordGiftsRequest): Observable<FleetRecordGiftsResponse> {
    return this.http.post<FleetRecordGiftsResponse>(`${this.apiUrl}/current/gifts`, request);
  }

  getNextAid(): Observable<FleetNextAidResponse> {
    return this.http.get<FleetNextAidResponse>(`${this.apiUrl}/current/next-aid`);
  }

  getEmergencies(): Observable<FleetEmergencyListResponse> {
    return this.http.get<FleetEmergencyListResponse>(`${this.apiUrl}/current/emergencies`);
  }

  getLibraryStatus(): Observable<FleetLibraryStatus> {
    return this.http.get<FleetLibraryStatus>(`${this.apiUrl}/current/library-status`);
  }

  getLibraryDurableUnits(options?: {
    search?: string;
    categoryIds?: number[];
    limit?: number;
    offset?: number;
  }): Observable<LibraryUnitListPage> {
    return this.getLibraryUnitListPage('durable-units', options);
  }

  getLibraryStockUnits(
    kind: Extract<LibraryOfferingKind, 'Consumable' | 'Service'>,
    options?: {
      search?: string;
      categoryIds?: number[];
      limit?: number;
      offset?: number;
    }
  ): Observable<LibraryUnitListPage> {
    return this.getLibraryUnitListPage('stock-units', options, kind);
  }

  getLibraryUnit(unitId: number): Observable<LibraryUnitDetail> {
    return this.http.get<LibraryUnitDetailResponse>(`${this.apiUrl}/current/library/units/${unitId}`).pipe(
      map(response => {
        if (!response.success || !response.item) {
          throw new Error(response.message || 'Failed to load item');
        }
        return response.item;
      })
    );
  }

  private getLibraryUnitListPage(
    path: string,
    options?: { search?: string; categoryIds?: number[]; limit?: number; offset?: number },
    kind?: Extract<LibraryOfferingKind, 'Consumable' | 'Service'>
  ): Observable<LibraryUnitListPage> {
    let params = new HttpParams();
    if (kind) {
      params = params.set('kind', kind);
    }
    if (options?.search?.trim()) {
      params = params.set('search', options.search.trim());
    }
    for (const categoryId of options?.categoryIds ?? []) {
      params = params.append('categoryIds', categoryId.toString());
    }
    if (options?.limit) {
      params = params.set('limit', options.limit.toString());
    }
    if (options?.offset) {
      params = params.set('offset', options.offset.toString());
    }

    return this.http.get<LibraryUnitListResponse>(`${this.apiUrl}/current/library/${path}`, { params }).pipe(
      map(response => {
        if (!response.success) {
          throw new Error(response.message || 'Failed to load offerings');
        }
        return { items: response.items, hasMore: response.hasMore };
      })
    );
  }

  getChats(): Observable<ChatRoomListResponse> {
    return this.http.get<ChatRoomListResponse>(`${this.apiUrl}/current/chats`);
  }

  getRules(): Observable<FleetRuleListResponse> {
    return this.http.get<FleetRuleListResponse>(`${this.apiUrl}/current/rules`);
  }

  getRule(id: number): Observable<FleetRuleDetailResponse> {
    return this.http.get<FleetRuleDetailResponse>(`${this.apiUrl}/current/rules/${id}`);
  }

  createRule(body: WriteFleetRuleBody): Observable<FleetRuleOperationResponse> {
    return this.http.post<FleetRuleOperationResponse>(`${this.apiUrl}/current/rules`, body);
  }

  updateRule(id: number, body: WriteFleetRuleBody): Observable<FleetRuleOperationResponse> {
    return this.http.put<FleetRuleOperationResponse>(`${this.apiUrl}/current/rules/${id}`, body);
  }

  deleteRule(id: number): Observable<FleetRuleOperationResponse> {
    return this.http.delete<FleetRuleOperationResponse>(`${this.apiUrl}/current/rules/${id}`);
  }

  getForums(options?: { offset?: number; limit?: number }): Observable<FleetForumListResponse> {
    const params: Record<string, string> = {};
    if (options?.offset != null) {
      params['offset'] = String(options.offset);
    }
    if (options?.limit != null) {
      params['limit'] = String(options.limit);
    }
    return this.http.get<FleetForumListResponse>(`${this.apiUrl}/current/forums`, { params });
  }

  getForum(id: number): Observable<FleetForumDetailResponse> {
    return this.http.get<FleetForumDetailResponse>(`${this.apiUrl}/current/forums/${id}`);
  }

  getForumCommentReplies(postId: number, parentCommentId: number): Observable<FleetForumCommentRepliesResponse> {
    return this.http.get<FleetForumCommentRepliesResponse>(
      `${this.apiUrl}/current/forums/${postId}/comments/${parentCommentId}/replies`
    );
  }

  createForum(body: CreateFleetForumRequest): Observable<FleetForumOperationResponse> {
    return this.http.post<FleetForumOperationResponse>(`${this.apiUrl}/current/forums`, {
      nonce: body.nonce,
      ciphertext: body.ciphertext,
      keyVersion: body.keyVersion ?? 1,
      isAdultContent: body.isAdultContent ?? false,
      mentionedUserIds: body.mentionedUserIds ?? [],
      notificationPreview: body.notificationPreview ?? null,
      eventStartsAt: body.eventStartsAt ?? null
    });
  }

  updateForum(id: number, body: UpdateFleetForumRequest): Observable<FleetForumOperationResponse> {
    return this.http.put<FleetForumOperationResponse>(`${this.apiUrl}/current/forums/${id}`, {
      nonce: body.nonce,
      ciphertext: body.ciphertext,
      keyVersion: body.keyVersion ?? 1,
      mentionedUserIds: body.mentionedUserIds ?? [],
      eventStartsAt: body.eventStartsAt
    });
  }

  deleteForum(id: number): Observable<FleetForumOperationResponse> {
    return this.http.delete<FleetForumOperationResponse>(`${this.apiUrl}/current/forums/${id}`);
  }

  createForumComment(id: number, body: CreateFleetForumCommentRequest): Observable<FleetForumOperationResponse> {
    return this.http.post<FleetForumOperationResponse>(`${this.apiUrl}/current/forums/${id}/comments`, {
      parentCommentId: body.parentCommentId ?? null,
      nonce: body.nonce,
      ciphertext: body.ciphertext,
      keyVersion: body.keyVersion ?? 1,
      mentionedUserIds: body.mentionedUserIds ?? [],
      notificationPreview: body.notificationPreview ?? null
    });
  }

  updateForumComment(
    postId: number,
    commentId: number,
    body: UpdateFleetForumCommentRequest
  ): Observable<FleetForumOperationResponse> {
    return this.http.put<FleetForumOperationResponse>(
      `${this.apiUrl}/current/forums/${postId}/comments/${commentId}`,
      {
        nonce: body.nonce,
        ciphertext: body.ciphertext,
        keyVersion: body.keyVersion ?? 1,
        mentionedUserIds: body.mentionedUserIds ?? []
      }
    );
  }

  toggleForumPostLike(
    postId: number,
    notificationPreview?: string | null
  ): Observable<FleetForumLikeToggleResponse> {
    return this.http.post<FleetForumLikeToggleResponse>(`${this.apiUrl}/current/forums/${postId}/like`, {
      notificationPreview: notificationPreview ?? null
    });
  }

  toggleForumCommentLike(
    postId: number,
    commentId: number,
    notificationPreview?: string | null
  ): Observable<FleetForumLikeToggleResponse> {
    return this.http.post<FleetForumLikeToggleResponse>(
      `${this.apiUrl}/current/forums/${postId}/comments/${commentId}/like`,
      { notificationPreview: notificationPreview ?? null }
    );
  }

  getForumPostLikers(postId: number) {
    return this.http.get<{ success: boolean; message: string; items: Array<{ userId: number; username: string; avatarResourceId?: string | null }> }>(
      `${this.apiUrl}/current/forums/${postId}/likers`
    ).pipe(
      map(response => {
        if (!response.success) {
          throw new Error(response.message || 'Failed to load likers');
        }
        return response.items ?? [];
      })
    );
  }

  getForumCommentLikers(postId: number, commentId: number) {
    return this.http.get<{ success: boolean; message: string; items: Array<{ userId: number; username: string; avatarResourceId?: string | null }> }>(
      `${this.apiUrl}/current/forums/${postId}/comments/${commentId}/likers`
    ).pipe(
      map(response => {
        if (!response.success) {
          throw new Error(response.message || 'Failed to load likers');
        }
        return response.items ?? [];
      })
    );
  }
}
