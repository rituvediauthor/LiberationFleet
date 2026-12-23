import { Component, Input, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { LibraryUnitListItem } from '../../models/library.model';
import { LibraryFavoriteButtonComponent } from '../library-favorite-button/library-favorite-button.component';
import { AdultContentService } from '../../services/adult-content.service';

@Component({
  selector: 'app-library-item-card',
  standalone: true,
  imports: [CommonModule, LibraryFavoriteButtonComponent],
  templateUrl: './library-item-card.component.html',
  styleUrl: './library-item-card.component.css'
})
export class LibraryItemCardComponent {
  @Input({ required: true }) item!: LibraryUnitListItem;
  @Input() holderLabel = 'Holder';
  @Input() showFavorite = false;
  /** Dashboard / LoT carousel: strip list-card border, bevel, and surface fill. */
  @Input() variant: 'list' | 'preview' = 'list';

  private adultContentService = inject(AdultContentService);

  get blurThumbnail(): boolean {
    return this.adultContentService.shouldBlurThumbnail(this.item.isAdultContent);
  }

  get showAvailableNow(): boolean {
    return this.item.offeringKind === 'Durable'
      && this.item.availableNow === true
      && !this.item.isOutOfStock;
  }

  get showNextAvailable(): boolean {
    return this.item.offeringKind === 'Durable'
      && this.item.availableNow === false
      && !!this.item.nextAvailableDate;
  }

  get showUnitCount(): boolean {
    return this.item.offeringKind === 'Durable'
      && (this.item.offeringUnitCount ?? 0) > 1
      && this.item.availableNow !== true;
  }
}
