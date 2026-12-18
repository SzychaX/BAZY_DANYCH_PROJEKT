import type { ComponentType } from 'react';
import type { Entity } from '../api/types';
import type { ResourceKey } from '../resources/types';
import { LeagueExtras } from './leagues/LeagueExtras';
import { MatchExtras } from './matches/MatchExtras';
import { CoachExtras, PlayerExtras } from './people/PeopleExtras';

/** Dodatkowe sekcje ekranu szczegółów: powiązania i raporty danego zasobu. */
export const detailExtras: Partial<Record<ResourceKey, ComponentType<{ record: Entity }>>> = {
  leagues: LeagueExtras,
  players: PlayerExtras,
  coaches: CoachExtras,
  matches: MatchExtras,
};
