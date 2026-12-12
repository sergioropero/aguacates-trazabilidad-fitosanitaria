// Business time zone is America/Bogota (UTC-5, no DST, see S-02).
export const ZONA_NEGOCIO = 'America/Bogota';
const OFFSET_BOGOTA = '-05:00';
const OFFSET_MS = -5 * 60 * 60 * 1000;

const formatoFechaHora = new Intl.DateTimeFormat('es-CO', {
  timeZone: ZONA_NEGOCIO,
  day: '2-digit',
  month: '2-digit',
  year: 'numeric',
  hour: '2-digit',
  minute: '2-digit',
  hour12: false,
});

const formatoHora = new Intl.DateTimeFormat('es-CO', {
  timeZone: ZONA_NEGOCIO,
  hour: '2-digit',
  minute: '2-digit',
  hour12: false,
});

export function formatearFechaHora(iso: string): string {
  return formatoFechaHora.format(new Date(iso));
}

export function formatearHora(iso: string): string {
  return formatoHora.format(new Date(iso));
}

/** Value for <input type="datetime-local"> representing `now` in Bogota, minute precision. */
export function ahoraBogotaLocal(now: Date = new Date()): string {
  return new Date(now.getTime() + OFFSET_MS).toISOString().slice(0, 16);
}

/** Converts a datetime-local value (Bogota wall clock) to ISO 8601 with offset. */
export function localBogotaAIso(valorLocal: string): string {
  const base = valorLocal.length === 16 ? `${valorLocal}:00` : valorLocal;
  return `${base}${OFFSET_BOGOTA}`;
}

export function minutosDesde(iso: string, now: Date): number {
  return Math.max(0, Math.floor((now.getTime() - new Date(iso).getTime()) / 60000));
}
