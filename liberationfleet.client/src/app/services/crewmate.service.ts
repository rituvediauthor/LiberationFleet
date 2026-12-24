import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { map, Observable, tap } from 'rxjs';
import { BlockCacheInvalidationService } from './block-cache-invalidation.service';
import {
  AddPlaceholderCrewmateRequest,
  AddPlaceholderCrewmateResponse,
  CrewmateKickResponse,
  CrewRoleChangeResponse,
  CrewRoleDefinitionsResponse,
  KickedCrewmateListResponse,
  CrewmateListItem,
  CrewmateListResponse,
  CrewmateOperationResponse,
  CrewmateProfile,
  CrewmateProfileResponse,
  mapFriendshipState
} from '../models/crewmate.model';
import { MentionScope, MentionSearchResponse } from '../utils/mention.util';
import { GiftLogResponse } from '../models/gift.model';

@Injectable({
  providedIn: 'root'
})
export class CrewmateService {
  private readonly apiUrl = '/api/crewmates';
  private blockCaches = inject(BlockCacheInvalidationService);

  constructor(private http: HttpClient) {}

  getCrewmates(): Observable<CrewmateListResponse> {
    return this.http.get<CrewmateListResponse>(this.apiUrl).pipe(
      map(response => ({
        ...response,
        items: (response.items ?? []).map(item => this.mapListItem(item))
      }))
    );
  }

  searchForMention(query: string, scope: MentionScope = 'crew', limit = 3): Observable<MentionSearchResponse> {
    return this.http.get<MentionSearchResponse>(`${this.apiUrl}/search`, {
      params: { q: query, scope, limit }
    });
  }

  getCrewmateProfile(userId: number): Observable<CrewmateProfileResponse> {
    return this.http.get<CrewmateProfileResponse>(`${this.apiUrl}/${userId}`).pipe(
      map(response => ({
        ...response,
        profile: response.profile ? this.mapProfile(response.profile) : null
      }))
    );
  }

  requestFriendship(userId: number): Observable<CrewmateOperationResponse> {
    return this.http.post<CrewmateOperationResponse>(`${this.apiUrl}/${userId}/friend-request`, {})
      .pipe(map(response => this.mapOperation(response)));
  }

  cancelFriendshipRequest(userId: number): Observable<CrewmateOperationResponse> {
    return this.http.delete<CrewmateOperationResponse>(`${this.apiUrl}/${userId}/friend-request`)
      .pipe(map(response => this.mapOperation(response)));
  }

  acceptFriendship(userId: number): Observable<CrewmateOperationResponse> {
    return this.http.post<CrewmateOperationResponse>(`${this.apiUrl}/${userId}/friend-request/accept`, {})
      .pipe(map(response => this.mapOperation(response)));
  }

  rejectFriendship(userId: number): Observable<CrewmateOperationResponse> {
    return this.http.post<CrewmateOperationResponse>(`${this.apiUrl}/${userId}/friend-request/reject`, {})
      .pipe(map(response => this.mapOperation(response)));
  }

  unfriend(userId: number): Observable<CrewmateOperationResponse> {
    return this.http.delete<CrewmateOperationResponse>(`${this.apiUrl}/${userId}/friendship`)
      .pipe(map(response => this.mapOperation(response)));
  }

  blockCrewmate(userId: number): Observable<CrewmateOperationResponse> {
    return this.http.post<CrewmateOperationResponse>(`${this.apiUrl}/${userId}/block`, {})
      .pipe(map(response => this.mapOperation(response)), tap(response => this.invalidateAfterBlockChange(response)));
  }

  unblockCrewmate(userId: number): Observable<CrewmateOperationResponse> {
    return this.http.delete<CrewmateOperationResponse>(`${this.apiUrl}/${userId}/block`)
      .pipe(map(response => this.mapOperation(response)), tap(response => this.invalidateAfterBlockChange(response)));
  }

  removeBlock(blockId: number): Observable<CrewmateOperationResponse> {
    return this.http.delete<CrewmateOperationResponse>(`${this.apiUrl}/blocks/${blockId}`)
      .pipe(map(response => this.mapOperation(response)), tap(response => this.invalidateAfterBlockChange(response)));
  }

  private invalidateAfterBlockChange(response: CrewmateOperationResponse): void {
    if (response.success) {
      this.blockCaches.invalidate();
    }
  }

  kickCrewmate(userId: number, reason: string): Observable<CrewmateKickResponse> {
    return this.http.post<CrewmateKickResponse>(`${this.apiUrl}/${userId}/kick`, { reason });
  }

  kickCrewmateFromSeason(userId: number, reason: string): Observable<CrewmateKickResponse> {
    return this.http.post<CrewmateKickResponse>(`${this.apiUrl}/${userId}/kick-from-season`, { reason });
  }

  getKickedCrewmates(): Observable<KickedCrewmateListResponse> {
    return this.http.get<KickedCrewmateListResponse>(`${this.apiUrl}/kicked`);
  }

  allowRejoin(userId: number): Observable<CrewmateKickResponse> {
    return this.http.post<CrewmateKickResponse>(`${this.apiUrl}/${userId}/allow-rejoin`, {});
  }

  getRoleDefinitions(): Observable<CrewRoleDefinitionsResponse> {
    return this.http.get<CrewRoleDefinitionsResponse>(`${this.apiUrl}/roles`);
  }

  nominateRoles(
    userId: number,
    roles: string[],
    representativeTermStartUtc?: string | null,
    representativeTermEndUtc?: string | null
  ): Observable<CrewRoleChangeResponse> {
    return this.http.post<CrewRoleChangeResponse>(`${this.apiUrl}/${userId}/nominate-roles`, {
      roles,
      representativeTermStartUtc: representativeTermStartUtc ?? null,
      representativeTermEndUtc: representativeTermEndUtc ?? null
    });
  }

