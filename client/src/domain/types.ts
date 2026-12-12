// Tipos que reflejan el contrato de la API (sección 4.2), con sus mismos nombres.

export type EstadoCosecha = 'HABILITADO' | 'EN_CARENCIA' | 'RESTRINGIDO' | 'BLOQUEADO';

export const ESTADOS_COSECHA: readonly EstadoCosecha[] = [
  'HABILITADO',
  'EN_CARENCIA',
  'RESTRINGIDO',
  'BLOQUEADO',
];

export interface Determinante {
  producto: string;
  fecha_hora_fin: string;
}

export interface EstadoLote {
  lote: string;
  area_ha: number;
  estado: EstadoCosecha;
  reingreso_desde: string | null;
  cosecha_desde: string | null;
  determinante: Determinante | null;
}

export interface Aplicacion {
  id: string;
  lote: string;
  producto: { codigo: string; nombre: string; unidad: string };
  cantidad: number;
  dosis_por_ha: number;
  aplicador: { cedula_enmascarada: string };
  fecha_hora_fin: string;
  fecha_hora_registro: string;
  estado_lote: EstadoLote;
}

export interface RegistrarAplicacionBody {
  lote: string;
  producto: string;
  cantidad: number;
  cedula_aplicador: string;
  fecha_hora_fin: string;
}

export interface PagedResult<T> {
  items: T[];
  pagina: number;
  tamano: number;
  total: number;
  calculado_en: string;
}

export interface CampoError {
  campo: string;
  mensaje: string;
}

export interface ApiError {
  errores: CampoError[];
}

export type Rol = 'JEFE_APLICACION' | 'COORDINADOR_COSECHA';

export interface Sesion {
  token: string;
  rol: Rol | null;
  finca: string | null;
}
