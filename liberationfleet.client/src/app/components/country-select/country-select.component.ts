import {
  Component,
  ElementRef,
  EventEmitter,
  HostListener,
  Input,
  Output,
  ViewChild,
  inject
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { COUNTRY_OPTIONS, CountryOption } from '../../constants/countries';
import { isNativeApp } from '../../utils/app-platform.util';

@Component({
  selector: 'app-country-select',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './country-select.component.html',
  styleUrl: './country-select.component.css'
})
export class CountrySelectComponent {
  @Input() countryCode: string | null = null;
  @Input() label = 'Country';
  @Input() hint = '';
  @Input() required = false;
  @Input() showError = false;
  @Input() errorText = 'Select a country.';
  @Input() allowClear = true;
  @Output() countryCodeChange = new EventEmitter<string | null>();

  @ViewChild('searchInput') searchInput?: ElementRef<HTMLInputElement>;
  @ViewChild('panel') panel?: ElementRef<HTMLElement>;

  query = '';
  open = false;
  /** Touch/native: render as a bottom sheet so the keyboard cannot cover the list. */
  sheetLayout = false;

  readonly options = COUNTRY_OPTIONS;

  private readonly host = inject(ElementRef<HTMLElement>);
  private optionPointer: { code: string; x: number; y: number } | null = null;

  get selectedLabel(): string {
    if (!this.countryCode) {
      return '';
    }
    const match = this.options.find(o => o.code === this.countryCode);
    return match ? `${match.name} (${match.code})` : this.countryCode;
  }

  get filtered(): CountryOption[] {
    const q = this.query.trim().toLowerCase();
    if (!q) {
      return this.options;
    }
    return this.options.filter(
      o => o.name.toLowerCase().includes(q) || o.code.toLowerCase().includes(q)
    );
  }

  toggleOpen(): void {
    this.open = !this.open;
    if (this.open) {
      this.query = '';
      this.sheetLayout = this.prefersTouchUi();
      // Autofocus only on desktop. On touch/native it opens the soft keyboard and
      // covers the list before the user can scroll or tap a country.
      if (!this.sheetLayout) {
        this.focusSearch();
      }
    } else {
      this.sheetLayout = false;
    }
  }

  select(option: CountryOption): void {
    this.countryCodeChange.emit(option.code);
    this.open = false;
    this.sheetLayout = false;
    this.query = '';
    this.optionPointer = null;
  }

  clear(event: Event): void {
    event.stopPropagation();
    this.countryCodeChange.emit(null);
    this.open = false;
    this.sheetLayout = false;
    this.query = '';
  }

  onSearchFocus(): void {
    requestAnimationFrame(() => this.ensurePanelVisible());
  }

  onOptionPointerDown(event: PointerEvent, option: CountryOption): void {
    this.optionPointer = { code: option.code, x: event.clientX, y: event.clientY };
  }

  onOptionPointerUp(event: PointerEvent, option: CountryOption): void {
    const start = this.optionPointer;
    this.optionPointer = null;
    if (!start || start.code !== option.code) {
      return;
    }
    // Ignore scroll gestures that began on an option row.
    if (Math.hypot(event.clientX - start.x, event.clientY - start.y) > 12) {
      return;
    }
    event.preventDefault();
    this.select(option);
  }

  onTriggerKeydown(event: KeyboardEvent): void {
    if (event.key === 'Escape' && this.open) {
      event.preventDefault();
      this.open = false;
      this.sheetLayout = false;
      return;
    }

    if (event.key === 'Enter' || event.key === ' ') {
      event.preventDefault();
      this.toggleOpen();
    }
  }

  onSearchKeydown(event: KeyboardEvent): void {
    if (event.key === 'Escape') {
      event.preventDefault();
      this.open = false;
      this.sheetLayout = false;
      return;
    }

    if (event.key === 'Enter') {
      event.preventDefault();
      const matches = this.filtered;
      if (matches.length === 0) {
        return;
      }

      const q = this.query.trim().toLowerCase();
      const exact =
        matches.find(o => o.code.toLowerCase() === q) ??
        matches.find(o => o.name.toLowerCase() === q);
      if (exact) {
        this.select(exact);
        return;
      }
      if (matches.length === 1) {
        this.select(matches[0]);
        return;
      }

      // Soft-keyboard Done/Go: dismiss keyboard but keep the list open to tap.
      (event.target as HTMLInputElement | null)?.blur();
    }
  }

  /** Close when tapping outside; ignore soft-keyboard accessory chrome. */
  @HostListener('document:pointerdown', ['$event'])
  onDocumentPointerDown(event: PointerEvent): void {
    if (!this.open) {
      return;
    }
    const target = event.target;
    if (!(target instanceof Node)) {
      return;
    }
    if (this.host.nativeElement.contains(target)) {
      return;
    }
    if (target instanceof Element && target.closest('.form-keyboard-accessory')) {
      return;
    }
    this.open = false;
    this.sheetLayout = false;
    this.query = '';
  }

  private prefersTouchUi(): boolean {
    if (typeof window === 'undefined') {
      return false;
    }
    if (isNativeApp()) {
      return true;
    }
    return window.matchMedia('(hover: none) and (pointer: coarse)').matches;
  }

  private focusSearch(): void {
    setTimeout(() => this.searchInput?.nativeElement.focus(), 0);
  }

  private ensurePanelVisible(): void {
    const panel = this.panel?.nativeElement;
    if (!panel || this.sheetLayout) {
      return;
    }
    panel.scrollIntoView({ block: 'nearest', inline: 'nearest', behavior: 'smooth' });
  }
}
