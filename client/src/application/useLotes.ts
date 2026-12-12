import { useCallback, useEffect, useRef, useState } from 'react';
import type { EstadoCosecha, EstadoLote, PagedResult } from '../domain/types';
import { listarLotes } from '../infrastructure/api/lotesApi';
import { HttpError, toHttpError } from '../infrastructure/http/httpClient';
import { lotesCache } from '../infrastructure/storage/lotesCache';

export interface UseLotesParams {
  estado: EstadoCosecha | null;
  pagina: number;
  tamano: number;
  refreshKey?: number;
  enabled?: boolean;
}

export interface UseLotesState {
  data: PagedResult<EstadoLote> | null;
  /** Filtro de la página guardada cuando los datos vienen del caché sin conexión. */
  cachedEstado: EstadoCosecha | null;
  fromCache: boolean;
  loading: boolean;
  error: HttpError | null;
  reload: () => void;
}

export function useLotes({ estado, pagina, tamano, refreshKey = 0, enabled = true }: UseLotesParams): UseLotesState {
  const [data, setData] = useState<PagedResult<EstadoLote> | null>(null);
  const [fromCache, setFromCache] = useState(false);
  const [cachedEstado, setCachedEstado] = useState<EstadoCosecha | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<HttpError | null>(null);
  const [attempt, setAttempt] = useState(0);
  const requestId = useRef(0);

  useEffect(() => {
    if (!enabled) return;
    const id = ++requestId.current;
    setLoading(true);
    listarLotes({ estado: estado ?? undefined, pagina, tamano })
      .then((page) => {
        if (id !== requestId.current) return;
        lotesCache.save(estado, page);
        setData(page);
        setFromCache(false);
        setCachedEstado(null);
        setError(null);
      })
      .catch((e: unknown) => {
        if (id !== requestId.current) return;
        const err = toHttpError(e);
        setError(err);
        if (err.kind === 'network' || err.kind === 'timeout' || err.kind === 'server') {
          const cached = lotesCache.load();
          if (cached) {
            setData(cached.page);
            setCachedEstado(cached.estado);
            setFromCache(true);
            return;
          }
        }
        setData(null);
        setFromCache(false);
      })
      .finally(() => {
        if (id === requestId.current) setLoading(false);
      });
  }, [estado, pagina, tamano, refreshKey, attempt, enabled]);

  const reload = useCallback(() => setAttempt((a) => a + 1), []);

  return { data, cachedEstado, fromCache, loading, error, reload };
}
