import { Fleet, UpdateFleetRequest } from '../models/fleet.model';

/** Build a full UpdateFleetRequest from loaded fleet + section overrides. */
export function buildUpdateFleetRequest(
  fleet: Fleet,
  overrides: Partial<UpdateFleetRequest> = {}
): UpdateFleetRequest {
  const scope = overrides.scope ?? (fleet.scope as UpdateFleetRequest['scope']);
  const isLocal = scope === 'Local';
  const countryCode = overrides.countryCode !== undefined
    ? overrides.countryCode
    : (fleet.countryCode ?? null);
  const allowedZipCodes = overrides.allowedZipCodes !== undefined
    ? overrides.allowedZipCodes
    : [...(fleet.allowedZipCodes ?? [])];

  return {
    name: overrides.name ?? fleet.name,
    privacy: overrides.privacy ?? (fleet.privacy as UpdateFleetRequest['privacy']),
    scope,
    countryCode: isLocal ? countryCode : null,
    allowedZipCodes: isLocal ? allowedZipCodes : [],
    requireApprovalForEdits: overrides.requireApprovalForEdits ?? fleet.requireApprovalForEdits ?? true,
    duoVoteTimeoutMode: overrides.duoVoteTimeoutMode ?? fleet.duoVoteTimeoutMode ?? 'AutoReject',
    autoResolveOverTime: overrides.autoResolveOverTime ?? fleet.autoResolveOverTime ?? true,
    baseAutoResolveHours: overrides.baseAutoResolveHours ?? fleet.baseAutoResolveHours ?? 24,
    changeAutoResolveTimerOnFirstReject:
      overrides.changeAutoResolveTimerOnFirstReject ?? fleet.changeAutoResolveTimerOnFirstReject ?? true,
    autoResolveHoursAfterFirstReject:
      overrides.autoResolveHoursAfterFirstReject ?? fleet.autoResolveHoursAfterFirstReject ?? 168,
    libraryOfThingsEnabled: overrides.libraryOfThingsEnabled ?? fleet.libraryOfThingsEnabled ?? true,
    allowCrewmateFileAttachments:
      overrides.allowCrewmateFileAttachments ?? fleet.allowCrewmateFileAttachments ?? false,
    minimumCrewmateTenureDaysForAttachments:
      overrides.minimumCrewmateTenureDaysForAttachments ?? fleet.minimumCrewmateTenureDaysForAttachments ?? 0,
    minimumContributionForAttachments:
      overrides.minimumContributionForAttachments ?? fleet.minimumContributionForAttachments ?? 0,
    minimumCrewmateTenureDaysForProposals:
      overrides.minimumCrewmateTenureDaysForProposals ?? fleet.minimumCrewmateTenureDaysForProposals ?? 0,
    minimumContributionForProposals:
      overrides.minimumContributionForProposals ?? fleet.minimumContributionForProposals ?? 0,
    imageResourceId: overrides.imageResourceId !== undefined
      ? overrides.imageResourceId
      : (fleet.imageResourceId ?? null)
  };
}
