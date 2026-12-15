import { EncryptedPayload } from './crypto.model';
import { PaymentPlatformAccount } from './profile.model';
import { ProposalAttachment, ResolvedAttachment } from './proposal.model';
import { SeaMonsterAttack } from './sea-monster.model';

export type GiftLogType =
  | 'direct'
  | 'initiated'
  | 'completed'
  | 'seasonstarted'
  | 'cyclestarted'
  | 'survivalthresholdsrefreshed';
export type ReceptionEntryType = 'survivalThreshold' | 'cycle' | 'catchUp' | 'representative';
export type CustomGiftCategory =
  | 'cycle'
  | 'survivalThreshold'
  | 'emergency'
  | 'payback'
  | 'other'
  | 'representative';
export type GiftEntryStatus = 'pending' | 'completed' | 'cantComplete' | 'unverified';
export type GiftDisplayFlag = 'notComplete' | 'cantComplete' | 'unverified';
export type GiftVerificationAction =
  | 'confirmReceived'
  | 'confirmNotReceived'
  | 'completeTransfer'
  | 'cantComplete';

export type PaymentPlatform = string;

export interface PaymentPlatformOption {
  id: number;
  name: string;
}

export interface CrewMember {
  id: number;
  username: string;
  platformIds: number[];
}

export interface GiftLogEntry {
  id: number;
  type: GiftLogType;
  giverId: number;
  giverName: string;
  recipientId: number;
  recipientName: string;
  middlemanId?: number;
  middlemanName?: string;
  impersonatedByUserId?: number | null;
  impersonatedByUsername?: string | null;
  verifiedByUserId?: number | null;
  verifiedByUsername?: string | null;
  amount: number;
  platform: PaymentPlatform;
  timestamp: Date;
  message: string;
  relatedUserIds: number[];
  status?: GiftEntryStatus;
  verificationStatus?: string;
  displayFlag?: GiftDisplayFlag | null;
  customGiftCategory?: CustomGiftCategory | null;
  availableActions?: GiftVerificationAction[];
  completionPlatformOptions?: PaymentPlatformOption[];
  hasEncryptedContent?: boolean;
  encryptedPayload?: EncryptedPayload | null;
  likeCount?: number;
  likedByCurrentUser?: boolean;
  commentCount?: number;
  isSeasonLocked?: boolean;
  crewId?: number;
  attacks?: SeaMonsterAttack[];
}

export interface ContentLiker {
  userId: number;
  username: string;
  avatarResourceId?: string | null;
}

export interface ContentLikersResponse {
  success: boolean;
  message: string;
  items: ContentLiker[];
}

export interface GiftComment {
  id: number;
  authorUserId: number;
  authorUsername: string;
  authorAvatarResourceId?: string | null;
  parentCommentId?: number | null;
  replyToCommentId?: number | null;
  replyToUsername?: string | null;
  createdAt: Date;
  replyCount: number;
  hasEncryptedContent?: boolean;
  encryptedPayload?: EncryptedPayload | null;
  body?: string;
  attachments?: ProposalAttachment[];
  resolvedAttachments?: ResolvedAttachment[];
  likeCount?: number;
  likedByCurrentUser?: boolean;
  replies?: GiftComment[];
  repliesExpanded?: boolean;
}

export interface GiftDetail extends GiftLogEntry {
  comments: GiftComment[];
}

export interface GiftDetailResponse {
  success: boolean;
  message: string;
  entry?: GiftDetail;
}

export interface GiftCommentRepliesResponse {
  success: boolean;
  message: string;
  items: GiftComment[];
}

export interface GiftLikeToggleResponse {
  success: boolean;
  message: string;
  liked: boolean;
  likeCount: number;
}

export interface GiftEngagementOperationResponse {
  success: boolean;
  message: string;
  commentId?: number;
}

export interface SeasonProfile {
  paymentPlatforms: PaymentPlatformAccount[];
  inNeedOfAid: boolean;
  emergencyLevel: number;
  peopleRepresentedCount: number;
  disabilityLevel: number;
  identityGroups: string[];
  needsSurvivalAid: boolean;
  canToggleInNeedOff: boolean;
  inNeedToggleThreshold: number;
  estimatedMonthlyContribution: number;
  canEditEstimatedContribution: boolean;
  givingSeasonJoinedAt?: string | null;
  priorityScore: number;
}

export interface SeasonProfileResponse {
  success: boolean;
  message: string;
  profile?: SeasonProfile;
}

export interface UpdateSeasonProfileRequest {
  paymentPlatforms: Array<{
    id: number;
    platformId: number;
    customPlatformName?: string;
    platform: string;
    handle: string;
    isPreferred: boolean;
  }>;
  inNeedOfAid: boolean;
  emergencyLevel: number;
  peopleRepresentedCount: number;
  disabilityLevel: number;
  identityGroups: string[];
  needsSurvivalAid: boolean;
  estimatedMonthlyContribution: number;
}

export interface PendingMiddlemanGift {
  id: number;
  initiatorId: number;
  initiatorName: string;
  recipientId: number;
  recipientName: string;
  amount: number;
  platform?: PaymentPlatform;
}

export interface RecordGiftRequest {
  amount: number;
  recipientId?: number;
  middlemanId?: number;
  completingGiftId?: number;
  paymentPlatformId: number;
}

export interface GiftRecordItem {
  amount: number;
  paymentPlatformId: number;
  recipientId: number;
  middlemanId?: number;
  isCustom: boolean;
  entryType?: ReceptionEntryType | CustomGiftCategory;
  seasonCycleId?: number;
  thresholdId?: number;
}

export interface PlatformAccount {
  platformId: number;
  name: string;
  handle: string;
}

export interface MiddlemanOption {
  userId: number;
  username: string;
  commonPlatformIds: number[];
  platformAccounts: PlatformAccount[];
}

