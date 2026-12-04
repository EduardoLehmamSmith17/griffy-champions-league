import { Star } from 'lucide-react';
import { Button } from '@griffy/ui';
import { useFollows, type FollowKind } from './follow';

/** "Seguir" without login (E5): saved only in this browser. */
export function FollowButton({ kind, id, name }: { kind: FollowKind; id: string; name: string }) {
  const { isFollowing, toggle, persistent } = useFollows();
  const on = isFollowing(kind, id);
  return (
    <span className="inline-flex flex-wrap items-center gap-2">
      <Button
        variant={on ? 'primary' : 'outline'}
        aria-pressed={on}
        onClick={() => toggle(kind, id)}
        data-testid="follow-button"
      >
        <Star aria-hidden="true" className={on ? 'size-4 fill-current' : 'size-4'} />
        {on ? 'Seguindo' : 'Seguir'}
        <span className="sr-only"> {name}</span>
      </Button>
      {!persistent ? (
        <span className="text-xs text-warning" role="status" data-testid="follow-not-saved">
          O navegador não deixou salvar: vale só enquanto esta aba estiver aberta.
        </span>
      ) : null}
    </span>
  );
}
