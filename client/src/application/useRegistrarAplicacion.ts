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
 * Submits an application (D-08). The Idempotency-Key is kept while the failure is transient
 * (network, timeout, 5xx) so a retry cannot create a duplicate; a new key is generated after a
 * success or a definitive rejection (400/403/404). Form values stay in memory only (D-09).
 */
export function useRegistrarAplicacion() {
  const keyRef = useRef<string>(nuevaIdempotencyKey());
  // Body sent with the current key: the server answers 409 if a key is reused with other data,
  // so an edited form after a transient failure is a new attempt with a new key.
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
