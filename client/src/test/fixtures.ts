import type { EstadoLote, PagedResult } from '../domain/types';

function b64url(obj: unknown): string {
  return btoa(JSON.stringify(obj)).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');
}

export function makeToken(payload: Record<string, unknown>): string {
  return `${b64url({ alg: 'HS256', typ: 'JWT' })}.${b64url(payload)}.firma`;
}

export const TOKEN_JEFE = makeToken({ sub: 'u1', role: 'JEFE_APLICACION', finca: 'LE' });
export const TOKEN_COORDINADOR = makeToken({
  sub: 'u2',
  'http://schemas.microsoft.com/ws/2008/06/identity/claims/role': 'COORDINADOR_COSECHA',
  finca: 'LE',
});

const enHoras = (h: number) => new Date(Date.now() + h * 3600_000).toISOString();

export function lotesPage(minutosAtras = 1, overrides: Partial<PagedResult<EstadoLote>> = {}): PagedResult<EstadoLote> {
  return {
    items: [
      { lote: 'LE-01', area_ha: 4.2, estado: 'HABILITADO', reingreso_desde: null, cosecha_desde: enHoras(-48), determinante: { producto: 'INS-01', fecha_hora_fin: enHoras(-96) } },
      { lote: 'LE-02', area_ha: 3.85, estado: 'BLOQUEADO', reingreso_desde: null, cosecha_desde: null, determinante: { producto: 'FUN-01', fecha_hora_fin: enHoras(-30) } },
      { lote: 'LE-03', area_ha: 5.1, estado: 'EN_CARENCIA', reingreso_desde: null, cosecha_desde: enHoras(30), determinante: { producto: 'FUN-02', fecha_hora_fin: enHoras(-100) } },
      { lote: 'LE-04', area_ha: 2.6, estado: 'RESTRINGIDO', reingreso_desde: enHoras(2), cosecha_desde: enHoras(20), determinante: { producto: 'INS-01', fecha_hora_fin: enHoras(-2) } },
      { lote: 'LE-09', area_ha: 4.0, estado: 'HABILITADO', reingreso_desde: null, cosecha_desde: null, determinante: null },
    ],
    pagina: 1,
    tamano: 10,
    total: 5,
    calculado_en: new Date(Date.now() - minutosAtras * 60_000).toISOString(),
    ...overrides,
  };
}
