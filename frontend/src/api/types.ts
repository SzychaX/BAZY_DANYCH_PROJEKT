// Typy kontraktu API v1. Identyfikatory są nieprzezroczystymi łańcuchami.

export type Id = string;

export interface Page<T> {
  items: T[];
  page: number;
  pageSize: number;
  total: number;
}

export interface Items<T> {
  items: T[];
}

export interface ServiceInfo {
  database: string;
  apiVersion: string;
}

export interface Entity {
  id: Id;
  [field: string]: unknown;
}

export interface MatchTime {
  minute: number;
  added: number;
}

export interface Match extends Entity {
  leagueId: Id;
  roundId: Id;
  stadiumId: Id;
  hostTeamId: Id;
  guestTeamId: Id;
  refereeIds: Id[];
  gameDate: string;
  status: string;
  result?: { hostScore: number; guestScore: number } | null;
}

export interface LineupItem {
  teamId: Id;
  playerId: Id;
  starting: boolean;
}

export interface PeriodEnd {
  period: number;
  time: MatchTime;
}

export interface Standing {
  position: number;
  teamId: Id;
  teamName: string;
  played: number;
  won: number;
  drawn: number;
  lost: number;
  goalsFor: number;
  goalsAgainst: number;
  goalDifference: number;
  points: number;
}

export interface TopScorer {
  position: number;
  playerId: Id;
  firstName: string;
  lastName: string;
  goals: number;
}

export interface PlayerStatistics {
  playerId: Id;
  appearances: number;
  minutes: number;
  goals: number;
  assists: number;
  yellowCards: number;
  redCards: number;
}

export interface ListParams {
  page?: number;
  pageSize?: number;
  search?: string;
  sort?: string;
  direction?: 'asc' | 'desc';
  [filter: string]: string | number | undefined;
}
