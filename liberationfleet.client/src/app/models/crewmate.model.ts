import type { PriorityScoreBreakdown } from './profile.model';

export type CrewmateFriendshipState = 'none' | 'requestSent' | 'requestReceived' | 'friends' | 'blocked';

export interface CrewmatePlatformDisplay {
  platformName: string;
  handle: string;
  isSharedWithViewer: boolean;
}

export interface CrewmateListItem {
  userId: number;
  username: string;
  avatarResourceId?: string | null;
  lastLoginAt: string | null;
  isSelf: boolean;
  isPlaceholderMember: boolean;
  isInSeason?: boolean;
  platformDisplay: CrewmatePlatformDisplay | null;
  friendshipState: CrewmateFriendshipState;
}

export interface CrewmateListResponse {
  success: boolean;
  message: string;
  items: CrewmateListItem[];
}

export interface CrewmatePaymentPlatform {
  platformId: number;
  platformName: string;
  handle: string;
  isPreferred: boolean;
}

export interface CrewmateElectedRole {
  role: string;
  displayName: string;
}

export interface CrewRoleDefinition {
  role: string;
  displayName: string;
  description: string;
  requiresTermDates?: boolean;
}

export interface CrewRoleDefinitionsResponse {
  success: boolean;
  message: string;
  roles: CrewRoleDefinition[];
}

export interface CrewRoleChangeResponse {
  success: boolean;
  message: string;
  proposalId: number;
}

export interface CrewmateProfile {
  userId: number;
  username: string;
  avatarResourceId?: string | null;
  roles: string[];
  electedRoles: CrewmateElectedRole[];
  paymentPlatforms: CrewmatePaymentPlatform[];
  sacrificeCountLastSeason: number;
  sacrificeCountThisSeason: number;
  percentBoost?: number;
  averageMonthlyContributions: number;
  membershipStatus: boolean;
  lifetimeContributions: number;
  receptionThisYear: number;
  priorityScore: number;
  inNeedOfAid: boolean;
  needsSurvivalAid: boolean;
  votesInCrewProposals?: boolean;
  emergencyLevel: number;
  peopleRepresentedCount: number;
  disabilityLevel: number;
  identityGroups?: string[];
  isSurvivalThresholdRecipient: boolean;
  friendshipState: CrewmateFriendshipState;
  canSocialInteract?: boolean;
  isSelf: boolean;
  canAttachFiles: boolean;
  attachmentsDenied?: boolean;
  canCreateProposals: boolean;
  canAttachFilesToCrewContent: boolean;
  canCreateCrewProposals: boolean;
  canProposeAttachFilesGrant: boolean;
  canProposeCreateProposalsGrant: boolean;
  crewmateTenureDays: number;
  canToggleCanAttachFiles: boolean;
  canModerateAttachments: boolean;
  canExportCrewData: boolean;
  canManagePlaceholders?: boolean;
  canImpersonateGiftGiver?: boolean;
  isPlaceholderMember: boolean;
  canClaimIdentity: boolean;
  isInSeason?: boolean;
  canProposeAidStatEdits?: boolean;
  estimatedMonthlyContribution?: number | null;
  totalReceptionAmount?: number | null;
  survivalThresholdReceived?: number | null;
  cycleReceived?: number | null;
  cycleCompleted?: boolean | null;
  hasActiveSeasonCycle?: boolean;
  seasonStarted?: boolean;
  autoJoinSeasonOnStart?: boolean;
  hasActiveCycle?: boolean;
  receptionOrder?: number | null;
  hasAidStatDraft?: boolean;
  isHonoraryMember?: boolean;
  pendingRoleChangeProposalId?: number | null;
  seasonAccounting?: AidSeasonAccounting | null;
  givingSeasonPriority?: PriorityScoreBreakdown | null;
  libraryOfThingsPriority?: PriorityScoreBreakdown | null;
  libraryPriorityTier?: number;
  libraryPriorityAverage?: number;
  monsterCount?: number;
  vanquishedMonsterCount?: number;
  captiveWealth?: number;
}

export interface AidSurvivalThresholdDraft {
  id?: number | null;
  thresholdAmount: number;
  amountRemaining: number;
  /** Client-only edit helper: money already received (threshold − remaining). */
  amountReceived?: number;
  /** Pending unverified gifts scoped to this threshold (from server). */
  pendingAmount?: number;
  order: number;
  /** Calendar year this threshold is tied to. */
  year?: number | null;
  /** Calendar month 1–12 this threshold is tied to. */
  month?: number | null;
  /** Client-only MM/YYYY draft while editing. */
  monthLabel?: string;
}

export interface AidSeasonAccounting {
  cycleReceived: number;
  /** Total cycle target (received + still owed). */
  cycleCap?: number | null;
  hasActiveCycle: boolean;
  receptionOrder?: number | null;
  autoJoinSeasonOnStart: boolean;
  survivalThresholds: AidSurvivalThresholdDraft[];
  removedThresholdIds?: number[];
}

export type CrewmateAidStatField =
  | 'EstimatedMonthlyContribution'
  | 'LifetimeContributions'
  | 'ReceptionThisYear'
  | 'CycleReceived'
  | 'PercentBoost'
  | 'SeasonAccounting'
  | 'InNeedOfAid'
  | 'NeedsSurvivalAid'
  | 'EmergencyLevel'
  | 'DisabilityLevel'
  | 'PeopleRepresentedCount'
  | 'PaymentPlatforms';

