import { CrewPrivacy, CrewScope } from './crew.model';
import { CrewmateFriendshipState } from './crewmate.model';
import {
  GiftLogEntry,
  GiftRecordItem,
  NextAidInfo,
  ReceptionOrderEntry
} from './gift.model';

export type FleetPrivacy = CrewPrivacy;
export type FleetScope = CrewScope;

export interface FleetStatus {
  hasFleet: boolean;
  fleetId?: number;
  fleetName?: string;
  allowCrossCrewGiving?: boolean;
  joinCode?: string;
  libraryOfThingsEnabled?: boolean;
  needsRuleAcceptance?: boolean;
  imageResourceId?: string | null;
  isNoCrewMember?: boolean;
}

export interface FleetLibraryStatus {
  success: boolean;
  message: string;
  libraryOfThingsEnabled: boolean;
  fleetId?: number | null;
}

export interface Fleet {
  id: number;
  name: string;
  privacy: FleetPrivacy;
  scope: FleetScope;
  countryCode?: string | null;
  allowedZipCodes?: string[];
  joinCode: string;
  crewCount?: number;
  requireApprovalForEdits?: boolean;
  duoVoteTimeoutMode?: string;
  autoResolveOverTime?: boolean;
  baseAutoResolveHours?: number;
  changeAutoResolveTimerOnFirstReject?: boolean;
  autoResolveHoursAfterFirstReject?: number;
  libraryOfThingsEnabled?: boolean;
  allowCrewmateFileAttachments?: boolean;
  minimumCrewmateTenureDaysForAttachments?: number;
  minimumContributionForAttachments?: number;
  minimumCrewmateTenureDaysForProposals?: number;
  minimumContributionForProposals?: number;
  imageResourceId?: string | null;
  imageSetByUserId?: number | null;
  libraryPriorityAverage?: number;
  libraryPriorityTierCounts?: number[];
  memberCount?: number;
  givingSeasonContributions?: number;
  libraryOfThingsContributions?: number;
  totalContributions?: number;
  emergencyMemberCount?: number;
  emergencyLevelSum?: number;
}

export interface CreateFleetRequest {
  name: string;
  privacy: FleetPrivacy;
  scope: FleetScope;
  countryCode?: string | null;
  allowedZipCodes?: string[];
}

export interface SearchFleetsRequest {
  scope: FleetScope;
  page: number;
  pageSize: number;
  countryCode?: string | null;
  zipCode?: string | null;
}

