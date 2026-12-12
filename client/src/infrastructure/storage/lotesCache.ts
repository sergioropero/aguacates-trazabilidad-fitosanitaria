// Respaldo sin conexión (D-07): guarda SOLO la última página de lotes obtenida con éxito.
// Cada elemento se reconstruye campo por campo para no guardar nada fuera de EstadoLote (sin datos personales).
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
      // Almacenamiento lleno o no disponible: simplemente no habrá respaldo sin conexión.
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
