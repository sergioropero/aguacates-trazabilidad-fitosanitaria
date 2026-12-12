import { useEffect, useState } from 'react';

/** Current time re-evaluated every `intervalMs` (staleness check every 30 s, D-06). */
export function useNow(intervalMs = 30_000): Date {
  const [now, setNow] = useState(() => new Date());
  useEffect(() => {
    const id = setInterval(() => setNow(new Date()), intervalMs);
    return () => clearInterval(id);
  }, [intervalMs]);
  return now;
}
