/** A state computed more than 10 minutes ago must not be used to send a crew (section 6, D-06). */
export const VIGENCIA_MS = 10 * 60 * 1000;

export function estaDesactualizado(calculadoEn: string, now: Date, fromCache: boolean): boolean {
  if (fromCache) return true;
  const t = new Date(calculadoEn).getTime();
  if (Number.isNaN(t)) return true; // fail closed
  return now.getTime() - t > VIGENCIA_MS;
}
