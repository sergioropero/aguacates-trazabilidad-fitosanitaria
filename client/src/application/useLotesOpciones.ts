import { useEffect, useState } from 'react';
import { listarLotes, MAX_TAMANO } from '../infrastructure/api/lotesApi';

export interface LoteOpcion {
  lote: string;
  area_ha: number;
}

/** All lots of the session's farm (lote + area) for the form select and the dose warning. */
export function useLotesOpciones(refreshKey = 0): LoteOpcion[] {
  const [opciones, setOpciones] = useState<LoteOpcion[]>([]);

  useEffect(() => {
    let cancelled = false;
    (async () => {
      const result: LoteOpcion[] = [];
      let pagina = 1;
      try {
        // 48 lots → a single page of 50; loop protects against bigger farms.
        for (;;) {
          const page = await listarLotes({ pagina, tamano: MAX_TAMANO });
          result.push(...page.items.map((i) => ({ lote: i.lote, area_ha: i.area_ha })));
          if (page.items.length === 0 || result.length >= page.total) break;
          pagina += 1;
        }
      } catch {
        // Keep whatever was loaded; the list section shows connectivity errors.
      }
      if (!cancelled && result.length > 0) setOpciones(result);
    })();
    return () => {
      cancelled = true;
    };
  }, [refreshKey]);

  return opciones;
}
