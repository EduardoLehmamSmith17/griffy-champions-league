/** E7: free-tier monitor (GET /api/usage). */
export interface UsageItem {
  key: string;
  label: string;
  used: number;
  limit: number;
  unit: string;
  percent: number;
  alert: boolean;
  plan: string;
  detail: string | null;
}

export interface UsageReport {
  items: UsageItem[];
  anyAlert: boolean;
  checkedAt: string;
}

const units = ['B', 'KB', 'MB', 'GB', 'TB'];

/** Bytes in a readable unit (1024 based); other units as plain numbers. */
export function formatUsage(value: number, unit: string): string {
  if (unit !== 'bytes') return value.toLocaleString('pt-BR');
  let n = value;
  let i = 0;
  while (n >= 1024 && i < units.length - 1) {
    n /= 1024;
    i += 1;
  }
  return `${n.toLocaleString('pt-BR', { maximumFractionDigits: i === 0 ? 0 : 1 })} ${units[i] ?? 'B'}`;
}
