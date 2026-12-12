import type { EstadoCosecha, EstadoLote, PagedResult } from '../../domain/types';
import { httpClient } from '../http/httpClient';

export interface LotesQuery {
  estado?: EstadoCosecha;
  pagina: number;
  tamano: number;
}

export const MAX_TAMANO = 50;

export async function listarLotes(query: LotesQuery): Promise<PagedResult<EstadoLote>> {
  const params: Record<string, string | number> = {
    pagina: query.pagina,
    tamano: Math.min(query.tamano, MAX_TAMANO),
  };
  if (query.estado) params.estado = query.estado;
  const { data } = await httpClient.get<PagedResult<EstadoLote>>('/lotes', { params });
  return data;
}
