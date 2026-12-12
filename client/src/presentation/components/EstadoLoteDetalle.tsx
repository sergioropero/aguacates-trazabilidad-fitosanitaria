import { buscarProducto } from '../../domain/catalogo';
import { formatearFechaHora } from '../../domain/fechas';
import type { EstadoLote } from '../../domain/types';

interface Props {
  lote: EstadoLote;
  now: Date;
}

function esFutura(iso: string | null, now: Date): iso is string {
  return iso !== null && new Date(iso).getTime() > now.getTime();
}

/** Dates and determining product of a lot. The estado itself always comes from the server. */
export function EstadoLoteDetalle({ lote, now }: Props) {
  const producto = lote.determinante ? buscarProducto(lote.determinante.producto) : undefined;
  return (
    <dl className="mt-2 grid grid-cols-1 gap-1 text-base">
      {esFutura(lote.reingreso_desde, now) && (
        <div>
          <dt className="inline font-semibold">No entrar hasta: </dt>
          <dd className="inline">{formatearFechaHora(lote.reingreso_desde)}</dd>
        </div>
      )}
      {lote.estado === 'BLOQUEADO' ? (
        <div>
          <dt className="inline font-semibold">No cosechar: </dt>
          <dd className="inline">Bloqueado hasta liberación del laboratorio</dd>
        </div>
      ) : (
        esFutura(lote.cosecha_desde, now) && (
          <div>
            <dt className="inline font-semibold">No cosechar hasta: </dt>
            <dd className="inline">{formatearFechaHora(lote.cosecha_desde)}</dd>
          </div>
        )
      )}
      {lote.determinante && (
        <div>
          <dt className="inline font-semibold">Producto determinante: </dt>
          <dd className="inline">
            {lote.determinante.producto}
            {producto ? ` (${producto.nombre})` : ''}, fin {formatearFechaHora(lote.determinante.fecha_hora_fin)}
          </dd>
        </div>
      )}
    </dl>
  );
}
