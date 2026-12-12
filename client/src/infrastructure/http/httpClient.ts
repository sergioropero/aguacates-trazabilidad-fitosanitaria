import axios, { AxiosError } from 'axios';
import type { ApiError, CampoError } from '../../domain/types';
import { sessionStore } from '../session/sessionStore';

export const REQUEST_TIMEOUT_MS = 10_000;

export type HttpErrorKind =
  | 'validation'
  | 'unauthorized'
  | 'forbidden'
  | 'notFound'
  | 'network'
  | 'timeout'
  | 'server';

export class HttpError extends Error {
  constructor(
    public readonly kind: HttpErrorKind,
    message: string,
    public readonly errores: CampoError[] = [],
    public readonly status?: number,
  ) {
    super(message);
    this.name = 'HttpError';
  }

  /** Fallas en las que la petición pudo no llegar al servidor: se reintenta con la misma clave. */
  get isTransient(): boolean {
    return this.kind === 'network' || this.kind === 'timeout' || this.kind === 'server';
  }
}

export function toHttpError(error: unknown): HttpError {
  if (error instanceof HttpError) return error;
  const err = error as AxiosError<Partial<ApiError>>;
  if (err?.code === 'ECONNABORTED' || err?.code === 'ETIMEDOUT') {
    return new HttpError('timeout', 'El servidor no respondió a tiempo.');
  }
  const status = err?.response?.status;
  if (!status) return new HttpError('network', 'Sin conexión con el servidor.');
  switch (status) {
    case 400:
      return new HttpError(
        'validation',
        'Hay datos por corregir.',
        Array.isArray(err.response?.data?.errores) ? err.response!.data!.errores! : [],
        status,
      );
    case 401:
      return new HttpError('unauthorized', 'La sesión no es válida o expiró.', [], status);
    case 403:
      return new HttpError('forbidden', 'Su rol no tiene permiso para esta acción.', [], status);
    case 404:
      return new HttpError('notFound', 'El lote no existe en su finca.', [], status);
    default:
      return new HttpError('server', 'Error del servidor. Intente de nuevo.', [], status);
  }
}

export const httpClient = axios.create({
  baseURL: '/api/v1',
  timeout: REQUEST_TIMEOUT_MS,
  headers: { Accept: 'application/json' },
});

httpClient.interceptors.request.use((config) => {
  const token = sessionStore.get()?.token;
  if (token) config.headers.set('Authorization', `Bearer ${token}`);
  return config;
});

httpClient.interceptors.response.use(
  (response) => response,
  (error: unknown) => {
    const httpError = toHttpError(error);
    if (httpError.kind === 'unauthorized') sessionStore.clear();
    return Promise.reject(httpError);
  },
);
