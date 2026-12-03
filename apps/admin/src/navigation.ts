import {
  BookOpen,
  CalendarDays,
  ChartColumn,
  Crown,
  DatabaseBackup,
  Dices,
  Image,
  Inbox,
  Layers,
  LayoutDashboard,
  Settings,
  Shield,
  ShieldCheck,
  Shirt,
  Swords,
  Trophy,
  Users,
} from 'lucide-react';
import type { NavItem } from '@griffy/ui';
import type { FeatureFlag } from '@griffy/contracts';
import { isFeatureOn } from './api';

export interface AdminPage extends NavItem {
  description: string;
  emptyTitle: string;
  /** ADR-010: shown only when this feature flag is on. */
  feature?: FeatureFlag;
}

export const adminPages = [
  {
    to: '/',
    label: 'Dashboard',
    icon: LayoutDashboard,
    description: 'Resumo do campeonato ativo, pendências e status do sistema.',
    emptyTitle: 'Nenhum campeonato ativo',
  },
  {
    to: '/participantes',
    label: 'Participantes',
    icon: Users,
    description: 'Cadastro, status e identidades de plataforma.',
    emptyTitle: 'Nenhum participante cadastrado',
  },
  {
    to: '/clubes-e-times',
    label: 'Clubes e times',
    icon: Shield,
    description: 'Clubes reais com estrelas, times de Ultimate Team e times de Pro Clubs com o elenco.',
    emptyTitle: 'Nenhum time cadastrado',
  },
  {
    to: '/versoes',
    label: 'Versões',
    icon: Shirt,
    description: 'Versões do EA SPORTS FC e compatibilidade de plataformas (crossplay).',
    emptyTitle: 'Nenhuma versão do jogo cadastrada',
  },
  {
    to: '/campeonatos',
    label: 'Campeonatos',
    icon: Trophy,
    description: 'Edições, divisões, formatos, regras e congelamento.',
    emptyTitle: 'Nenhum campeonato criado',
  },
  {
    to: '/eventos',
    label: 'Eventos',
    icon: Layers,
    description:
      'Vários campeonatos no mesmo evento (chaves paralelas, depois finais e divisões). Resultados e tabelas continuam separados por campeonato.',
    emptyTitle: 'Nenhum evento criado',
    feature: 'events',
  },
  {
    to: '/inscricoes',
    label: 'Inscrições',
    icon: Inbox,
    description:
      'Links do capitão e dos participantes e fila de aprovação: nada enviado pelo site vale antes de você aprovar.',
    emptyTitle: 'Nada na fila',
  },
  {
    to: '/calendario',
    label: 'Calendário',
    icon: CalendarDays,
    description: 'Rodadas, prazos e partidas.',
    emptyTitle: 'Nenhuma partida agendada',
  },
  {
    to: '/estatisticas',
    label: 'Estatísticas',
    icon: ChartColumn,
    description: 'Números da temporada, da carreira e por versão do jogo.',
    emptyTitle: 'Sem estatísticas ainda',
  },
  {
    to: '/rivalidades',
    label: 'Rivalidades',
    icon: Swords,
    description: 'Confrontos diretos e rótulos com critérios transparentes.',
    emptyTitle: 'Sem confrontos registrados',
  },
  {
    to: '/hall-da-fama',
    label: 'Hall da Fama',
    icon: Crown,
    description: 'Campeões e rankings históricos.',
    emptyTitle: 'Nenhuma temporada encerrada',
  },
  {
    to: '/artes',
    label: 'Artes',
    icon: Image,
    description:
      'Imagens e textos prontos para o WhatsApp e o Instagram: rodada, resultados, tabela, artilharia, defesa, prazos, campeão e sorteio.',
    emptyTitle: 'Nenhum campeonato em andamento',
  },
  {
    to: '/sorteio',
    label: 'Sorteio',
    icon: Dices,
    description: 'Sorteio verificável (commit-reveal) e modo apresentação.',
    emptyTitle: 'Nenhum sorteio preparado',
  },
  {
    to: '/regulamento',
    label: 'Regulamento',
    icon: BookOpen,
    description: 'Texto versionado com os parâmetros do motor.',
    emptyTitle: 'Nenhum regulamento cadastrado',
  },
  {
    to: '/transparencia',
    label: 'Auditoria',
    icon: ShieldCheck,
    description: 'Tudo o que foi criado, alterado ou removido, com data e campos (sem valores).',
    emptyTitle: 'Nada registrado ainda',
  },
  {
    to: '/configuracoes',
    label: 'Configurações',
    icon: Settings,
    description: 'Conexão com a API local e publicação.',
    emptyTitle: '',
  },
  {
    to: '/backups',
    label: 'Backups',
    icon: DatabaseBackup,
    description: 'Backup do banco, validação e restauração com confirmação.',
    emptyTitle: 'Nenhum backup registrado',
  },
] as const satisfies readonly AdminPage[];

/** Pages of the menu, without the ones whose feature flag is off (read from the API at startup). */
export function visibleAdminPages(): readonly AdminPage[] {
  return adminPages.filter((page: AdminPage) => !page.feature || isFeatureOn(page.feature));
}
