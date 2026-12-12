import { useRef, useState } from 'react';
import { useForm, type Resolver } from 'react-hook-form';
import { useLotesOpciones } from '../../application/useLotesOpciones';
import { useRegistrarAplicacion } from '../../application/useRegistrarAplicacion';
import { CATALOGO, excedeDosisMaxima } from '../../domain/catalogo';
import { ahoraBogotaLocal, localBogotaAIso } from '../../domain/fechas';
import {
  CAMPOS_EN_ORDEN,
  normalizarCantidad,
  validarAplicacion,
  type AplicacionFormValues,
  type CampoAplicacion,
} from '../../domain/validacionAplicacion';
import { EstadoBadge } from './EstadoBadge';
import { EstadoLoteDetalle } from './EstadoLoteDetalle';

const resolver: Resolver<AplicacionFormValues> = async (values) => {
  const errores = validarAplicacion(values, new Date());
  const keys = Object.keys(errores) as CampoAplicacion[];
  if (keys.length === 0) return { values, errors: {} };
  return {
    values: {},
    errors: Object.fromEntries(keys.map((k) => [k, { type: 'validate', message: errores[k] }])),
  };
};

function valoresIniciales(): AplicacionFormValues {
  return { lote: '', producto: '', cantidad: '', cedula_aplicador: '', fecha_hora_fin: ahoraBogotaLocal() };
}

const INPUT = 'min-h-[44px] w-full rounded border-2 border-gray-700 bg-white px-2 text-base aria-[invalid=true]:border-red-800';
const BOTON_PRIMARIO =
  'min-h-[44px] w-full rounded bg-blue-800 px-4 py-2 text-lg font-bold text-white disabled:bg-gray-600';

interface Props {
  refreshKey: number;
  onRegistrado: () => void;
}

