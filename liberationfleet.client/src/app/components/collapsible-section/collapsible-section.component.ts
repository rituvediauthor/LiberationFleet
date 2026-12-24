import { Component, EventEmitter, Input, Output } from '@angular/core';


export type CollapsibleSectionVariant = 'default' | 'plain';

@Component({
    selector: 'app-collapsible-section',
    imports: [],
    templateUrl: './collapsible-section.component.html',
    styleUrl: './collapsible-section.component.css'
})
export class CollapsibleSectionComponent {
  @Input({ required: true }) title!: string;
  @Input() expanded = false;
  @Output() expandedChange = new EventEmitter<boolean>();
  /** `plain` = muted centered label (dashboards); default matches settings accordions. */
  @Input() variant: CollapsibleSectionVariant = 'default';

  toggle(): void {
    this.expanded = !this.expanded;
    this.expandedChange.emit(this.expanded);
  }
}
