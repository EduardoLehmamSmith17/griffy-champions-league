import { unknownPerson, type Person, type PersonOf } from '@griffy/ui';
import { publicDataUrl } from './api';

/** Photo and current club returned by the API for every admin list (same index used by the public site). */
export interface PersonView {
  name: string;
  photoPath: string | null;
  club: { name: string; crestPath: string | null; primaryColor: string } | null;
}

export function toPersonOf(people: Record<string, PersonView> | undefined): PersonOf {
  return (id: string): Person => {
    const p = people?.[id];
    if (!p) return unknownPerson;
    return {
      name: p.name,
      photoUrl: publicDataUrl(p.photoPath),
      club: p.club?.name ?? null,
      crestUrl: publicDataUrl(p.club?.crestPath),
    };
  };
}
