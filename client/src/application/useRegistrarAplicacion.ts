import { useCallback, useRef, useState } from 'react';
import type { Aplicacion, RegistrarAplicacionBody } from '../domain/types';
import { registrarAplicacion } from '../infrastructure/api/aplicacionesApi';
import { HttpError, toHttpError } from '../infrastructure/http/httpClient';
import { nuevaIdempotencyKey } from './idempotencyKey';

export type RegistroStatus = 'idle' | 'submitting' | 'success' | 'error';

export type RegistroResultado =
  | { ok: true; aplicacion: Aplicacion }
  | { ok: false; error: HttpError };

/**
 * Envía una aplicación (D-08). La Idempotency-Key se conserva mientras la falla sea transitoria
 * (red, timeout, 5xx) para que un reintento no cree un duplicado; se genera una clave nueva tras
 * un éxito o un rechazo definitivo (400/403/404). Los datos del formulario solo viven en memoria (D-09).
 */
export function useRegistrarAplicacion() {
  const keyRef = useRef<string>(nuevaIdempotencyKey());
  // Cuerpo enviado con la clave actual: el servidor responde 409 si una clave se reutiliza con otros datos,
  // así que un formulario editado después de una falla transitoria es un intento nuevo con clave nueva.
  const bodyRef = useRef<string | null>(null);
  const [status, setStatus] = useState<RegistroStatus>('idle');
  const [aplicacion, setAplicacion] = useState<Aplicacion | null>(null);
  const [error, setError] = useState<HttpError | null>(null);

  const enviar = useCallback(async (body: RegistrarAplicacionBody): Promise<RegistroResultado> => {
    setStatus('submitting');
    setError(null);
    const serializado = JSON.stringify(body);
    if (bodyRef.current !== null && bodyRef.current !== serializado) keyRef.current = nuevaIdempotencyKey();
    bodyRef.current = serializado;
    try {
      const result = await registrarAplicacion(body, keyRef.current);
      keyRef.current = nuevaIdempotencyKey();
      setAplicacion(result);
      setStatus('success');
      return { ok: true, aplicacion: result };
    } catch (e) {
      const err = toHttpError(e);
      if (!err.isTransient) keyRef.current = nuevaIdempotencyKey();
      setError(err);
      setStatus('error');
      return { ok: false, error: err };
    }
  }, []);

  return { enviar, status, aplicacion, error };
}
