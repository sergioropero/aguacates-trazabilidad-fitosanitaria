// La zona horaria del negocio es America/Bogota (UTC-5, sin horario de verano, ver S-02).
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

/** Valor para <input type="datetime-local"> que representa "ahora" en Bogotá, con precisión de minutos. */
export function ahoraBogotaLocal(now: Date = new Date()): string {
  return new Date(now.getTime() + OFFSET_MS).toISOString().slice(0, 16);
}

/** Convierte un valor datetime-local (hora de pared de Bogotá) a ISO 8601 con offset. */
export function localBogotaAIso(valorLocal: string): string {
  const base = valorLocal.length === 16 ? `${valorLocal}:00` : valorLocal;
  return `${base}${OFFSET_BOGOTA}`;
}

export function minutosDesde(iso: string, now: Date): number {
  return Math.max(0, Math.floor((now.getTime() - new Date(iso).getTime()) / 60000));
}
