import { Component, Input, OnDestroy, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router, RouterLink } from '@angular/router';
import { Subscription } from 'rxjs';
import { ContentBadgeComponent } from '../content-badge/content-badge.component';
import { NotificationService } from '../../services/notification.service';
import {
  LibraryLotScope,
  LibraryLotTab,
  libraryLotHomePath
} from '../../pages/library/library-lot.util';

@Component({
  selector: 'app-library-lot-tabs',
  standalone: true,
  imports: [CommonModule, RouterLink, ContentBadgeComponent],
  templateUrl: './library-lot-tabs.component.html',
  styleUrl: './library-lot-tabs.component.css'
})
export class LibraryLotTabsComponent implements OnInit, OnDestroy {
  @Input() scope: LibraryLotScope = 'crew';
  @Input() activeTab: LibraryLotTab = 'library';

  resourceCounts: Record<string, number> = {};

  private router = inject(Router);
  private notificationService = inject(NotificationService);
  private subscription?: Subscription;

  readonly tabs: Array<{ id: LibraryLotTab; label: string; icon: string; badgeKeys: string[] }> = [
    { id: 'requests', label: 'Requests', icon: 'fa-hand-holding-heart', badgeKeys: ['library-section:requests', 'library-section:requests-mine'] },
    { id: 'library', label: 'Library', icon: 'fa-boxes-stacked', badgeKeys: [] },
    { id: 'quests', label: 'Quests', icon: 'fa-clipboard-list', badgeKeys: ['library-section:tasks'] },
    { id: 'garage', label: 'Garage', icon: 'fa-warehouse', badgeKeys: ['library-section:mine'] }
  ];

  ngOnInit() {
    this.notificationService.refreshBadges();
    this.subscription = this.notificationService.resourceCounts$.subscribe(counts => {
      this.resourceCounts = counts;
    });
  }

  ngOnDestroy() {
    this.subscription?.unsubscribe();
  }

  tabLink(tab: LibraryLotTab): string {
    return libraryLotHomePath(this.scope, tab);
  }

  tabBadge(tab: { badgeKeys: string[] }): number {
    return tab.badgeKeys.reduce((sum, key) => sum + (this.resourceCounts[key] ?? 0), 0);
  }

  isActive(tab: LibraryLotTab): boolean {
    return this.activeTab === tab;
  }

  onTabClick(event: Event, tab: LibraryLotTab) {
    if (this.isActive(tab)) {
      event.preventDefault();
      return;
    }
    void this.router.navigateByUrl(this.tabLink(tab));
  }
}