export interface FleetSearchResult {
  success: boolean;
  message: string;
  items: Fleet[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface FleetOperationResult {
  success: boolean;
  message: string;
  fleet?: Fleet;
  proposalsSubmitted?: boolean;
  proposalsCreated?: number;
}

export interface UpdateFleetRequest {
  name: string;
  privacy: FleetPrivacy;
  scope: FleetScope;
  countryCode?: string | null;
  allowedZipCodes?: string[];
  requireApprovalForEdits: boolean;
  duoVoteTimeoutMode: string;
  autoResolveOverTime: boolean;
  baseAutoResolveHours: number;
  changeAutoResolveTimerOnFirstReject: boolean;
  autoResolveHoursAfterFirstReject: number;
  libraryOfThingsEnabled: boolean;
  allowCrewmateFileAttachments: boolean;
  minimumCrewmateTenureDaysForAttachments: number;
  minimumContributionForAttachments: number;
  minimumCrewmateTenureDaysForProposals: number;
  minimumContributionForProposals: number;
  imageResourceId?: string | null;
}

export interface PublicFleetRule {
  id: number;
  title: string;
  description: string;
}

export interface PublicFleetRulesResponse {
  success: boolean;
  message: string;
  fleetId: number;
  fleetName: string;
  items: PublicFleetRule[];
}

export interface FleetRule {
  id: number;
  createdByUserId: number;
  createdByUsername: string;
  createdAt: string;
  updatedAt: string;
  isPublic: boolean;
  title: string;
  description: string;
}

export interface FleetRuleListResponse {
  success: boolean;
  message: string;
  items: FleetRule[];
}

export interface FleetRuleDetailResponse {
  success: boolean;
  message: string;
  rule?: FleetRule;
}

export interface FleetRuleOperationResponse {
  success: boolean;
  message: string;
  ruleId?: number;
  proposalsSubmitted?: boolean;
  proposalId?: number;
}

export interface WriteFleetRuleBody {
  isPublic: boolean;
  title: string;
  description: string;
}

export interface SubmitFleetJoinRequestBody {
  fleetId?: number;
  joinCode?: string;
  acceptedRuleIds: number[];
}

export interface FleetJoinRequestListItem {
  proposalId: number;
  fleetId: number;
  fleetName: string;
  status: string;
  approveCount: number;
  disapproveCount: number;
  approvalTimerEndsAt?: string | null;
  createdAt: string;
}

export interface FleetJoinRequestListResponse {
  success: boolean;
  message: string;
  items: FleetJoinRequestListItem[];
}

export interface FleetJoinRequestOperationResponse {
  success: boolean;
  message: string;
  proposalId?: number;
}

export interface CrewLookupDto {
  crewId: number;
  crewName: string;
  memberCount: number;
  alreadyInFleet: boolean;
  isOwnCrew: boolean;
}

export interface CrewLookupResponse {
  success: boolean;
  message: string;
  crew?: CrewLookupDto | null;
}

export interface InviteCrewToFleetResponse {
  success: boolean;
  message: string;
  proposalId?: number;
  crewId?: number;
  crewName?: string;
}

export interface FleetCrewListItem {
  crewId: number;
  crewName: string;
  memberCount: number;
  maxSize?: number;
  isOwnCrew?: boolean;
  isNoCrew?: boolean;
  joinedAt?: string;
}

export interface FleetCrewListResponse {
  success: boolean;
  message: string;
  items: FleetCrewListItem[];
}

export interface FleetCrewmateSummary {
  userId: number;
  username: string;
  avatarResourceId?: string | null;
  isSelf?: boolean;
}

export interface FleetCrewmateProfile {
  userId: number;
  username: string;
  avatarResourceId?: string | null;
  paymentPlatforms: Array<{
    platformId: number;
    platformName: string;
    handle: string;
    isPreferred: boolean;
  }>;
  priorityScore: number;
  libraryPriorityTier?: number;
  libraryPriorityAverage?: number;
  friendshipState: CrewmateFriendshipState;
  canSocialInteract: boolean;
  isSelf: boolean;
  homeCrewId?: number | null;
  homeCrewName?: string | null;
  monsterCount?: number;
  vanquishedMonsterCount?: number;
  captiveWealth?: number;
  isNoCrewMember?: boolean;
  canProposeFleetKick?: boolean;
  pendingFleetKickProposalId?: number | null;
}

export interface FleetCrewmateProfileResponse {
  success: boolean;
  message: string;
  profile?: FleetCrewmateProfile | null;
}

export interface FleetCrewDetail {
  crewId: number;
  crewName: string;
  memberCount: number;
  maxSize?: number;
  isOwnCrew?: boolean;
  isNoCrew?: boolean;
  canKick?: boolean;
  canJoin?: boolean;
  crewmates: FleetCrewmateSummary[];
}

export interface FleetCrewDetailResponse {
  success: boolean;
  message: string;
  crew?: FleetCrewDetail;
}

export interface FleetCrewOperationResponse {
  success: boolean;
  message: string;
  proposalId?: number;
}

export interface FleetGiftLogResponse {
  success: boolean;
  message: string;
  items: GiftLogEntry[];
  hasMore: boolean;
}

export interface FleetReceptionOrderResponse {
  success: boolean;
  message: string;
  items: ReceptionOrderEntry[];
}

export interface FleetRecordGiftsRequest {
  gifts: GiftRecordItem[];
}

export interface FleetRecordGiftsResponse {
  success: boolean;
  message: string;
}

export interface FleetNextAidResponse {
  success: boolean;
  message: string;
  nextAid?: NextAidInfo | null;
}

export interface FleetEmergencyListItem {
  id: number;
  crewId?: number;
  crewName?: string;
  requesterUserId: number;
  requesterUsername: string;
  purposePreview: string;
  amountNeeded: number;
  amountFulfilled: number;
  amountRemaining: number;
  amountSplitCommitted?: number;
  amountUncovered?: number;
  createdAt: string;
}

export interface FleetEmergencyListResponse {
  success: boolean;
  message: string;
  items: FleetEmergencyListItem[];
}
