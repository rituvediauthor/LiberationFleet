import { Router } from '@angular/router';
import { Observable } from 'rxjs';
import { Crew, CrewMembershipStatus, CrewOperationResult, UpdateCrewRequest } from '../../models/crew.model';
import { CrewService } from '../../services/crew.service';
import { ToastService } from '../../components/toast/toast.component';
import { EncryptedImageCacheService } from '../../services/encrypted-image-cache.service';

export function applyCrewSaveResult(options: {
  result: CrewOperationResult;
  crewService: CrewService;
  toastService: ToastService;
  images: EncryptedImageCacheService;
  router: Router;
  previousImageId: string | null;
  onCrew: (crew: Crew) => void;
  onDone: () => void;
}): void {
  const { result, crewService, toastService, images, router, previousImageId, onCrew, onDone } = options;

  if (result.success && result.proposalsSubmitted) {
    toastService.success(result.message);
    if (result.crew) {
      onCrew(result.crew);
    }
    onDone();
    void router.navigate(['/app/crew/proposals/list/pending']);
    return;
  }

  if (result.success && result.crew) {
    toastService.success(result.message);
    onCrew(result.crew);
    images.invalidate(previousImageId, 'ImageAsset');
    images.invalidate(result.crew.imageResourceId, 'ImageAsset');
    refreshCrewMembershipCache(crewService, result.crew);
    onDone();
    return;
  }

  toastService.error(result.message || 'Failed to save crew');
  onDone();
}

export function refreshCrewMembershipCache(
  crewService: CrewService,
  crew: {
    id: number;
    name: string;
    joinCode: string;
    libraryOfThingsEnabled?: boolean;
    imageResourceId?: string | null;
  }
): void {
  crewService.getMembership().subscribe({
    next: membership => {
      const next: CrewMembershipStatus = {
        ...membership,
        hasCrew: true,
        crewId: crew.id,
        crewName: crew.name,
        joinCode: crew.joinCode,
        libraryOfThingsEnabled: crew.libraryOfThingsEnabled ?? membership.libraryOfThingsEnabled,
        imageResourceId: crew.imageResourceId ?? null
      };
      crewService.setCachedMembership(next);
    },
    error: () => crewService.clearMembershipCache()
  });
}

export function saveCrewUpdate(
  crewService: CrewService,
  payload: UpdateCrewRequest
): Observable<CrewOperationResult> {
  return crewService.updateCrew(payload);
}
