import { useEffect, useState } from 'react';
import { listarLotes, MAX_TAMANO } from '../infrastructure/api/lotesApi';

export interface LoteOpcion {
  lote: string;
  area_ha: number;
}

/** Todos los lotes de la finca de la sesión (lote + área) para la lista del formulario y la advertencia de dosis. */
export function useLotesOpciones(refreshKey = 0): LoteOpcion[] {
  const [opciones, setOpciones] = useState<LoteOpcion[]>([]);

  useEffect(() => {
    let cancelled = false;
    (async () => {
      const result: LoteOpcion[] = [];
      let pagina = 1;
      try {
        // 48 lotes → una sola página de 50; el ciclo cubre fincas más grandes.
        for (;;) {
          const page = await listarLotes({ pagina, tamano: MAX_TAMANO });
          result.push(...page.items.map((i) => ({ lote: i.lote, area_ha: i.area_ha })));
          if (page.items.length === 0 || result.length >= page.total) break;
          pagina += 1;
        }
      } catch {
        // Se conserva lo cargado; la sección del listado muestra los errores de conexión.
      }
      if (!cancelled && result.length > 0) setOpciones(result);
    })();
    return () => {
      cancelled = true;
    };
  }, [refreshKey]);

  return opciones;
}
