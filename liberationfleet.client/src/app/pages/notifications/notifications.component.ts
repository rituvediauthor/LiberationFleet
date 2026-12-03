import { Component, OnDestroy, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router } from '@angular/router';
import { firstValueFrom, Subscription } from 'rxjs';
import { NavLayoutComponent } from '../../components/nav-layout/nav-layout.component';
import { ToastService } from '../../components/toast/toast.component';
import { NotificationService } from '../../services/notification.service';
import { NotificationHubService } from '../../services/notification-hub.service';
import { NotificationTargetService } from '../../services/notification-target.service';
import {
  NOTIFICATION_FILTER_OPTIONS,
  NotificationFilterCategory,
  NotificationItem
} from '../../models/notification.model';
import { CrewService } from '../../services/crew.service';
import { UserAvatarComponent } from '../../components/user-avatar/user-avatar.component';
import { NotificationCategoryMapperMatches } from '../../utils/notification-filter.util';
import {
  CREW_JOIN_SWITCH_OFFER_STAYED,
  CREW_JOIN_SWITCH_OFFER_SWITCHED,
  isCrewJoinRequestApprovedNotification,
  isPendingCrewJoinSwitchOffer
} from '../../utils/crew-join-approval.util';
import {
  shouldOmitNotificationActor,
  shouldShowNotificationAvatar
} from '../../utils/notification-actor-privacy.util';

@Component({
  selector: 'app-notifications',
  standalone: true,
  imports: [CommonModule, NavLayoutComponent, UserAvatarComponent],
  templateUrl: './notifications.component.html',
  styleUrl: './notifications.component.css'
})
export class NotificationsComponent implements OnInit, OnDestroy {
  items: NotificationItem[] = [];
  loading = true;
  errorMessage = '';
  selectedFilter: NotificationFilterCategory = 'All';
  readonly filterOptions = NOTIFICATION_FILTER_OPTIONS;
  crewId = 0;
  private respondingProposalIds = new Set<number>();

  private notificationService = inject(NotificationService);
  private notificationHub = inject(NotificationHubService);
  private notificationTargetService = inject(NotificationTargetService);
  private crewService = inject(CrewService);
  private toastService = inject(ToastService);
  private router = inject(Router);
  private subscription = new Subscription();

  ngOnInit() {
    this.crewService.getMembership().subscribe({
      next: membership => {
        this.crewId = membership.crewId ?? 0;
      }
    });
    this.loadNotifications();
    this.subscription.add(
      this.notificationHub.notificationReceived$.subscribe(notification => {
        this.onNotificationReceived(notification);
      })
    );
    this.subscription.add(
      this.notificationHub.connectionRestored$.subscribe(() => {
        this.loadNotifications();
      })
    );
  }

  ngOnDestroy() {
    this.subscription.unsubscribe();
  }

  /** Person-driven notifications get a left avatar; system kinds (season/cycle/etc.) do not. */
  showActorAvatar(item: NotificationItem): boolean {
    return shouldShowNotificationAvatar(item);
  }

  /** Hide the decrypted picture for anonymous proposal/chat actors (default glyph instead). */
  isAnonymousActor(item: NotificationItem): boolean {
    return shouldOmitNotificationActor(item);
  }

  isPendingSwitchOffer(item: NotificationItem): boolean {
    return isPendingCrewJoinSwitchOffer(item);
  }

  isRespondingToSwitchOffer(item: NotificationItem): boolean {
    return !!item.relatedEntityId && this.respondingProposalIds.has(item.relatedEntityId);
  }

  onFilterChange(value: string) {
    this.selectedFilter = value as NotificationFilterCategory;
    this.loadNotifications();
  }

