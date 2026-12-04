import {
  BarChart3,
  BookOpen,
  CalendarDays,
  Crown,
  House,
  Lock,
  LayoutGrid,
  Radio,
  ShieldCheck,
  Swords,
  Table2,
  Trophy,
  Users,
} from 'lucide-react';
import type { FeatureFlag } from '@griffy/contracts';
import type { NavItem } from '@griffy/ui';

export interface PublicPage extends NavItem {
  description: string;
  emptyTitle: string;
  /** Shown in the menu only when the manifest turns this feature on (ADR-010). */
  feature?: FeatureFlag;
}

export const publicPages = [
  {
    to: '/',
    label: 'Início',
    icon: House,
    description: 'Último campeão, campeonato em andamento, destaques e próximos jogos.',
    emptyTitle: 'Nenhum dado publicado ainda',
  },
  {
    to: '/ao-vivo',
    label: 'Ao vivo',
    icon: Radio,
    description: 'Campeonatos em andamento e os jogos de hoje, de todos os eventos.',
    emptyTitle: 'Nada acontecendo agora',
    feature: 'events',
  },
  {
    to: '/eventos',
    label: 'Eventos',
    icon: LayoutGrid,
    description: 'Todos os eventos, com filtros por situação, modalidade, plataforma e período.',
    emptyTitle: 'Nenhum evento publicado',
    feature: 'events',
  },
  {
    to: '/campeonato',
    label: 'Campeonato atual',
    icon: Trophy,
    description: 'Visão geral, divisões, grupos, calendário e mata-mata da edição em andamento.',
    emptyTitle: 'Nenhum campeonato em andamento',
  },
  {
    to: '/tabelas',
    label: 'Tabelas',
    icon: Table2,
    description: 'Classificação por divisão e grupo, com os critérios de desempate aplicados.',
    emptyTitle: 'Nenhuma tabela publicada',
  },
  {
    to: '/jogos',
    label: 'Jogos',
    icon: CalendarDays,
    description: 'Resultados oficiais e próximos confrontos.',
    emptyTitle: 'Nenhum jogo publicado',
  },
  {
    to: '/jogadores',
    label: 'Jogadores',
    icon: Users,
    description: 'Perfis com estatísticas da temporada e da carreira.',
    emptyTitle: 'Nenhum jogador publicado',
  },
  {
    to: '/rankings',
    label: 'Rankings',
    icon: BarChart3,
    description:
      'Griffy Rating e rankings por carreira, versão do jogo, evento e competição, sem misturar categorias.',
    emptyTitle: 'Nenhum ranking ainda',
    feature: 'events',
  },
  {
    to: '/rivalidades',
    label: 'Rivalidades',
    icon: Swords,
    description: 'Confrontos diretos, com os números que sustentam cada rótulo.',
    emptyTitle: 'Nenhuma rivalidade ainda',
  },
  {
    to: '/hall-da-fama',
    label: 'Hall da Fama',
    icon: Crown,
    description: 'Campeões de todas as temporadas e versões do jogo.',
    emptyTitle: 'Hall da Fama vazio',
  },
  {
    to: '/regulamento',
    label: 'Regulamento',
    icon: BookOpen,
    description: 'Regulamento congelado de cada edição.',
    emptyTitle: 'Nenhum regulamento publicado',
  },
  {
    to: '/transparencia',
    label: 'Transparência',
    icon: ShieldCheck,
    description: 'Sorteios verificáveis e histórico público de correções.',
    emptyTitle: 'Nenhum sorteio ou correção publicado',
  },
  {
    to: '/privacidade',
    label: 'Privacidade',
    icon: Lock,
    description:
      'O que é público, o que nunca é publicado e como pedir cópia ou exclusão dos seus dados (LGPD).',
    emptyTitle: 'Política de privacidade',
  },
] as const satisfies readonly PublicPage[];
