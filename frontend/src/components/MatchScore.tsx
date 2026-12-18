import type { Match } from '../api/types';

export function MatchScore({ match }: { match: Match }) {
  if (!match.result || match.status === 'scheduled' || match.status === 'cancelled') return <>–</>;
  return (
    <strong>
      {match.result.hostScore} : {match.result.guestScore}
    </strong>
  );
}