  async openNotification(item: NotificationItem) {
    if (this.isPendingSwitchOffer(item)) {
      return;
    }

    const available = item.isTargetAvailable ?? await firstValueFrom(
      this.notificationTargetService.isTargetAvailable(item.actionUrl)
    );
    item.isTargetAvailable = available;

    if (!available) {
      // Deleted/missing targets unlock action-required rows so they can be cleared.
      if (!item.isRead) {
        this.notificationService.markRead(item.id).subscribe({
          next: result => {
            if (result.success) {
              item.requiresAction = false;
              item.isRead = true;
            }
          }
        });
      }
      this.toastService.show('Content not available', 'info');
      return;
    }

    if (!item.isRead && !item.requiresAction) {
      this.notificationService.markRead(item.id).subscribe();
      item.isRead = true;
    }

    // Join approvals land on /app/crew; force a membership refetch so the crew
    // dashboard appears instead of the cached no-crew welcome screen.
    if (isCrewJoinRequestApprovedNotification(item)) {
      this.crewService.clearMembershipCache();
    }

    const url = this.buildNavigationUrl(item);
    void this.router.navigateByUrl(url);
  }

  respondToSwitchOffer(item: NotificationItem, switchCrews: boolean, event: Event) {
    event.stopPropagation();
    const proposalId = item.relatedEntityId;
    if (!proposalId || this.respondingProposalIds.has(proposalId)) {
      return;
    }

    this.respondingProposalIds.add(proposalId);
    this.crewService.respondToJoinSwitchOffer(proposalId, switchCrews).subscribe({
      next: result => {
        this.respondingProposalIds.delete(proposalId);
        if (!result.success) {
          this.toastService.show(result.message || 'Could not update your choice.', 'error');
          return;
        }

        item.secondaryEntityId = switchCrews
          ? CREW_JOIN_SWITCH_OFFER_SWITCHED
          : CREW_JOIN_SWITCH_OFFER_STAYED;
        item.requiresAction = false;
        item.isRead = true;
        item.body = result.message || item.body;
        this.toastService.show(result.message || (switchCrews ? 'Switched crews.' : 'Staying in your crew.'), 'success');

        if (switchCrews) {
          void this.router.navigateByUrl('/app/crew');
        }
      },
      error: () => {
        this.respondingProposalIds.delete(proposalId);
        this.toastService.show('Could not update your choice.', 'error');
      }
    });
  }

  markAllRead() {
    this.notificationService.markAllRead().subscribe({
      next: () => {
        // Server clears stale action-required rows (deleted content); refresh list.
        this.loadNotifications();
      }
    });
  }

  goToPreferences() {
    void this.router.navigate(['/app/profile/preferences/notifications']);
  }

  formatWhen(value: string): string {
    return new Date(value).toLocaleString();
  }

  private onNotificationReceived(notification: NotificationItem) {
    if (!NotificationCategoryMapperMatches(notification.kind, this.selectedFilter, notification.actionUrl)) {
      return;
    }

    if (this.items.some(item => item.id === notification.id)) {
      return;
    }

    this.items = [notification, ...this.items];
    this.notificationTargetService.isTargetAvailable(notification.actionUrl).subscribe({
      next: available => {
        notification.isTargetAvailable = available;
      },
      error: () => {
        notification.isTargetAvailable = false;
      }
    });
  }

  private loadNotifications() {
    this.loading = true;
    this.errorMessage = '';
    this.notificationService.getNotifications(this.selectedFilter).subscribe({
      next: response => {
        this.items = response.success ? response.items ?? [] : [];
        if (!response.success) {
          this.errorMessage = response.message || 'Failed to load notifications';
        }
        this.loading = false;
        this.validateTargets();
      },
      error: () => {
        this.loading = false;
        this.errorMessage = 'Failed to load notifications';
      }
    });
  }

  private validateTargets() {
    for (const item of this.items) {
      if (this.isPendingSwitchOffer(item)) {
        item.isTargetAvailable = true;
        continue;
      }

      item.isTargetAvailable = null;
      this.notificationTargetService.isTargetAvailable(item.actionUrl).subscribe({
        next: available => {
          item.isTargetAvailable = available;
        },
        error: () => {
          item.isTargetAvailable = false;
        }
      });
    }
  }

  private buildNavigationUrl(item: NotificationItem): string {
    // Preserve full ActionUrl (highlightId / messageId / commentId) for deep-link scroll+highlight.
    return item.actionUrl;
  }
}
