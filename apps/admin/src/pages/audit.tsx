import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { Copy, HardDrive } from 'lucide-react';
import { Button, Card, EmptyState, Field, PageHeader, Select } from '@griffy/ui';
import { apiFetch } from '../api';
import { ErrorMessage, Loading } from '../components';
import type { AdminPage } from '../navigation';

interface AuditEntry {
  id: number;
  at: string;
  entity: string;
  entityKey: string;
  action: string;
  fields: string;
  reference: string | null;
}

const dateTime = new Intl.DateTimeFormat('pt-BR', {
  dateStyle: 'short',
  timeStyle: 'medium',
  timeZone: 'America/Sao_Paulo',
});

const entityLabels: Record<string, string> = {
  Season: 'Campeonato',
  Division: 'Divisão',
  Registration: 'Inscrição',
  Match: 'Partida',
  ResultEvent: 'Resultado',
  PointPenalty: 'Punição',
  MatchEvidence: 'Evidência',
  SeasonDraw: 'Sorteio',
  TitleRecord: 'Título',
  Participant: 'Participante',
  Club: 'Clube',
  ClubEdition: 'Clube na versão',
  RegulationVersion: 'Regulamento',
  Announcement: 'Aviso',
  LeagueSettings: 'Configurações',
  Asset: 'Imagem',
};

const actionLabels: Record<string, string> = { Added: 'Criado', Modified: 'Alterado', Deleted: 'Removido' };

/**
 * Audit log (PROMPT 09): every change saved by the system, newest first. Only names (what, which record, which
 * fields); values never appear here. The public history of corrections stays on the site (Transparência).
 */
export function AuditPage({ page }: { page: AdminPage }) {
  const [entity, setEntity] = useState('');
  const audit = useQuery({
    queryKey: ['audit', entity],
    queryFn: () => apiFetch<AuditEntry[]>(`/api/audit?take=300${entity ? `&entity=${entity}` : ''}`),
  });
  return (
    <>
      <PageHeader eyebrow="Administração" title={page.label} description={page.description} />
      <Field label="Filtrar" htmlFor="audit-entity" className="mb-4 max-w-xs">
        <Select id="audit-entity" value={entity} onChange={(e) => setEntity(e.target.value)}>
          <option value="">Tudo</option>
          {Object.entries(entityLabels).map(([key, label]) => (
            <option key={key} value={key}>
              {label}
            </option>
          ))}
        </Select>
      </Field>
      {audit.isPending ? <Loading what="auditoria" /> : null}
      <ErrorMessage error={audit.error} />
      {audit.data && audit.data.length === 0 ? (
        <EmptyState icon={page.icon} title="Nada registrado ainda" />
      ) : null}
      {audit.data && audit.data.length > 0 ? (
        <Card className="overflow-x-auto p-0">
          <table className="w-full text-left text-sm">
            <thead className="text-xs uppercase tracking-wider text-charcoal-400">
              <tr>
                <th className="px-3 py-2">Quando</th>
                <th className="px-3 py-2">O quê</th>
                <th className="px-3 py-2">Ação</th>
                <th className="px-3 py-2">Campos</th>
              </tr>
            </thead>
            <tbody>
              {audit.data.map((a) => (
                <tr key={a.id} className="border-t border-charcoal-800 align-top">
                  <td className="whitespace-nowrap px-3 py-2 text-charcoal-300">
                    {dateTime.format(new Date(a.at))}
                  </td>
                  <td className="px-3 py-2">{entityLabels[a.entity] ?? a.entity}</td>
                  <td className="px-3 py-2">{actionLabels[a.action] ?? a.action}</td>
                  <td className="px-3 py-2 text-xs text-charcoal-400">{a.fields || '—'}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </Card>
      ) : null}
    </>
  );
}

interface BackupFile {
  name: string;
  bytes: number;
  createdAt: string;
}

const commands = [
  ['Fazer backup agora', '.\\tools\\backup.ps1'],
  ['Validar um backup (não altera nada)', '.\\tools\\restore.ps1 -File .data\\backups\\ARQUIVO.dump'],
  [
    'Restaurar (pede confirmação e faz backup antes)',
    '.\\tools\\restore.ps1 -File .data\\backups\\ARQUIVO.dump -Apply',
  ],
] as const;

/** Backups (PROMPT 09): local backups made with pg_dump, and how to validate and restore them. */
export function BackupsPage({ page }: { page: AdminPage }) {
  const backups = useQuery({ queryKey: ['backups'], queryFn: () => apiFetch<BackupFile[]>('/api/backups') });
  return (
    <>
      <PageHeader eyebrow="Administração" title={page.label} description={page.description} />
      <div className="grid gap-6 lg:grid-cols-2">
        <Card className="flex flex-col gap-3">
          <h2 className="font-display text-lg font-semibold">Como fazer</h2>
          <p className="text-sm text-charcoal-300">
            Rode no PowerShell, na pasta do projeto, com o banco ligado. A restauração sempre valida o arquivo
            num banco separado antes e pede que você digite RESTAURAR. O backup automático do banco oficial
            roda todo dia no GitHub (fica desligado até as contas Neon e R2 existirem).
          </p>
          <ul className="flex flex-col gap-3">
            {commands.map(([label, command]) => (
              <li key={label} className="flex flex-col gap-1">
                <span className="text-sm font-medium">{label}</span>
                <span className="flex items-center gap-2">
                  <code className="flex-1 overflow-x-auto rounded bg-charcoal-900 px-2 py-1 text-xs text-gold-300">
                    {command}
                  </code>
                  <Button
                    variant="ghost"
                    aria-label={`Copiar: ${label}`}
                    onClick={() => void navigator.clipboard.writeText(command)}
                  >
                    <Copy aria-hidden="true" className="size-4" />
                  </Button>
                </span>
              </li>
            ))}
          </ul>
        </Card>
        <Card className="flex flex-col gap-3">
          <h2 className="flex items-center gap-2 font-display text-lg font-semibold">
            <HardDrive aria-hidden="true" className="size-5 text-gold-400" /> Backups locais
          </h2>
          {backups.isPending ? <Loading what="backups" /> : null}
          <ErrorMessage error={backups.error} />
          {backups.data && backups.data.length === 0 ? (
            <p className="text-sm text-charcoal-400">Nenhum backup ainda em .data/backups.</p>
          ) : null}
          <ul className="flex flex-col divide-y divide-charcoal-800 text-sm">
            {(backups.data ?? []).map((b) => (
              <li key={b.name} className="flex items-center justify-between gap-3 py-2">
                <span className="truncate font-mono text-xs">{b.name}</span>
                <span className="shrink-0 text-xs text-charcoal-400">
                  {(b.bytes / 1024).toLocaleString('pt-BR', { maximumFractionDigits: 1 })} KB ·{' '}
                  {dateTime.format(new Date(b.createdAt))}
                </span>
              </li>
            ))}
          </ul>
        </Card>
      </div>
    </>
  );
}
