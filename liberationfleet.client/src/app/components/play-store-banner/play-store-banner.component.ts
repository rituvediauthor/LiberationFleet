import { Component } from '@angular/core';
import { CommonModule } from '@angular/common';
import {
  isAndroidMobileBrowser,
  isAppleMobileBrowser
} from '../../utils/app-platform.util';

const DISMISS_KEY = 'lf-play-store-banner-dismissed';

export const GOOGLE_PLAY_STORE_URL =
  'https://play.google.com/store/apps/details?id=com.liberationfleet.app';

export const APPLE_APP_STORE_URL =
  'https://apps.apple.com/us/app/liberation-fleet/id6825420639';

type StoreBannerKind = 'android' | 'ios';

@Component({
  selector: 'app-play-store-banner',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './play-store-banner.component.html',
  styleUrl: './play-store-banner.component.css'
})
export class PlayStoreBannerComponent {
  visible = false;
  storeUrl = GOOGLE_PLAY_STORE_URL;
  storeIconClass = 'fa-brands fa-google-play';
  storeSubtitle = 'Get it on Google Play';
  ariaLabel = 'Download Liberation Fleet on Google Play';

  constructor() {
    const kind = this.detectStore();
    if (!kind) {
      this.visible = false;
      return;
    }

    this.applyStore(kind);
    this.visible = !this.isDismissed();
  }

  dismiss(event: Event): void {
    event.preventDefault();
    event.stopPropagation();
    this.visible = false;
    try {
      localStorage.setItem(DISMISS_KEY, '1');
    } catch {
      // Ignore storage failures — banner just hides for this session.
    }
  }

  private detectStore(): StoreBannerKind | null {
    if (isAndroidMobileBrowser()) {
      return 'android';
    }
    if (isAppleMobileBrowser()) {
      return 'ios';
    }
    return null;
  }

  private applyStore(kind: StoreBannerKind): void {
    if (kind === 'ios') {
      this.storeUrl = APPLE_APP_STORE_URL;
      this.storeIconClass = 'fa-brands fa-apple';
      this.storeSubtitle = 'Download on the App Store';
      this.ariaLabel = 'Download Liberation Fleet on the App Store';
      return;
    }

    this.storeUrl = GOOGLE_PLAY_STORE_URL;
    this.storeIconClass = 'fa-brands fa-google-play';
    this.storeSubtitle = 'Get it on Google Play';
    this.ariaLabel = 'Download Liberation Fleet on Google Play';
  }

  private isDismissed(): boolean {
    try {
      return localStorage.getItem(DISMISS_KEY) === '1';
    } catch {
      return false;
    }
  }
}
