// Offline fallback (D-07): keeps ONLY the last successful lotes page.
// Every item is rebuilt field by field so nothing outside EstadoLote (no personal data) is stored.
import type { EstadoCosecha, EstadoLote, PagedResult } from '../../domain/types';

const KEY = 'lotes:ultima-pagina';

export interface LotesCacheEntry {
  estado: EstadoCosecha | null;
  page: PagedResult<EstadoLote>;
}

function sanitizar(item: EstadoLote): EstadoLote {
  return {
    lote: item.lote,
    area_ha: item.area_ha,
    estado: item.estado,
    reingreso_desde: item.reingreso_desde ?? null,
    cosecha_desde: item.cosecha_desde ?? null,
    determinante: item.determinante
      ? { producto: item.determinante.producto, fecha_hora_fin: item.determinante.fecha_hora_fin }
      : null,
  };
}

export const lotesCache = {
  save(estado: EstadoCosecha | null, page: PagedResult<EstadoLote>): void {
    const entry: LotesCacheEntry = {
      estado,
      page: {
        items: page.items.map(sanitizar),
        pagina: page.pagina,
        tamano: page.tamano,
        total: page.total,
        calculado_en: page.calculado_en,
      },
    };
    try {
      localStorage.setItem(KEY, JSON.stringify(entry));
    } catch {
      // Storage full or unavailable: offline fallback simply won't be available.
    }
  },
  load(): LotesCacheEntry | null {
    try {
      const raw = localStorage.getItem(KEY);
      return raw ? (JSON.parse(raw) as LotesCacheEntry) : null;
    } catch {
      return null;
    }
  },
};
