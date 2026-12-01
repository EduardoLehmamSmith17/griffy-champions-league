import { useEffect } from 'react';

/**
 * Uses the league logo as the browser tab icon when the organizer uploaded one (falls back to the built-in icon).
 * Only hash-named images from the published data reach here, so the URL is never user-typed.
 */
export function useFavicon(url: string | null | undefined) {
  useEffect(() => {
    if (!url) return;
    const link = document.querySelector<HTMLLinkElement>('link[rel~="icon"]');
    if (!link) return;
    const previous = { href: link.href, type: link.type };
    link.href = url;
    link.type = 'image/webp';
    return () => {
      link.href = previous.href;
      link.type = previous.type;
    };
  }, [url]);
}
