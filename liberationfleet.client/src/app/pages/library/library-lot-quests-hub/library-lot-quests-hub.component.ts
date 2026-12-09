import { Component, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ActivatedRoute, Router } from '@angular/router';
import { NavigationService } from '../../../services/navigation.service';
import { PageLayoutComponent, ActionBarButton } from '../../../components/page-layout/page-layout.component';
import { CrewDashboardPreviewComponent } from '../../../components/crew-dashboard-preview/crew-dashboard-preview.component';
import { LibraryLotTabsComponent } from '../../../components/library-lot-tabs/library-lot-tabs.component';
import { LibraryLotPreviewService } from '../../../services/library-lot-preview.service';
import { CrewService } from '../../../services/crew.service';
import { FleetService } from '../../../services/fleet.service';
import {
  CrewDashboardPreviewOpenTarget,
  LibraryDashboardPreview
} from '../../../models/crew-dashboard-preview.model';
import {
  LibraryLotScope,
  libraryLotParentHome,
  resolveLibraryLotScope
} from '../library-lot.util';

@Component({
  selector: 'app-library-lot-quests-hub',
  standalone: true,
  imports: [CommonModule, PageLayoutComponent, CrewDashboardPreviewComponent, LibraryLotTabsComponent],
  templateUrl: './library-lot-quests-hub.component.html',
  styleUrl: '../library-hub/library-hub.component.css'
})
export class LibraryLotQuestsHubComponent implements OnInit {
  backButton!: ActionBarButton;
  scope: LibraryLotScope = 'crew';
  crewId = 0;
  fleetId: number | null = null;

  deadlinePreview: LibraryDashboardPreview | null = null;
  noDeadlinePreview: LibraryDashboardPreview | null = null;
  deadlineCount = 0;
  noDeadlineCount = 0;
  deadlineLoading = true;
  noDeadlineLoading = true;

  private router = inject(Router);
  private route = inject(ActivatedRoute);
  private navigation = inject(NavigationService);
  private lotPreview = inject(LibraryLotPreviewService);
  private crewService = inject(CrewService);
  private fleetService = inject(FleetService);

  ngOnInit() {
    this.scope = resolveLibraryLotScope(this.route.snapshot.data['lotScope'] ?? this.route.snapshot.data['scope']);
    this.backButton = this.navigation.createBackButton(libraryLotParentHome(this.scope));

    if (this.scope === 'fleet') {
      this.fleetService.getCurrent().subscribe({
        next: result => {
          this.fleetId = result.fleet?.id ?? null;
        }
      });
    }

    this.crewService.getMembership().subscribe({
      next: membership => {
        this.crewId = membership.crewId ?? 0;
        void this.loadPreviews();
      },
      error: () => {
        this.deadlineLoading = false;
        this.noDeadlineLoading = false;
      }
    });
  }

  formatCount(count: number): string {
    return count >= 100 ? '99+' : String(count);
  }

  openDeadline() {
    void this.router.navigate(['/app/crew/library-of-things/tasks'], {
      queryParams: { tab: 'deadline' }
    });
  }

  openNoDeadline() {
    void this.router.navigate(['/app/crew/library-of-things/tasks'], {
      queryParams: { tab: 'no-deadline' }
    });
  }

  createQuest() {
    void this.router.navigate(['/app/crew/library-of-things/tasks/create']);
  }

  openPreview(target: CrewDashboardPreviewOpenTarget) {
    if ('libraryKind' in target && target.libraryKind === 'quest') {
      void this.router.navigate(['/app/crew/library-of-things/tasks', target.task.taskId]);
    }
  }

  private async loadPreviews() {
    this.deadlineLoading = true;
    this.noDeadlineLoading = true;
    try {
      const [deadline, noDeadline] = await Promise.all([
        this.lotPreview.loadDeadlineQuestsPreview(this.crewId),
        this.lotPreview.loadNoDeadlineQuestsPreview(this.crewId)
      ]);
      this.deadlinePreview = deadline.preview;
      this.deadlineCount = deadline.count;
      this.noDeadlinePreview = noDeadline.preview;
      this.noDeadlineCount = noDeadline.count;
    } finally {
      this.deadlineLoading = false;
      this.noDeadlineLoading = false;
    }
  }
}