export interface ProposeCrewmateAidStatChangeItem {
  field: CrewmateAidStatField;
  newValue: string;
}

export interface CrewmateProfileResponse {
  success: boolean;
  message: string;
  profile: CrewmateProfile | null;
}

export interface CrewmateOperationResponse {
  success: boolean;
  message: string;
  friendshipState: CrewmateFriendshipState;
}

export interface CrewmateKickResponse {
  success: boolean;
  message: string;
  proposalId: number;
}

export interface AddPlaceholderCrewmateRequest {
  name: string;
  paymentPlatforms: Array<{
    platformId: number;
    customPlatformName?: string;
    handle: string;
    isPreferred: boolean;
  }>;
  emergencyLevel?: number;
  peopleRepresentedCount?: number;
  disabilityLevel?: number;
  identityGroups?: string[];
  inNeedOfAid?: boolean;
  needsSurvivalAid?: boolean;
  /** When true, placeholder is treated as a financial member (honorary). */
  isFinancialMember?: boolean;
  estimatedMonthlyContribution?: number;
  percentBoost?: number;
  lifetimeContributionOverride?: number;
  receptionThisYearOverride?: number;
  seasonAccounting?: AidSeasonAccounting;
}

export interface AddPlaceholderCrewmateResponse {
  success: boolean;
  message: string;
  userId: number;
}

export interface KickedCrewmateListItem {
  userId: number;
  username: string;
}

export interface KickedCrewmateListResponse {
  success: boolean;
  message: string;
  items: KickedCrewmateListItem[];
}

export function mapFriendshipState(value: number | string): CrewmateFriendshipState {
  const normalized = typeof value === 'string' ? value.toLowerCase() : '';
  if (normalized === 'requestsent' || value === 1) return 'requestSent';
  if (normalized === 'requestreceived' || value === 2) return 'requestReceived';
  if (normalized === 'friends' || value === 3) return 'friends';
  if (normalized === 'blocked' || value === 4) return 'blocked';
  return 'none';
}

/** Matches server GetCrewmates ordering and "Active now" label window. */
export const CREWMATE_ACTIVE_MINUTES = 5;

export function isCrewmateActiveNow(lastLoginAt: string | null | undefined, nowMs = Date.now()): boolean {
  if (!lastLoginAt) {
    return false;
  }
  const then = new Date(lastLoginAt).getTime();
  if (Number.isNaN(then)) {
    return false;
  }
  const diffMinutes = Math.floor(Math.max(0, nowMs - then) / 60000);
  return diffMinutes < CREWMATE_ACTIVE_MINUTES;
}

export function compareCrewmatesByActivityThenName(a: CrewmateListItem, b: CrewmateListItem, nowMs = Date.now()): number {
  const aActive = isCrewmateActiveNow(a.lastLoginAt, nowMs) ? 1 : 0;
  const bActive = isCrewmateActiveNow(b.lastLoginAt, nowMs) ? 1 : 0;
  if (aActive !== bActive) {
    return bActive - aActive;
  }

  const aLogin = a.lastLoginAt ? new Date(a.lastLoginAt).getTime() : Number.NEGATIVE_INFINITY;
  const bLogin = b.lastLoginAt ? new Date(b.lastLoginAt).getTime() : Number.NEGATIVE_INFINITY;
  const aTime = Number.isNaN(aLogin) ? Number.NEGATIVE_INFINITY : aLogin;
  const bTime = Number.isNaN(bLogin) ? Number.NEGATIVE_INFINITY : bLogin;
  if (aTime !== bTime) {
    return bTime - aTime;
  }

  return a.username.localeCompare(b.username, undefined, { sensitivity: 'base' });
}

export function sortCrewmatesByActivityThenName(items: CrewmateListItem[], nowMs = Date.now()): CrewmateListItem[] {
  return [...items].sort((a, b) => compareCrewmatesByActivityThenName(a, b, nowMs));
}

export function formatLastActive(lastLoginAt: string | null, isSelf = false, isPlaceholderMember = false): string {
  if (isPlaceholderMember) {
    return 'No account yet';
  }

  if (isSelf) {
    return 'You';
  }

  if (!lastLoginAt) {
    return 'No recent activity';
  }

  const then = new Date(lastLoginAt).getTime();
  const now = Date.now();
  const diffMs = Math.max(0, now - then);
  const diffMinutes = Math.floor(diffMs / 60000);

  if (diffMinutes < CREWMATE_ACTIVE_MINUTES) {
    return 'Active now';
  }

  if (diffMinutes < 60) {
    return `Active ${diffMinutes} minute${diffMinutes === 1 ? '' : 's'} ago`;
  }

  const diffHours = Math.floor(diffMinutes / 60);
  if (diffHours < 48) {
    return `Last active ${diffHours} hour${diffHours === 1 ? '' : 's'} ago`;
  }

  const diffDays = Math.floor(diffHours / 24);
  return `Last active ${diffDays} day${diffDays === 1 ? '' : 's'} ago`;
}

export function formatPlatformDisplay(platform: CrewmatePlatformDisplay | null): string {
  if (!platform?.platformName) {
    return 'No payment platform';
  }

  if (platform.handle) {
    return `${platform.platformName} · ${platform.handle}`;
  }

  return platform.platformName;
}
