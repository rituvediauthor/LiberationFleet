import {
  CUSTOM_PLATFORM_OPTION_ID,
  PaymentPlatformAccount,
  UpdateProfileRequest,
  UserProfile
} from '../models/profile.model';
import { PaymentPlatformOption } from '../models/gift.model';
import { normalizeIdentityGroups } from './identity-groups.util';

export function serializePaymentPlatformsForSave(
  platforms: PaymentPlatformAccount[],
  platformOptions: PaymentPlatformOption[] = []
): PaymentPlatformAccount[] {
  return platforms
    .filter(p => {
      const name = resolvePlatformName(p, platformOptions);
      return !!p.handle.trim() && (!!name || p.platformId > 0);
    })
    .map(p => {
      const platformName = resolvePlatformName(p, platformOptions);
      const knownInCrew = p.platformId > 0
        && platformOptions.some(option => option.id === p.platformId);
      return {
        id: p.id > 0 ? p.id : 0,
        platformId: knownInCrew ? p.platformId : 0,
        customPlatformName: knownInCrew ? undefined : platformName,
        platform: platformName,
        handle: p.handle.trim(),
        isPreferred: !!p.isPreferred
      };
    });
}

export function resolvePlatformName(
  platform: PaymentPlatformAccount,
  platformOptions: PaymentPlatformOption[] = []
): string {
  if (platform.platformId === CUSTOM_PLATFORM_OPTION_ID) {
    return platform.customPlatformName?.trim() ?? '';
  }
  const optionName = platformOptions.find(option => option.id === platform.platformId)?.name;
  if (optionName?.trim()) {
    return optionName.trim();
  }
  if (typeof platform.platform === 'string') {
    return platform.platform.trim();
  }
  return platform.customPlatformName?.trim() ?? '';
}

export function getPaymentPlatformValidationError(
  platforms: PaymentPlatformAccount[],
  crewId: number
): string | null {
  if (crewId <= 0) {
    return null;
  }

  const hasPartial = platforms.some(p => {
    const hasHandle = !!p.handle.trim();
    const hasPlatform = p.platformId > 0 || !!p.customPlatformName?.trim();
    return hasPlatform !== hasHandle;
  });

  if (hasPartial) {
    return 'Each payment platform needs both a platform and a handle.';
  }

  const hasInvalidCustom = platforms.some(
    p => p.platformId === CUSTOM_PLATFORM_OPTION_ID && p.handle.trim() && !p.customPlatformName?.trim()
  );
  if (hasInvalidCustom) {
    return 'Custom platforms need a platform name.';
  }

  return null;
}

/** Build a full UpdateProfileRequest from loaded profile + section overrides. */
export function buildUpdateProfileRequest(
  profile: UserProfile,
  overrides: Partial<UpdateProfileRequest> = {},
  platformOptions: PaymentPlatformOption[] = []
): UpdateProfileRequest {
  return {
    username: overrides.username ?? profile.username,
    email: overrides.email ?? profile.email,
    avatarResourceId: overrides.avatarResourceId !== undefined
      ? overrides.avatarResourceId
      : (profile.avatarResourceId ?? null),
    inNeedOfAid: overrides.inNeedOfAid ?? profile.inNeedOfAid,
    emergencyLevel: overrides.emergencyLevel ?? profile.emergencyLevel,
    peopleRepresentedCount: overrides.peopleRepresentedCount ?? profile.peopleRepresentedCount ?? 1,
    disabilityLevel: overrides.disabilityLevel ?? profile.disabilityLevel ?? 0,
    identityGroups: overrides.identityGroups
      ?? normalizeIdentityGroups(profile.identityGroups),
    needsSurvivalAid: overrides.needsSurvivalAid ?? profile.needsSurvivalAid,
    votesInCrewProposals: overrides.votesInCrewProposals ?? profile.votesInCrewProposals ?? true,
    encryptedLocation: overrides.encryptedLocation,
    clearLocation: overrides.clearLocation,
    paymentPlatforms: overrides.paymentPlatforms
      ?? serializePaymentPlatformsForSave(profile.paymentPlatforms ?? [], platformOptions)
  };
}

export function extractProfileErrorMessage(
  error: { error?: { message?: string; errors?: Record<string, string[]> } }
): string {
  const validationErrors = error.error?.errors;
  if (validationErrors) {
    if (validationErrors['command']?.[0]) {
      return 'Invalid profile data sent to the server. Check payment platforms and try again.';
    }

    const firstError = Object.values(validationErrors).flat()[0];
    if (firstError) {
      return firstError;
    }
  }

  return error.error?.message || 'Failed to save profile';
}
