import {
  BookOpen,
  CalendarDays,
  Crown,
  House,
  ShieldCheck,
  Swords,
  Table2,
  Trophy,
  Users,
} from 'lucide-react';
import type { NavItem } from '@griffy/ui';

export interface PublicPage extends NavItem {
  description: string;
  emptyTitle: string;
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
] as const satisfies readonly PublicPage[];
