import { useMemo } from 'react';
import DOMPurify from 'dompurify';
import { marked } from 'marked';
import { regulationAllowedTags } from '@griffy/contracts';
import { cn } from './cn';

/**
 * Regulation text (PROMPT 09). The only place allowed to set HTML (CLAUDE.md, D10): Markdown is converted and then
 * sanitized by DOMPurify with a closed list of tags and only the href attribute; links open safely.
 */
export function SafeMarkdown({ markdown, className }: { markdown: string; className?: string }) {
  const html = useMemo(() => {
    const raw = marked.parse(markdown, { async: false, gfm: true, breaks: false });
    const clean = DOMPurify.sanitize(raw, {
      ALLOWED_TAGS: regulationAllowedTags,
      ALLOWED_ATTR: ['href'],
      ALLOWED_URI_REGEXP: /^https:\/\//i,
    });
    return clean;
  }, [markdown]);
  return (
    <div
      className={cn('regulation', className)}
      data-testid="regulation"
      // eslint-disable-next-line no-restricted-syntax -- D10 exception: regulation sanitized above by DOMPurify (closed tag list).
      dangerouslySetInnerHTML={{ __html: html }}
    />
  );
}
