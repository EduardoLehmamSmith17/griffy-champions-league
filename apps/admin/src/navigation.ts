import {
  BookOpen,
  CalendarDays,
  ChartColumn,
  Crown,
  DatabaseBackup,
  Dices,
  Image,
  LayoutDashboard,
  Settings,
  ShieldCheck,
  Shirt,
  Swords,
  Trophy,
  Users,
} from 'lucide-react';
import type { NavItem } from '@griffy/ui';

export interface AdminPage extends NavItem {
  description: string;
  emptyTitle: string;
  /** PRD step (section 17) that implements this area. */
  step: string;
}

export const adminPages = [
  {
    to: '/',
    label: 'Dashboard',
    icon: LayoutDashboard,
    description: 'Resumo do campeonato ativo, pendências e status do sistema.',
    emptyTitle: 'Nenhum campeonato ativo',
    step: 'PROMPT 06',
  },
  {
    to: '/participantes',
    label: 'Participantes',
    icon: Users,
    description: 'Cadastro, status e identidades de plataforma.',
    emptyTitle: 'Nenhum participante cadastrado',
    step: 'PROMPT 02',
  },
  {
    to: '/versoes-clubes',
    label: 'Versões & Clubes',
    icon: Shirt,
    description: 'Versões do EA SPORTS FC, compatibilidade de plataformas e catálogo de clubes com estrelas.',
    emptyTitle: 'Nenhuma versão do jogo cadastrada',
    step: 'PROMPT 02',
  },
  {
    to: '/campeonatos',
    label: 'Campeonatos',
    icon: Trophy,
    description: 'Edições, divisões, formatos, regras e congelamento.',
    emptyTitle: 'Nenhum campeonato criado',
    step: 'PROMPT 03',
  },
  {
    to: '/calendario',
    label: 'Calendário',
    icon: CalendarDays,
    description: 'Rodadas, prazos e partidas.',
    emptyTitle: 'Nenhuma partida agendada',
    step: 'PROMPT 05',
  },
  {
    to: '/estatisticas',
    label: 'Estatísticas',
    icon: ChartColumn,
    description: 'Números da temporada, da carreira e por versão do jogo.',
    emptyTitle: 'Sem estatísticas ainda',
    step: 'PROMPT 06',
  },
  {
    to: '/rivalidades',
    label: 'Rivalidades',
    icon: Swords,
    description: 'Confrontos diretos e rótulos com critérios transparentes.',
    emptyTitle: 'Sem confrontos registrados',
    step: 'PROMPT 07',
  },
  {
    to: '/hall-da-fama',
    label: 'Hall da Fama',
    icon: Crown,
    description: 'Campeões e rankings históricos.',
    emptyTitle: 'Nenhuma temporada encerrada',
    step: 'PROMPT 07',
  },
  {
    to: '/artes',
    label: 'Artes',
    icon: Image,
    description:
      'Imagens e textos prontos para o WhatsApp e o Instagram: rodada, resultados, tabela, artilharia, defesa, prazos, campeão e sorteio.',
    emptyTitle: 'Nenhum campeonato em andamento',
    step: 'PROMPT 08',
  },
  {
    to: '/sorteio',
    label: 'Sorteio',
    icon: Dices,
    description: 'Sorteio verificável (commit-reveal) e modo apresentação.',
    emptyTitle: 'Nenhum sorteio preparado',
    step: 'PROMPT 04',
  },
  {
    to: '/regulamento',
    label: 'Regulamento',
    icon: BookOpen,
    description: 'Texto versionado com os parâmetros do motor.',
    emptyTitle: 'Nenhum regulamento cadastrado',
    step: 'PROMPT 09',
  },
  {
    to: '/transparencia',
    label: 'Auditoria',
    icon: ShieldCheck,
    description: 'Tudo o que foi criado, alterado ou removido, com data e campos (sem valores).',
    emptyTitle: 'Nada registrado ainda',
    step: 'PROMPT 04/09',
  },
  {
    to: '/configuracoes',
    label: 'Configurações',
    icon: Settings,
    description: 'Conexão com a API local e publicação.',
    emptyTitle: '',
    step: 'PROMPT 01',
  },
  {
    to: '/backups',
    label: 'Backups',
    icon: DatabaseBackup,
    description: 'Backup do banco, validação e restauração com confirmação.',
    emptyTitle: 'Nenhum backup registrado',
    step: 'PROMPT 09',
  },
] as const satisfies readonly AdminPage[];
