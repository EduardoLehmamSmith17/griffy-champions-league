import {
  BookOpen,
  CalendarDays,
  ChartColumn,
  Crown,
  DatabaseBackup,
  Dices,
  Image,
  Inbox,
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

export interface AdminPage extends NavItem {
  description: string;
  emptyTitle: string;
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
    to: '/times',
    label: 'Times',
    icon: Shield,
    description: 'Times de Clubs: nome, sigla, escudo, cores e plataforma. Elencos ficam em cada campeonato.',
    emptyTitle: 'Nenhum time cadastrado',
  },
  {
    to: '/versoes-clubes',
    label: 'Versões & Clubes',
    icon: Shirt,
    description: 'Versões do EA SPORTS FC, compatibilidade de plataformas e catálogo de clubes com estrelas.',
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
