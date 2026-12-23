import { Injectable, Injector, inject } from '@angular/core';
import { ForumListPrefetchService } from './forum-list-prefetch.service';
import { CrewDashboardPreviewService } from './crew-dashboard-preview.service';
import { FleetDashboardPreviewService } from './fleet-dashboard-preview.service';

/**
 * Drops client-side content caches that may still hold a blocked (or newly unblocked)
 * author's posts, so the next screen reloads from the server-filtered API.
 */
@Injectable({
  providedIn: 'root'
})
export class BlockCacheInvalidationService {
  // Resolved lazily: the preview services depend on services that depend back on block APIs.
  private injector = inject(Injector);

  invalidate(): void {
    this.injector.get(ForumListPrefetchService).invalidate();
    this.injector.get(CrewDashboardPreviewService).clearSessionCache();
    this.injector.get(FleetDashboardPreviewService).clearSessionCache();
  }
}