export function RegistroAplicacionForm({ refreshKey, onRegistrado }: Props) {
  const lotes = useLotesOpciones(refreshKey);
  const { enviar, status, aplicacion, error } = useRegistrarAplicacion();
  const [mensajeGeneral, setMensajeGeneral] = useState<string | null>(null);
  const resultadoRef = useRef<HTMLDivElement>(null);
  const {
    register,
    handleSubmit,
    setError,
    setFocus,
    reset,
    watch,
    formState: { errors },
  } = useForm<AplicacionFormValues>({ resolver, defaultValues: valoresIniciales(), shouldFocusError: true });

  const [loteSel, productoSel, cantidadSel] = watch(['lote', 'producto', 'cantidad']);
  const area = lotes.find((l) => l.lote === loteSel)?.area_ha ?? 0;
  const avisoDosis = excedeDosisMaxima(productoSel, normalizarCantidad(cantidadSel || '0'), area);

  const onSubmit = async (values: AplicacionFormValues) => {
    setMensajeGeneral(null);
    const resultado = await enviar({
      lote: values.lote,
      producto: values.producto,
      cantidad: normalizarCantidad(values.cantidad),
      cedula_aplicador: values.cedula_aplicador.trim(),
      fecha_hora_fin: localBogotaAIso(values.fecha_hora_fin),
    });
    if (resultado.ok) {
      // Clears the typed cédula from memory: only the masked one from the response is shown.
      reset(valoresIniciales());
      onRegistrado();
      resultadoRef.current?.focus();
      return;
    }
    const err = resultado.error;
    if (err.kind === 'validation') {
      const conocidos = err.errores.filter((e) => (CAMPOS_EN_ORDEN as readonly string[]).includes(e.campo));
      conocidos.forEach((e) => setError(e.campo as CampoAplicacion, { type: 'server', message: e.mensaje }));
      const primero = CAMPOS_EN_ORDEN.find((c) => conocidos.some((e) => e.campo === c));
      if (primero) setFocus(primero);
      const otros = err.errores.filter((e) => !conocidos.includes(e));
      setMensajeGeneral(otros.length ? otros.map((e) => e.mensaje).join(' ') : 'Corrija los campos marcados.');
    } else if (err.kind === 'notFound') {
      setError('lote', { type: 'server', message: 'El lote no existe en su finca.' });
      setFocus('lote');
    } else {
      setMensajeGeneral(err.message);
    }
  };

  const describedBy = (campo: CampoAplicacion, extra?: string | false) =>
    [errors[campo] ? `${campo}-error` : null, extra || null].filter(Boolean).join(' ') || undefined;

  const ErrorCampo = ({ campo }: { campo: CampoAplicacion }) =>
    errors[campo] ? (
      <p id={`${campo}-error`} className="mt-1 font-semibold text-red-800">
        <span aria-hidden="true">✕ </span>
        {errors[campo]?.message}
      </p>
    ) : null;

  const enviando = status === 'submitting';
  const fallaTransitoria = status === 'error' && error?.isTransient;

  return (
    <section aria-labelledby="registro-titulo" className="mt-4">
      <h2 id="registro-titulo" className="text-xl font-bold">
        Registrar aplicación
      </h2>
      <form noValidate onSubmit={handleSubmit(onSubmit)} className="mt-2 flex flex-col gap-3">
        <div>
          <label htmlFor="lote" className="block font-semibold">
            Lote
          </label>
          <select
            id="lote"
            className={INPUT}
            aria-invalid={errors.lote ? 'true' : 'false'}
            aria-describedby={describedBy('lote')}
            {...register('lote')}
          >
            <option value="">Seleccione el lote</option>
            {lotes.map((l) => (
              <option key={l.lote} value={l.lote}>
                {l.lote} ({l.area_ha} ha)
              </option>
            ))}
          </select>
          <ErrorCampo campo="lote" />
        </div>

        <div>
          <label htmlFor="producto" className="block font-semibold">
            Producto
          </label>
          <select
            id="producto"
            className={INPUT}
            aria-invalid={errors.producto ? 'true' : 'false'}
            aria-describedby={describedBy('producto')}
            {...register('producto')}
          >
            <option value="">Seleccione el producto</option>
            {CATALOGO.map((p) => (
              <option key={p.codigo} value={p.codigo}>
                {p.codigo} - {p.nombre} ({p.unidad})
              </option>
            ))}
          </select>
          <ErrorCampo campo="producto" />
        </div>

        <div>
          <label htmlFor="cantidad" className="block font-semibold">
            Cantidad (en la unidad del producto)
          </label>
          <input
            id="cantidad"
            type="text"
            inputMode="decimal"
            autoComplete="off"
            className={INPUT}
            aria-invalid={errors.cantidad ? 'true' : 'false'}
            aria-describedby={describedBy('cantidad', avisoDosis && 'cantidad-aviso')}
            {...register('cantidad')}
          />
          <ErrorCampo campo="cantidad" />
          {avisoDosis && (
            <p id="cantidad-aviso" role="status" className="mt-1 rounded border-2 border-amber-900 bg-amber-100 p-2 font-semibold text-gray-900">
              <span aria-hidden="true">⚠ </span>La dosis supera la máxima; el lote quedará BLOQUEADO
            </p>
          )}
        </div>

        <div>
          <label htmlFor="cedula_aplicador" className="block font-semibold">
            Cédula del aplicador
          </label>
          <input
            id="cedula_aplicador"
            type="text"
            inputMode="numeric"
            autoComplete="off"
            className={INPUT}
            aria-invalid={errors.cedula_aplicador ? 'true' : 'false'}
            aria-describedby={describedBy('cedula_aplicador')}
            {...register('cedula_aplicador')}
          />
          <ErrorCampo campo="cedula_aplicador" />
        </div>

        <div>
          <label htmlFor="fecha_hora_fin" className="block font-semibold">
            Fin de la aplicación (hora de Colombia)
          </label>
          <input
            id="fecha_hora_fin"
            type="datetime-local"
            className={INPUT}
            aria-invalid={errors.fecha_hora_fin ? 'true' : 'false'}
            aria-describedby={describedBy('fecha_hora_fin')}
            {...register('fecha_hora_fin')}
          />
          <ErrorCampo campo="fecha_hora_fin" />
        </div>

        <button type="submit" className={BOTON_PRIMARIO} disabled={enviando}>
          {enviando ? 'Enviando…' : 'Registrar aplicación'}
        </button>
      </form>

      {status === 'error' && (
        <div role="alert" className="mt-3 rounded border-2 border-red-800 bg-red-50 p-3 text-red-900">
          <p className="font-semibold">{mensajeGeneral ?? error?.message}</p>
          {fallaTransitoria && (
            <>
              <p className="mt-1">Los datos digitados se conservan; no necesita volver a escribirlos.</p>
              <button
                type="button"
                className="mt-2 min-h-[44px] rounded border-2 border-blue-800 bg-white px-4 py-2 font-semibold text-blue-900"
                onClick={() => void handleSubmit(onSubmit)()}
                disabled={enviando}
              >
                Reintentar
              </button>
            </>
          )}
        </div>
      )}

      <div ref={resultadoRef} tabIndex={-1} aria-live="polite" role="status" className="mt-3">
        {status === 'success' && aplicacion && (
          <div className="rounded border-2 border-gray-700 p-3">
            <p className="font-bold">
              Aplicación registrada. Así queda el lote {aplicacion.estado_lote.lote}:
            </p>
            <div className="mt-1">
              <EstadoBadge estado={aplicacion.estado_lote.estado} desactualizado={false} />
            </div>
            <EstadoLoteDetalle lote={aplicacion.estado_lote} now={new Date()} />
            <p className="mt-1">
              {aplicacion.producto.nombre}: {aplicacion.cantidad} {aplicacion.producto.unidad} · Aplicador{' '}
              {aplicacion.aplicador.cedula_enmascarada}
            </p>
          </div>
        )}
      </div>
    </section>
  );
}
