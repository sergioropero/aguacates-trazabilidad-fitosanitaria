import type { EstadoCosecha } from '../../domain/types';

interface Props {
  estado: EstadoCosecha;
  /** Datos vencidos o del caché: nunca se muestra un HABILITADO confirmado (verde) (D-06). */
  desactualizado: boolean;
}

const ESTILOS: Record<EstadoCosecha, { texto: string; icono: string; clase: string }> = {
  HABILITADO: { texto: 'HABILITADO', icono: '✓', clase: 'bg-green-800 text-white' },
  EN_CARENCIA: { texto: 'EN CARENCIA', icono: '⏳', clase: 'bg-amber-200 text-gray-900 border border-amber-900' },
  RESTRINGIDO: { texto: 'RESTRINGIDO', icono: '✕', clase: 'bg-red-800 text-white' },
  BLOQUEADO: { texto: 'BLOQUEADO', icono: '■', clase: 'bg-gray-900 text-white' },
};

export function EstadoBadge({ estado, desactualizado }: Props) {
  if (estado === 'HABILITADO' && desactualizado) {
    return (
      <span
        data-testid="estado-badge"
        data-estado="HABILITADO_SIN_CONFIRMAR"
        className="inline-flex items-center gap-1 rounded px-2 py-1 text-sm font-bold bg-gray-100 text-gray-900 border border-gray-700"
      >
        <span aria-hidden="true">?</span> HABILITADO (sin confirmar)
      </span>
    );
  }
  const estilo = ESTILOS[estado] ?? { texto: String(estado), icono: '?', clase: 'bg-gray-100 text-gray-900' };
  return (
    <span
      data-testid="estado-badge"
      data-estado={estado}
      className={`inline-flex items-center gap-1 rounded px-2 py-1 text-sm font-bold ${estilo.clase}`}
    >
      <span aria-hidden="true">{estilo.icono}</span> {estilo.texto}
    </span>
  );
}
