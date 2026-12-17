// Wartości słownikowe z kontraktu v1 z polskimi etykietami.

export interface Option {
  value: string;
  label: string;
}

const toOptions = (entries: Record<string, string>): Option[] =>
  Object.entries(entries).map(([value, label]) => ({ value, label }));

export const positions = toOptions({
  goalkeeper: 'Bramkarz',
  defender: 'Obrońca',
  midfielder: 'Pomocnik',
  forward: 'Napastnik',
  other: 'Inna',
});

export const injuryTypes = toOptions({
  fracture: 'Złamanie',
  strain: 'Naciągnięcie',
  sprain: 'Skręcenie',
  other: 'Inna',
});

export const coachRoles = toOptions({
  head_coach: 'Pierwszy trener',
  assistant_coach: 'Asystent',
  other: 'Inna',
});

export const matchStatuses = toOptions({
  scheduled: 'Zaplanowany',
  in_progress: 'W trakcie',
  finished: 'Zakończony',
  cancelled: 'Odwołany',
});

export const eventTypes = toOptions({
  goal: 'Bramka',
  penalty_goal: 'Bramka z karnego',
  own_goal: 'Bramka samobójcza',
  yellow_card: 'Żółta kartka',
  red_card: 'Czerwona kartka',
});

export const currencies = toOptions({ PLN: 'PLN', EUR: 'EUR' });

export function optionLabel(options: Option[], value: unknown): string {
  return options.find((o) => o.value === value)?.label ?? String(value ?? '');
}
