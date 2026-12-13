import { Browser } from '@capacitor/browser';
import { Capacitor } from '@capacitor/core';

/** Public web donate page (website / Android; iOS CTAs stay hidden until Apple Pay unlock). */
export const WEB_DONATE_URL = 'https://liberationfleet.org/app/donate';

/**
 * Open a URL in the system browser (Safari / Chrome Custom Tabs).
 * Falls back if @capacitor/browser is missing from a native build that was not re-synced.
 */
export async function openDonationUrl(url: string): Promise<void> {
  if (!url) {
    return;
  }

  if (Capacitor.isNativePlatform()) {
    if (Capacitor.isPluginAvailable('Browser')) {
      try {
        await Browser.open({ url });
        return;
      } catch {
        // Fall through to WebView-safe fallbacks below.
      }
    }

    // Opens outside the WKWebView when the Browser plugin is not linked yet.
    const opened = window.open(url, '_blank', 'noopener,noreferrer');
    if (opened) {
      return;
    }

    const anchor = document.createElement('a');
    anchor.href = url;
    anchor.target = '_blank';
    anchor.rel = 'noopener noreferrer';
    document.body.appendChild(anchor);
    anchor.click();
    anchor.remove();

    // Last resort: navigate the WebView so the tap is never a no-op.
    window.setTimeout(() => {
      if (document.visibilityState === 'visible') {
        window.location.assign(url);
      }
    }, 400);
    return;
  }

  window.location.assign(url);
}
