import { useQuery } from '@tanstack/react-query';
import { Badge, Card } from '@griffy/ui';
import { apiFetch } from '../api';
import { ErrorMessage } from '../components';
import { formatUsage, type UsageReport } from '../usage';

/** E7: free-tier limits and the performance budget, with an alert at 70 % of any of them. */
export function UsageCard() {
  const usage = useQuery({
    queryKey: ['usage'],
    queryFn: () => apiFetch<UsageReport>('/api/usage'),
    staleTime: 60_000,
  });
  if (!usage.data) return <ErrorMessage error={usage.error} />;
  return (
    <Card className="flex flex-col gap-3" data-testid="usage-card">
      <div className="flex flex-wrap items-center gap-2">
        <h2 className="font-display text-lg font-semibold">Limites gratuitos</h2>
        {usage.data.anyAlert ? (
          <Badge className="border-warning text-warning">Atenção: perto do limite</Badge>
        ) : (
          <Badge>Tudo dentro do limite</Badge>
        )}
      </div>
      <ul className="flex flex-col gap-3 text-sm">
        {usage.data.items.map((item) => (
          <li key={item.key} className="flex flex-col gap-1">
            <div className="flex flex-wrap justify-between gap-2">
              <span className="font-medium">{item.label}</span>
              <span className={item.alert ? 'text-warning' : 'text-charcoal-300'}>
                {formatUsage(item.used, item.unit)} de {formatUsage(item.limit, item.unit)} ({item.percent}%)
              </span>
            </div>
            <meter
              className="h-2 w-full"
              aria-label={item.label}
              min={0}
              max={100}
              low={70}
              high={90}
              optimum={0}
              value={item.percent}
            />
            {item.detail ? <span className="text-xs text-charcoal-400">{item.detail}</span> : null}
            {item.alert ? <span className="text-xs text-warning">Plano: {item.plan}</span> : null}
          </li>
        ))}
      </ul>
    </Card>
  );
}
