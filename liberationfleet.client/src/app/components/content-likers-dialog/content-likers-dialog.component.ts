import { Component, EventEmitter, Input, Output } from '@angular/core';

import { AccessibleDialogDirective } from '../../directives/accessible-dialog.directive';
import { AuthorIdentityComponent } from '../author-identity/author-identity.component';
import { ContentLiker } from '../../models/gift.model';

@Component({
    selector: 'app-content-likers-dialog',
    imports: [AccessibleDialogDirective, AuthorIdentityComponent],
    template: `
    @if (open) {
      <div
        class="likers-dialog-backdrop"
        (click)="onBackdropClick($event)">
        <div
          class="likers-dialog-card"
          role="dialog"
          aria-modal="true"
          [attr.aria-labelledby]="dialogTitleId"
          [appAccessibleDialog]="open"
          [appAccessibleDialogEscape]="onEscape">
          <h2 [id]="dialogTitleId">{{ title }}</h2>
          @if (loading) {
            <p class="state-text">Loading…</p>
          }
          @if (!loading && items.length === 0) {
            <p class="state-text">No likes yet.</p>
          }
          @if (!loading && items.length > 0) {
            <ul class="likers-list">
              @for (item of items; track item) {
                <li>
                  <app-author-identity
                    [userId]="item.userId"
                    [username]="item.username"
                    [avatarResourceId]="item.avatarResourceId"
                    [crewId]="crewId"
                    [fleetId]="fleetId"
                    [linkScope]="linkScope"
                    size="sm">
                  </app-author-identity>
                </li>
              }
            </ul>
          }
          <div class="actions">
            <button type="button" class="btn secondary" (click)="closeDialog()">Close</button>
          </div>
        </div>
      </div>
    }
    `,
    styles: [`
    .likers-dialog-backdrop {
      position: fixed;
      inset: 0;
      z-index: 1200;
      display: flex;
      align-items: center;
      justify-content: center;
      padding: 20px;
      background: rgba(0, 0, 0, 0.45);
    }

    .likers-dialog-card {
      width: min(100%, 360px);
      max-height: min(70vh, 480px);
      overflow: auto;
      padding: 20px;
      border-radius: 12px;
      background: var(--lf-color-bg-surface);
      box-shadow: var(--lf-shadow-modal, 0 12px 40px rgba(0, 0, 0, 0.2));
    }

    h2 {
      margin: 0 0 12px;
      font-size: 18px;
      color: var(--lf-color-text-body);
    }

    .state-text {
      margin: 0 0 12px;
      color: var(--lf-color-text-secondary);
      font-size: 14px;
    }

    .likers-list {
      list-style: none;
      margin: 0 0 16px;
      padding: 0;
      display: flex;
      flex-direction: column;
      gap: 10px;
    }

    .likers-list li {
      display: flex;
      align-items: center;
      gap: 10px;
    }

    .actions {
      display: flex;
      justify-content: flex-end;
    }

    .btn {
      border: none;
      border-radius: 8px;
      padding: 8px 14px;
      font-size: 14px;
      font-weight: 600;
      cursor: pointer;
    }

    .btn.secondary {
      background: var(--lf-color-bg-muted);
      color: var(--lf-color-text-body);
    }
  `]
})
export class ContentLikersDialogComponent {
  @Input() open = false;
  @Input() items: ContentLiker[] = [];
  @Input() loading = false;
  @Input() title = 'Liked by';
  @Input() crewId: number | null = null;
  @Input() fleetId: number | null = null;
  @Input() linkScope: 'crew' | 'fleet' | 'auto' = 'auto';

  @Output() close = new EventEmitter<void>();

  readonly dialogTitleId = 'content-likers-dialog-title';
  readonly onEscape = () => this.closeDialog();

  onBackdropClick(event: MouseEvent) {
    if ((event.target as HTMLElement).classList.contains('likers-dialog-backdrop')) {
      this.closeDialog();
    }
  }

  closeDialog() {
    this.close.emit();
  }
}
