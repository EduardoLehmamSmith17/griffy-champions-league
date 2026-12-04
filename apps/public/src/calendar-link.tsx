import { CalendarPlus } from 'lucide-react';
import { useCalendarUrl } from './data';

/**
 * D18: "add to calendar" link to a published .ics file (Google Agenda, Apple and Outlook import it). Only shown
 * when the calendar exists, that is, when some match has a set time.
 */
export function CalendarLink({
  kind,
  id,
  label,
}: {
  kind: 'season' | 'team' | 'participant';
  id: string;
  label: string;
}) {
  const url = useCalendarUrl(kind, id);
  if (!url) return null;
  return (
    <a
      href={url}
      download
      className="inline-flex items-center gap-2 rounded-lg border border-charcoal-700 px-3 py-1.5 text-sm text-charcoal-200 hover:border-gold-600 hover:text-gold-300"
      data-testid={`calendar-${kind}`}
    >
      <CalendarPlus aria-hidden="true" className="size-4" /> {label}
    </a>
  );
}
