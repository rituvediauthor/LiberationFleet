import { Router } from '@angular/router';
import { Observable } from 'rxjs';
import { Fleet, FleetOperationResult, FleetStatus, UpdateFleetRequest } from '../../../models/fleet.model';
import { FleetService } from '../../../services/fleet.service';
import { ToastService } from '../../../components/toast/toast.component';
import { EncryptedImageCacheService } from '../../../services/encrypted-image-cache.service';

export function applyFleetSaveResult(options: {
  result: FleetOperationResult;
  fleetService: FleetService;
  toastService: ToastService;
  images: EncryptedImageCacheService;
  router: Router;
  previousImageId: string | null;
  onFleet: (fleet: Fleet) => void;
  onDone: () => void;
}): void {
  const { result, fleetService, toastService, images, router, previousImageId, onFleet, onDone } = options;

  if (result.success && result.proposalsSubmitted) {
    toastService.success(result.message);
    if (result.fleet) {
      onFleet(result.fleet);
    }
    onDone();
    void router.navigate(['/app/fleet/proposals']);
    return;
  }

  if (result.success && result.fleet) {
    toastService.success(result.message);
    onFleet(result.fleet);
    images.invalidate(previousImageId, 'ImageAsset');
    images.invalidate(result.fleet.imageResourceId, 'ImageAsset');
    refreshFleetStatusCache(fleetService, result.fleet);
    onDone();
    return;
  }

  toastService.error(result.message || 'Failed to save fleet');
  onDone();
}

export function refreshFleetStatusCache(
  fleetService: FleetService,
  fleet: {
    id: number;
    name: string;
    joinCode: string;
    libraryOfThingsEnabled?: boolean;
    imageResourceId?: string | null;
  }
): void {
  fleetService.getStatus().subscribe({
    next: status => {
      const next: FleetStatus = {
        ...status,
        hasFleet: true,
        fleetId: fleet.id,
        fleetName: fleet.name,
        joinCode: fleet.joinCode,
        libraryOfThingsEnabled: fleet.libraryOfThingsEnabled ?? status.libraryOfThingsEnabled,
        imageResourceId: fleet.imageResourceId ?? null
      };
      fleetService.setCachedStatus(next);
    },
    error: () => fleetService.clearStatusCache()
  });
}

export function saveFleetUpdate(
  fleetService: FleetService,
  payload: UpdateFleetRequest
): Observable<FleetOperationResult> {
  return fleetService.updateCurrent(payload);
}