  demoteRoles(userId: number, roles: string[]): Observable<CrewRoleChangeResponse> {
    return this.http.post<CrewRoleChangeResponse>(`${this.apiUrl}/${userId}/demote-roles`, { roles });
  }

  toggleCanAttachFiles(userId: number, canAttachFiles: boolean): Observable<CrewmateOperationResponse> {
    return this.http.put<CrewmateOperationResponse>(`${this.apiUrl}/${userId}/can-attach-files`, { canAttachFiles });
  }

  proposeAttachPermission(userId: number): Observable<CrewRoleChangeResponse> {
    return this.http.post<CrewRoleChangeResponse>(`${this.apiUrl}/${userId}/propose-attach-permission`, {});
  }

  proposeProposalPermission(userId: number): Observable<CrewRoleChangeResponse> {
    return this.http.post<CrewRoleChangeResponse>(`${this.apiUrl}/${userId}/propose-proposal-permission`, {});
  }

  proposeAidStatChange(
    userId: number,
    changes: Array<{ field: string; newValue: string }>
  ): Observable<CrewRoleChangeResponse> {
    return this.http.post<CrewRoleChangeResponse>(`${this.apiUrl}/${userId}/propose-aid-stat-change`, {
      changes
    });
  }

  exportCrewmateStates(): Observable<Blob> {
    return this.http.get(`${this.apiUrl}/export-states`, { responseType: 'blob' });
  }

  exportGiftLog(): Observable<GiftLogResponse> {
    return this.http.get<GiftLogResponse>('/api/gifts/export');
  }

  addPlaceholderCrewmate(
    name: string,
    paymentPlatforms: Array<{
      platformId: number;
      customPlatformName?: string;
      handle: string;
      isPreferred: boolean;
    }>,
    aidProfile?: {
      emergencyLevel?: number;
      peopleRepresentedCount?: number;
      disabilityLevel?: number;
      identityGroups?: string[];
    }
  ): Observable<AddPlaceholderCrewmateResponse> {
    return this.http.post<AddPlaceholderCrewmateResponse>(`${this.apiUrl}/placeholders`, {
      name,
      paymentPlatforms,
      emergencyLevel: aidProfile?.emergencyLevel ?? 0,
      peopleRepresentedCount: aidProfile?.peopleRepresentedCount ?? 1,
      disabilityLevel: aidProfile?.disabilityLevel ?? 0,
      identityGroups: aidProfile?.identityGroups ?? []
    });
  }

  addPlaceholderCrewmateRich(body: AddPlaceholderCrewmateRequest): Observable<AddPlaceholderCrewmateResponse> {
    return this.http.post<AddPlaceholderCrewmateResponse>(`${this.apiUrl}/placeholders`, body);
  }

  claimPlaceholderIdentity(userId: number): Observable<CrewmateKickResponse> {
    return this.http.post<CrewmateKickResponse>(`${this.apiUrl}/${userId}/claim-identity`, {});
  }

  mergePlaceholderIntoUser(placeholderUserId: number, targetUserId: number): Observable<CrewmateKickResponse> {
    return this.http.post<CrewmateKickResponse>(`${this.apiUrl}/${placeholderUserId}/merge-placeholder`, {
      targetUserId
    });
  }

  private mapListItem(item: CrewmateListItem): CrewmateListItem {
    return {
      ...item,
      isSelf: !!item.isSelf,
      isPlaceholderMember: !!item.isPlaceholderMember,
      isInSeason: !!item.isInSeason,
      friendshipState: mapFriendshipState(item.friendshipState as unknown as number | string)
    };
  }

  private mapProfile(profile: CrewmateProfile): CrewmateProfile {
    return {
      ...profile,
      roles: profile.roles ?? [],
      electedRoles: profile.electedRoles ?? [],
      canAttachFiles: profile.canAttachFiles ?? false,
      attachmentsDenied: !!profile.attachmentsDenied,
      canCreateProposals: profile.canCreateProposals ?? false,
      canAttachFilesToCrewContent: profile.canAttachFilesToCrewContent ?? false,
      canCreateCrewProposals: profile.canCreateCrewProposals ?? false,
      canProposeAttachFilesGrant: !!profile.canProposeAttachFilesGrant,
      canProposeCreateProposalsGrant: !!profile.canProposeCreateProposalsGrant,
      crewmateTenureDays: profile.crewmateTenureDays ?? 0,
      peopleRepresentedCount: profile.peopleRepresentedCount ?? 1,
      disabilityLevel: profile.disabilityLevel ?? 0,
      needsSurvivalAid: !!profile.needsSurvivalAid,
      identityGroups: profile.identityGroups ?? [],
      canToggleCanAttachFiles: !!profile.canToggleCanAttachFiles,
      canModerateAttachments: !!profile.canModerateAttachments,
      canExportCrewData: !!profile.canExportCrewData,
      isPlaceholderMember: !!profile.isPlaceholderMember,
      canClaimIdentity: !!profile.canClaimIdentity,
      canManagePlaceholders: !!profile.canManagePlaceholders,
      canProposeAidStatEdits: !!profile.canProposeAidStatEdits,
      isInSeason: !!profile.isInSeason,
      friendshipState: mapFriendshipState(profile.friendshipState as unknown as number | string),
      canSocialInteract: profile.canSocialInteract !== false
    };
  }

  private mapOperation(response: CrewmateOperationResponse): CrewmateOperationResponse {
    return {
      ...response,
      friendshipState: mapFriendshipState(response.friendshipState as unknown as number | string)
    };
  }
}
