export type CrewPrivacy = 'Public' | 'Private' | 'InviteOnly' | 'FleetMembersOnly';
export type CrewScope = 'Local' | 'Online';
export type CycleCapMode = 'CapacityBased' | 'Fixed';

export interface Crew {
  id: number;
  name: string;
  maxSize: number;
  memberCount: number;
  privacy: CrewPrivacy;
  scope: CrewScope;
  countryCode?: string | null;
  allowedZipCodes?: string[];
  joinCode: string;
  allowSurvivalThresholds?: boolean;
  survivalThresholdContributionPercent?: number;
  survivalThresholdRecipientCount?: number;
  allowCrossCrewGiving?: boolean;
  requireApprovalForEdits?: boolean;
  duoVoteTimeoutMode?: string;
  autoResolveOverTime?: boolean;
  baseAutoResolveHours?: number;
  changeAutoResolveTimerOnFirstReject?: boolean;
  autoResolveHoursAfterFirstReject?: number;
  inNeedDefaultThreshold?: number;
  financialMembershipContributionFloor?: number;
  libraryOfThingsEnabled?: boolean;
  memberCycleCapMode?: CycleCapMode;
  memberCycleCapFixedAmount?: number;
  memberCycleCapMultiplier?: number;
  nonMemberCycleCapMode?: CycleCapMode;
  nonMemberCycleCapFixedAmount?: number;
  nonMemberCycleCapMultiplier?: number;
  /** True when a mutual-aid season is active; season*CycleCap values are frozen for that season. */
  seasonStarted?: boolean;
  seasonMemberCycleCap?: number;
  seasonNonMemberCycleCap?: number;
  monthlyGivingCapacity?: number;
  allowCrewmateFileAttachments?: boolean;
  minimumCrewmateTenureDaysForAttachments?: number;
  minimumContributionForAttachments?: number;
  minimumCrewmateTenureDaysForProposals?: number;
  minimumContributionForProposals?: number;
  imageResourceId?: string | null;
  imageSetByUserId?: number | null;
  libraryPriorityAverage?: number;
  libraryPriorityTierCounts?: number[];
  homeCrewLibraryPriorityTierCounts?: number[];
  givingSeasonContributions?: number;
  libraryOfThingsContributions?: number;
  totalContributions?: number;
  crossCrewGiving?: number;
  emergencyMemberCount?: number;
  emergencyLevelSum?: number;
  monsterCount?: number;
  captiveWealth?: number;
  vanquishedMonsterCount?: number;
  liberatedWealth?: number;
}

export interface CrewMembershipStatus {
  hasCrew: boolean;
  crewId?: number;
  crewName?: string;
  joinCode?: string;
  libraryOfThingsEnabled?: boolean;
  seasonStarted?: boolean;
  isInSeason?: boolean;
  isOrganizer?: boolean;
  imageResourceId?: string | null;
  canAttachFilesToCrewContent?: boolean;
  canCreateProposals?: boolean;
  canCreateFleetProposals?: boolean;
  canAttachFilesToFleetContent?: boolean;
  canModerateChat?: boolean;
  crewAttachmentBlockReason?: string | null;
  crewAttachmentMinTenureDays?: number;
  crewAttachmentMinContribution?: number;
  fleetAttachmentBlockReason?: string | null;
  fleetAttachmentMinTenureDays?: number;
  fleetAttachmentMinContribution?: number;
  canExportCrewData?: boolean;
  canManagePlaceholders?: boolean;
  canImpersonateGiftGiver?: boolean;
  canEditReceptionOrder?: boolean;
  crewTenureDays?: number;
  fleetTenureDays?: number;
  crewProposalDaysRemaining?: number;
  crewProposalContributionShortfall?: number;
  fleetProposalDaysRemaining?: number;
  fleetProposalContributionShortfall?: number;
  /** Cycle-completed gift awaiting optional thank-you comment from this user. */
  pendingCycleThankYouGiftId?: number | null;
}

export interface CreateCrewRequest {
  name: string;
  maxSize: number;
  privacy: CrewPrivacy;
  scope: CrewScope;
  countryCode?: string | null;
  allowedZipCodes?: string[];
}

export interface SearchCrewsRequest {
  scope: CrewScope;
  page: number;
  pageSize: number;
  countryCode?: string | null;
  zipCode?: string | null;
}

export interface CrewSearchResult {
  success: boolean;
  message: string;
  items: Crew[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface CrewOperationResult {
  success: boolean;
  message: string;
  crew?: Crew;
  proposalsSubmitted?: boolean;
  proposalsCreated?: number;
}

export interface UpdateCrewRequest {
  name: string;
  maxSize: number;
  privacy: CrewPrivacy;
  scope: CrewScope;
  countryCode?: string | null;
  allowedZipCodes?: string[];
  allowSurvivalThresholds: boolean;
  survivalThresholdContributionPercent: number;
  allowCrossCrewGiving: boolean;
  requireApprovalForEdits: boolean;
  duoVoteTimeoutMode: string;
  autoResolveOverTime: boolean;
  baseAutoResolveHours: number;
  changeAutoResolveTimerOnFirstReject: boolean;
  autoResolveHoursAfterFirstReject: number;
  inNeedDefaultThreshold: number;
  financialMembershipContributionFloor: number;
  libraryOfThingsEnabled: boolean;
  memberCycleCapMode: CycleCapMode;
  memberCycleCapFixedAmount: number;
  memberCycleCapMultiplier: number;
  nonMemberCycleCapMode: CycleCapMode;
  nonMemberCycleCapFixedAmount: number;
  nonMemberCycleCapMultiplier: number;
  allowCrewmateFileAttachments: boolean;
  minimumCrewmateTenureDaysForAttachments: number;
  minimumContributionForAttachments: number;
  minimumCrewmateTenureDaysForProposals: number;
  minimumContributionForProposals: number;
  imageResourceId?: string | null;
}

export interface PublicCrewRule {
  id: number;
  title: string;
  description: string;
}

export interface PublicCrewRulesResponse {
  success: boolean;
  message: string;
  crewId: number;
  crewName: string;
  items: PublicCrewRule[];
}

export interface SubmitJoinRequestBody {
  crewId?: number;
  joinCode?: string;
  invitationId?: number;
  acceptedRuleIds: number[];
}

export interface InviteCandidate {
  userId: number;
  username: string;
  isFriend: boolean;
}

export interface InviteCandidateListResponse {
  success: boolean;
  message: string;
  items: InviteCandidate[];
}

export interface CrewInvitation {
  id: number;
  crewId: number;
  crewName: string;
  inviterUserId: number;
  inviterUsername: string;
  status: string;
  createdAt: string;
}

export interface CrewInvitationListResponse {
  success: boolean;
  message: string;
  items: CrewInvitation[];
}

export interface CrewInvitationDetailResponse {
  success: boolean;
  message: string;
  invitation?: CrewInvitation | null;
}

export interface CrewInvitationOperationResponse {
  success: boolean;
  message: string;
  invitationId: number;
  crewId?: number | null;
}

export interface JoinRequestListItem {
  proposalId: number;
  crewId: number;
  crewName: string;
  status: string;
  approveCount: number;
  disapproveCount: number;
  approvalTimerEndsAt?: string | null;
  isKeyPrepared: boolean;
  createdAt: string;
}

export interface JoinRequestListResponse {
  success: boolean;
  message: string;
  items: JoinRequestListItem[];
}

export interface JoinRequestOperationResponse {
  success: boolean;
  message: string;
  proposalId?: number;
}
