import { Crew, UpdateCrewRequest } from '../models/crew.model';

/** Build a full UpdateCrewRequest from loaded crew + section overrides. */
export function buildUpdateCrewRequest(
  crew: Crew,
  overrides: Partial<UpdateCrewRequest> = {}
): UpdateCrewRequest {
  const scope = overrides.scope ?? (crew.scope as UpdateCrewRequest['scope']);
  const isLocal = scope === 'Local';
  const countryCode = overrides.countryCode !== undefined
    ? overrides.countryCode
    : (crew.countryCode ?? null);
  const allowedZipCodes = overrides.allowedZipCodes !== undefined
    ? overrides.allowedZipCodes
    : [...(crew.allowedZipCodes ?? [])];

  return {
    name: overrides.name ?? crew.name,
    maxSize: overrides.maxSize ?? crew.maxSize,
    privacy: overrides.privacy ?? (crew.privacy as UpdateCrewRequest['privacy']),
    scope,
    countryCode: isLocal ? countryCode : null,
    allowedZipCodes: isLocal ? allowedZipCodes : [],
    allowSurvivalThresholds: overrides.allowSurvivalThresholds ?? crew.allowSurvivalThresholds ?? true,
    survivalThresholdContributionPercent:
      overrides.survivalThresholdContributionPercent ?? crew.survivalThresholdContributionPercent ?? 50,
    allowCrossCrewGiving: overrides.allowCrossCrewGiving ?? crew.allowCrossCrewGiving ?? false,
    requireApprovalForEdits: overrides.requireApprovalForEdits ?? crew.requireApprovalForEdits ?? true,
    duoVoteTimeoutMode: overrides.duoVoteTimeoutMode ?? crew.duoVoteTimeoutMode ?? 'AutoReject',
    autoResolveOverTime: overrides.autoResolveOverTime ?? crew.autoResolveOverTime ?? true,
    baseAutoResolveHours: overrides.baseAutoResolveHours ?? crew.baseAutoResolveHours ?? 24,
    changeAutoResolveTimerOnFirstReject:
      overrides.changeAutoResolveTimerOnFirstReject ?? crew.changeAutoResolveTimerOnFirstReject ?? true,
    autoResolveHoursAfterFirstReject:
      overrides.autoResolveHoursAfterFirstReject ?? crew.autoResolveHoursAfterFirstReject ?? 168,
    inNeedDefaultThreshold: overrides.inNeedDefaultThreshold ?? crew.inNeedDefaultThreshold ?? 20,
    financialMembershipContributionFloor:
      overrides.financialMembershipContributionFloor ?? crew.financialMembershipContributionFloor ?? 0,
    libraryOfThingsEnabled: overrides.libraryOfThingsEnabled ?? crew.libraryOfThingsEnabled ?? true,
    memberCycleCapMode: overrides.memberCycleCapMode
      ?? (crew.memberCycleCapMode as UpdateCrewRequest['memberCycleCapMode'])
      ?? 'CapacityBased',
    memberCycleCapFixedAmount: overrides.memberCycleCapFixedAmount ?? crew.memberCycleCapFixedAmount ?? 0,
    memberCycleCapMultiplier: overrides.memberCycleCapMultiplier ?? crew.memberCycleCapMultiplier ?? 2,
    nonMemberCycleCapMode: overrides.nonMemberCycleCapMode
      ?? (crew.nonMemberCycleCapMode as UpdateCrewRequest['nonMemberCycleCapMode'])
      ?? 'CapacityBased',
    nonMemberCycleCapFixedAmount:
      overrides.nonMemberCycleCapFixedAmount ?? crew.nonMemberCycleCapFixedAmount ?? 0,
    nonMemberCycleCapMultiplier:
      overrides.nonMemberCycleCapMultiplier ?? crew.nonMemberCycleCapMultiplier ?? 0.5,
    allowCrewmateFileAttachments:
      overrides.allowCrewmateFileAttachments ?? crew.allowCrewmateFileAttachments ?? false,
    minimumCrewmateTenureDaysForAttachments:
      overrides.minimumCrewmateTenureDaysForAttachments ?? crew.minimumCrewmateTenureDaysForAttachments ?? 0,
    minimumContributionForAttachments:
      overrides.minimumContributionForAttachments ?? crew.minimumContributionForAttachments ?? 0,
    minimumCrewmateTenureDaysForProposals:
      overrides.minimumCrewmateTenureDaysForProposals ?? crew.minimumCrewmateTenureDaysForProposals ?? 0,
    minimumContributionForProposals:
      overrides.minimumContributionForProposals ?? crew.minimumContributionForProposals ?? 0,
    imageResourceId: overrides.imageResourceId !== undefined
      ? overrides.imageResourceId
      : (crew.imageResourceId ?? null)
  };
}
