export type ToastKind = 'success' | 'error';

export interface ToastItem {
  id: number;
  kind: ToastKind;
  title: string;
  description?: string | undefined;
}

type Listener = (items: ToastItem[]) => void;

let items: ToastItem[] = [];
let nextId = 1;
const listeners = new Set<Listener>();
const emit = () => listeners.forEach((listener) => listener(items));

function dismiss(id: number) {
  items = items.filter((t) => t.id !== id);
  emit();
}

function push(
  kind: ToastKind,
  title: string,
  description?: string,
  durationMs = kind === 'error' ? 10000 : 4000,
) {
  const id = nextId++;
  items = [...items.slice(-3), { id, kind, title, description }];
  emit();
  setTimeout(() => dismiss(id), durationMs);
}

/** Global toast API: callable from anywhere (React Query callbacks included), rendered by <Toaster/>. */
export const toast = {
  success: (title: string, description?: string) => push('success', title, description),
  error: (title: string, description?: string) => push('error', title, description),
  dismiss,
};

export function subscribe(listener: Listener): () => void {
  listeners.add(listener);
  return () => {
    listeners.delete(listener);
  };
}

export function currentToasts(): ToastItem[] {
  return items;
}