export interface ReceptionOrderEntry {
  userId: number;
  username: string;
  amountNeeded: number;
  entryType: ReceptionEntryType;
  thresholdId?: number;
  /** Calendar year for survival-threshold entries. */
  year?: number | null;
  /** Calendar month 1–12 for survival-threshold entries. */
  month?: number | null;
  cycleUserId?: number;
  seasonCycleId?: number;
  middlemanOptions: MiddlemanOption[];
  defaultMiddlemanId?: number;
  noSuitableMiddleman: boolean;
  giverPlatformIds: number[];
  recipientPlatformIds: number[];
  commonPlatformIds: number[];
  recipientPreferredPlatformName?: string;
  recipientPreferredPlatformHandle?: string;
  recipientPlatformAccounts: PlatformAccount[];
  hasUnverifiedPending?: boolean;
  pendingUnverifiedAmount?: number;
  isUnlimitedNeed?: boolean;
  isEmergencyCycle?: boolean;
  isPaybackCycle?: boolean;
  crewId?: number;
  crewName?: string;
}

export interface ReceptionOrderEditorMember {
  userId: number;
  username: string;
  hasPrimaryCycle: boolean;
}

export interface ReceptionOrderEditorThreshold {
  id?: number | null;
  userId: number;
  username: string;
  amountNeeded: number;
  amountRemaining: number;
  receptionOrder: number;
  /** Calendar year this threshold is tied to. */
  year?: number | null;
  /** Calendar month 1–12 this threshold is tied to. */
  month?: number | null;
  /** Client-only MM/YYYY draft while editing. */
  monthLabel?: string;
  /** Client-only key for *ngFor stability on new rows. */
  clientKey?: string;
  /** Draft text while typing an order (committed on blur). */
  orderDraft?: string;
}

export interface ReceptionOrderEditorCycle {
  id?: number | null;
  userId: number;
  username: string;
  amount: number;
  amountRemaining: number;
  isActive: boolean;
  isFrozen: boolean;
  receptionOrder: number;
  cycleCompleted: boolean;
  isEmergencyCycle?: boolean;
  isPaybackCycle?: boolean;
  isPrimary?: boolean;
  canRemove?: boolean;
  clientKey?: string;
  /** Draft text while typing an order (committed on blur). */
  orderDraft?: string;
}

export interface ReceptionOrderEditorResponse {
  success: boolean;
  message: string;
  seasonStarted: boolean;
  seasonStartDate?: string | null;
  members: ReceptionOrderEditorMember[];
  thresholds: ReceptionOrderEditorThreshold[];
  cycles: ReceptionOrderEditorCycle[];
}

export interface SaveReceptionOrderEditorRequest {
  thresholds: ReceptionOrderEditorThreshold[];
  removedThresholdIds: number[];
  cycles: ReceptionOrderEditorCycle[];
  removedCycleIds: number[];
}

export interface SaveReceptionOrderEditorResponse {
  success: boolean;
  message: string;
  editor?: ReceptionOrderEditorResponse | null;
}

export interface SeasonStatus {
  seasonStarted: boolean;
  userInSeason: boolean;
  userSeasonReady: boolean;
  readyCount: number;
  canStartSeason: boolean;
  hasPendingStartSeasonProposal?: boolean;
  pendingStartSeasonProposalId?: number | null;
  estimatedMonthlyContribution?: number;
}

export interface ProposeStartSeasonResult {
  success: boolean;
  message: string;
  proposalId: number;
}

export interface SeasonSetupSaveResult {
  success: boolean;
  message: string;
  status?: SeasonStatus;
}

export interface SeasonReadyResult {
  success: boolean;
  message: string;
  seasonStarted: boolean;
  status?: SeasonStatus;
}

export interface GiftLogResponse {
  success: boolean;
  message: string;
  items: GiftLogEntry[];
  hasMore: boolean;
}

export interface GiftLogPage {
  items: GiftLogEntry[];
  hasMore: boolean;
}

export interface GiftLogQueryOptions {
  limit?: number;
  beforeCreatedAt?: string;
  beforeId?: number;
}

export interface GiftOperationResponse {
  success: boolean;
  message: string;
  entry?: GiftLogEntry;
}

export interface NextAidInfo {
  recipientName: string;
  amount: number;
  isCurrentUserRecipient?: boolean;
  /** True when the next-aid recipient is in the viewer's crew. */
  isSameCrew?: boolean;
  recipientUserId?: number;
  recipientCrewId?: number;
  platformDisplayKind?: 'none' | 'preferred' | 'common' | 'middlemanNeeded' | 'intermediaryNeeded' | 'unavailable';
  platformName?: string;
  platformHandle?: string;
  hasUnverifiedPending?: boolean;
  isUnlimitedNeed?: boolean;
  monsterName?: string | null;
  monsterMinimumMonthlyPayment?: number | null;
  monsterAmountNeeded?: number | null;
  monsterAmountRemaining?: number | null;
}

export interface GiftHistoryRecipientSummary {
  recipientUserId: number;
  recipientUsername: string;
  totalAmount: number;
  giftCount: number;
  lastGiftAt: string;
}

export interface GiftHistoryRecipientListResponse {
  success: boolean;
  message: string;
  items: GiftHistoryRecipientSummary[];
}

export interface GiftHistoryEntry {
  id: number;
  amount: number;
  timestamp: string;
  giftType: string;
  platform: string;
  middlemanUsername?: string | null;
  statusLabel: string;
  libraryItemTitle?: string | null;
}

export interface GiftHistoryDetailResponse {
  success: boolean;
  message: string;
  recipientUserId: number;
  recipientUsername: string;
  totalAmount: number;
  items: GiftHistoryEntry[];
}
