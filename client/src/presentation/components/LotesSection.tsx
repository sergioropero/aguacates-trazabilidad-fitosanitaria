import { useId, useState } from 'react';
import { estaDesactualizado } from '../../application/frescura';
import { useLotes } from '../../application/useLotes';
import { useNow } from '../../application/useNow';
import { formatearHora, minutosDesde } from '../../domain/fechas';
import { ESTADOS_COSECHA, type EstadoCosecha } from '../../domain/types';
import { EstadoBadge } from './EstadoBadge';
import { EstadoLoteDetalle } from './EstadoLoteDetalle';

const TAMANO = 10;
const ETIQUETA_ESTADO: Record<EstadoCosecha, string> = {
  HABILITADO: 'Habilitado',
  EN_CARENCIA: 'En carencia',
  RESTRINGIDO: 'Restringido',
  BLOQUEADO: 'Bloqueado',
};

const BOTON =
  'min-h-[44px] min-w-[44px] rounded border-2 border-blue-800 bg-white px-4 py-2 font-semibold text-blue-900 disabled:border-gray-400 disabled:text-gray-600';

export function LotesSection({ refreshKey }: { refreshKey: number }) {
  const [estado, setEstado] = useState<EstadoCosecha | null>(null);
  const [pagina, setPagina] = useState(1);
  const now = useNow(30_000);
  const filtroId = useId();
  const { data, fromCache, cachedEstado, loading, error, reload } = useLotes({
    estado,
    pagina,
    tamano: TAMANO,
    refreshKey,
  });

  const desactualizado = data ? estaDesactualizado(data.calculado_en, now, fromCache) : false;
  const totalPaginas = data ? Math.max(1, Math.ceil(data.total / data.tamano)) : 1;

  return (
    <section aria-labelledby="lotes-titulo" className="mt-6">
      <h2 id="lotes-titulo" className="text-xl font-bold">
        Estado de los lotes
      </h2>

      <div className="mt-2 flex flex-wrap items-end gap-2">
        <div className="flex flex-col">
          <label htmlFor={filtroId} className="font-semibold">
            Filtrar por estado
          </label>
          <select
            id={filtroId}
            className="min-h-[44px] rounded border-2 border-gray-700 bg-white px-2"
            value={estado ?? ''}
            onChange={(e) => {
              setEstado((e.target.value || null) as EstadoCosecha | null);
              setPagina(1);
            }}
          >
            <option value="">Todos</option>
            {ESTADOS_COSECHA.map((e) => (
              <option key={e} value={e}>
                {ETIQUETA_ESTADO[e]}
              </option>
            ))}
          </select>
        </div>
        <button type="button" className={BOTON} onClick={reload} disabled={loading}>
          {loading ? 'Actualizando…' : 'Actualizar'}
        </button>
      </div>

      <div aria-live="polite" role="status" className="mt-3">
        {data && (
          <p>
            Calculado: {formatearHora(data.calculado_en)} (hace {minutosDesde(data.calculado_en, now)} min)
          </p>
        )}
      </div>

      {desactualizado && (
        <div role="alert" className="mt-2 rounded border-4 border-red-800 bg-red-50 p-3 text-red-900">
          <p className="text-lg font-bold">
            <span aria-hidden="true">⚠ </span>Datos desactualizados: no usar para asignar cuadrillas
          </p>
          {fromCache && (
            <p className="mt-1">
              Sin conexión: se muestran los últimos datos guardados
              {cachedEstado ? ` (filtro ${ETIQUETA_ESTADO[cachedEstado]})` : ''}.
            </p>
          )}
          <button type="button" className={`${BOTON} mt-2`} onClick={reload}>
            Reintentar
          </button>
        </div>
      )}

      {error && !fromCache && (
        <div role="alert" className="mt-2 rounded border-2 border-red-800 p-3 text-red-900">
          <p>No se pudo cargar el estado de los lotes: {error.message}</p>
          <button type="button" className={`${BOTON} mt-2`} onClick={reload}>
            Reintentar
          </button>
        </div>
      )}

      {data && (
        <>
          {data.items.length === 0 ? (
            <p className="mt-3">No hay lotes con este filtro.</p>
          ) : (
            <ul className="mt-3 flex flex-col gap-3" aria-label="Lotes">
              {data.items.map((lote) => (
                <li key={lote.lote} className="rounded border-2 border-gray-300 p-3">
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <h3 className="text-lg font-bold">
                      {lote.lote} <span className="text-base font-normal">({lote.area_ha} ha)</span>
                    </h3>
                    <EstadoBadge estado={lote.estado} desactualizado={desactualizado} />
                  </div>
                  <EstadoLoteDetalle lote={lote} now={now} />
                </li>
              ))}
            </ul>
          )}
          <nav aria-label="Paginación de lotes" className="mt-3 flex items-center justify-between gap-2">
            <button
              type="button"
              className={BOTON}
              disabled={pagina <= 1 || loading || fromCache}
              onClick={() => setPagina((p) => p - 1)}
            >
              Anterior
            </button>
            <span>
              Página {data.pagina} de {totalPaginas}
            </span>
            <button
              type="button"
              className={BOTON}
              disabled={pagina >= totalPaginas || loading || fromCache}
              onClick={() => setPagina((p) => p + 1)}
            >
              Siguiente
            </button>
          </nav>
        </>
      )}
    </section>
  );
}
