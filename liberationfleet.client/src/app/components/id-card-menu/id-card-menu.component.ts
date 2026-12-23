import { Component, EventEmitter, Input, Output } from '@angular/core';
import { CommonModule } from '@angular/common';
import { OutsideMenuCloseDirective } from '../../directives/outside-menu-close.directive';

/** Kebab beside an ID card picture offering Report and (when someone can be held responsible) Block user. */
@Component({
  selector: 'app-id-card-menu',
  standalone: true,
  imports: [CommonModule, OutsideMenuCloseDirective],
  template: `
    <div class="menu-wrap" appOutsideMenuClose (appOutsideMenuClose)="open = false">
      <button
        type="button"
        class="icon-btn"
        [attr.aria-label]="label"
        [attr.aria-expanded]="open"
        aria-haspopup="menu"
        (click)="toggle($event)">
        <i class="fa-solid fa-ellipsis-vertical" aria-hidden="true"></i>
      </button>
      <div
        class="dropdown-menu"
        role="menu"
        *ngIf="open"
        (click)="$event.stopPropagation()"
        (keydown.escape)="open = false">
        <button type="button" role="menuitem" (click)="choose('report')">Report</button>
        <button type="button" role="menuitem" *ngIf="showBlock" (click)="choose('block')">Block user</button>
      </div>
    </div>
  `
})
export class IdCardMenuComponent {
  @Input() label = 'Options';
  @Input() showBlock = true;

  @Output() report = new EventEmitter<void>();
  @Output() block = new EventEmitter<void>();

  open = false;

  toggle(event: Event): void {
    event.stopPropagation();
    this.open = !this.open;
  }

  choose(action: 'report' | 'block'): void {
    this.open = false;
    if (action === 'report') {
      this.report.emit();
    } else {
      this.block.emit();
    }
  }
}
