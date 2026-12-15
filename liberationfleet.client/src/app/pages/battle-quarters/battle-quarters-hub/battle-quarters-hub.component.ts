import { Component, OnDestroy, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router } from '@angular/router';
import { Subscription } from 'rxjs';
import { NavigationService } from '../../../services/navigation.service';
import { PageLayoutComponent, ActionBarButton } from '../../../components/page-layout/page-layout.component';
import { ContentBadgeComponent } from '../../../components/content-badge/content-badge.component';
import { CrewDashboardPreviewComponent } from '../../../components/crew-dashboard-preview/crew-dashboard-preview.component';
import { NotificationService } from '../../../services/notification.service';
import {
  CrewNotificationAreaCounts,
  emptyAreaCounts
} from '../../../utils/notification-area.util';
import { CrewService } from '../../../services/crew.service';
import { GiftService } from '../../../services/gift.service';
import { BattleQuartersPreviewService } from '../../../services/battle-quarters-preview.service';
import {
  AidDashboardPreview,
  CrewDashboardPreviewOpenTarget,
  GiftDashboardPreview,
  MonsterDashboardPreview
} from '../../../models/crew-dashboard-preview.model';

@Component({
  selector: 'app-battle-quarters-hub',
  standalone: true,
  imports: [
    CommonModule,
    PageLayoutComponent,
    ContentBadgeComponent,
    CrewDashboardPreviewComponent
  ],
  templateUrl: './battle-quarters-hub.component.html',
  styleUrl: './battle-quarters-hub.component.css'
})
export class BattleQuartersHubComponent implements OnInit, OnDestroy {
  backButton!: ActionBarButton;
  crewId = 0;
  areaCounts: CrewNotificationAreaCounts = emptyAreaCounts();
  seasonStarted = false;

  giftPreview: GiftDashboardPreview | null = null;
  aidPreview: AidDashboardPreview | null = null;
  monsterPreview: MonsterDashboardPreview | null = null;
  giftLoading = true;
  aidLoading = true;
  monsterLoading = true;

  private router = inject(Router);
  private navigation = inject(NavigationService);
  private notificationService = inject(NotificationService);
  private crewService = inject(CrewService);
  private giftService = inject(GiftService);
  private previews = inject(BattleQuartersPreviewService);
  private subscription?: Subscription;

  ngOnInit() {
    this.backButton = this.navigation.createBackButton(['/app/crew']);
    this.notificationService.refreshBadges();
    this.subscription = this.notificationService.areaCounts$.subscribe(counts => {
      this.areaCounts = counts;
    });

    this.crewService.getMembership().subscribe({
      next: membership => {
        this.crewId = membership.crewId ?? 0;
        this.seasonStarted = !!membership.seasonStarted;
        void this.loadPreviews();
      },
      error: () => {
        this.giftLoading = false;
        this.aidLoading = false;
        this.monsterLoading = false;
      }
    });
  }

  ngOnDestroy() {
    this.subscription?.unsubscribe();
  }

  openGiftLog() {
    this.giftService.navigateToGiftLogEntry(this.router, this.seasonStarted);
  }

  openCrewSupport() {
    void this.router.navigate(['/app/crew/gift-log/record']);
  }

  openSeaMonsters() {
    void this.router.navigate(['/app/crew/battle-quarters/sea-monsters']);
  }

  openPreview(target: CrewDashboardPreviewOpenTarget) {
    if ('timestamp' in target && 'message' in target) {
      void this.router.navigate(['/app/crew/gift-log', target.id]);
      return;
    }
    if ('userId' in target && 'headline' in target && 'typeLabel' in target) {
      void this.router.navigate(['/app/crew/gift-log/record'], {
        queryParams: { scrollToUserId: target.userId }
      });
      return;
    }
    if ('amountRemaining' in target && 'amountNeeded' in target && 'name' in target) {
      void this.router.navigate(['/app/crew/battle-quarters/sea-monsters/combat', target.id]);
    }
  }

  private async loadPreviews() {
    if (!this.crewId) {
      this.giftLoading = false;
      this.aidLoading = false;
      this.monsterLoading = false;
      return;
    }

    this.giftLoading = true;
    this.aidLoading = true;
    this.monsterLoading = true;
    try {
      const [gift, aid, monster] = await Promise.all([
        this.previews.loadGiftPreview(this.crewId),
        this.previews.loadAidPreview(),
        this.previews.loadMonsterPreview()
      ]);
      this.giftPreview = gift;
      this.aidPreview = aid;
      this.monsterPreview = monster;
    } finally {
      this.giftLoading = false;
      this.aidLoading = false;
      this.monsterLoading = false;
    }
  }
}