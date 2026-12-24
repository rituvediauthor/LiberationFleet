import { Browser } from '@capacitor/browser';
import { Capacitor } from '@capacitor/core';

export interface LinkTextSegment {
  type: 'text' | 'link';
  value: string;
  /** Absolute http(s) URL; only set for links. */
  href?: string;
}

// Only http(s) and bare www. hosts become links — never javascript:, data:, etc.
const URL_REGEX = /\b(?:https?:\/\/|www\.)[^\s<>"'`]+/gi;
const TRAILING_PUNCTUATION = /[.,!?;:'"*_~]+$/;

/** Split text into plain and link segments, trimming sentence punctuation off the end of URLs. */
export function parseLinkSegments(text: string): LinkTextSegment[] {
  if (!text) {
    return [];
  }

  const segments: LinkTextSegment[] = [];
  const regex = new RegExp(URL_REGEX.source, 'gi');
  let lastIndex = 0;
  let match: RegExpExecArray | null;

  while ((match = regex.exec(text)) !== null) {
    const url = trimUrl(match[0]);
    const href = toHref(url);
    if (!href) {
      continue;
    }

    if (match.index > lastIndex) {
      segments.push({ type: 'text', value: text.slice(lastIndex, match.index) });
    }
    segments.push({ type: 'link', value: url, href });
    lastIndex = match.index + url.length;
    regex.lastIndex = lastIndex;
  }

  if (lastIndex < text.length) {
    segments.push({ type: 'text', value: text.slice(lastIndex) });
  }
  return segments;
}

function trimUrl(raw: string): string {
  let url = raw;
  for (;;) {
    const before = url;
    url = url.replace(TRAILING_PUNCTUATION, '');
    // Drop a closing bracket only when it has no opener inside the URL, e.g. "(see https://x.org)".
    for (const [open, close] of [['(', ')'], ['[', ']'], ['{', '}']] as const) {
      if (url.endsWith(close) && count(url, open) < count(url, close)) {
        url = url.slice(0, -1);
      }
    }
    if (url === before) {
      return url;
    }
  }
}

function count(value: string, char: string): number {
  return value.split(char).length - 1;
}

function toHref(url: string): string | null {
  const candidate = /^www\./i.test(url) ? `https://${url}` : url;
  try {
    const parsed = new URL(candidate);
    if ((parsed.protocol !== 'http:' && parsed.protocol !== 'https:') || !parsed.hostname.includes('.')) {
      return null;
    }
    return parsed.href;
  } catch {
    return null;
  }
}

/** Open a link outside the app: system browser on native, a new tab on the web. */
export async function openExternalUrl(url: string): Promise<void> {
  if (!url) {
    return;
  }

  if (Capacitor.isNativePlatform() && Capacitor.isPluginAvailable('Browser')) {
    try {
      await Browser.open({ url });
      return;
    } catch {
      // Fall back to window.open below.
    }
  }

  window.open(url, '_blank', 'noopener,noreferrer');
}
