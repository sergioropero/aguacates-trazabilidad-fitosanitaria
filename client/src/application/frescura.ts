/** Un estado calculado hace más de 10 minutos no sirve para enviar una cuadrilla (sección 6, D-06). */
export const VIGENCIA_MS = 10 * 60 * 1000;

export function estaDesactualizado(calculadoEn: string, now: Date, fromCache: boolean): boolean {
  if (fromCache) return true;
  const t = new Date(calculadoEn).getTime();
  if (Number.isNaN(t)) return true; // ante la duda, se considera desactualizado
  return now.getTime() - t > VIGENCIA_MS;
}
