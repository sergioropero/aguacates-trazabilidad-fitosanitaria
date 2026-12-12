import { useEffect, useState } from 'react';

/** Hora actual reevaluada cada `intervalMs` (revisión de vigencia cada 30 s, D-06). */
export function useNow(intervalMs = 30_000): Date {
  const [now, setNow] = useState(() => new Date());
  useEffect(() => {
    const id = setInterval(() => setNow(new Date()), intervalMs);
    return () => clearInterval(id);
  }, [intervalMs]);
  return now;
}
