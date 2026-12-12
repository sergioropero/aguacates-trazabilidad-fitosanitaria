import { AxiosError, AxiosHeaders, type AxiosResponse } from 'axios';
import { afterEach, describe, expect, it } from 'vitest';
import { TOKEN_JEFE } from '../../test/fixtures';
import { sessionStore } from '../session/sessionStore';
import { httpClient, toHttpError } from './httpClient';

function axiosError(status?: number, data?: unknown, code?: string): AxiosError {
  const response = status
    ? ({ status, data, statusText: '', headers: {}, config: { headers: new AxiosHeaders() } } as AxiosResponse)
    : undefined;
  return new AxiosError('fail', code, undefined, undefined, response);
}

describe('toHttpError', () => {
  it('maps 400 errores to field errors', () => {
    const e = toHttpError(axiosError(400, { errores: [{ campo: 'cantidad', mensaje: 'm' }] }));
    expect(e.kind).toBe('validation');
    expect(e.errores).toEqual([{ campo: 'cantidad', mensaje: 'm' }]);
    expect(e.isTransient).toBe(false);
  });
  it.each([
    [403, 'forbidden'],
    [404, 'notFound'],
    [401, 'unauthorized'],
    [500, 'server'],
  ])('maps %s to %s', (status, kind) => {
    expect(toHttpError(axiosError(status)).kind).toBe(kind);
  });
  it('maps timeout and no response as transient', () => {
    expect(toHttpError(axiosError(undefined, undefined, 'ECONNABORTED')).kind).toBe('timeout');
    expect(toHttpError(axiosError()).kind).toBe('network');
    expect(toHttpError(axiosError()).isTransient).toBe(true);
  });
});

describe('httpClient', () => {
  afterEach(() => sessionStore.clear());

  it('uses /api/v1 with a 10 s timeout', () => {
    expect(httpClient.defaults.baseURL).toBe('/api/v1');
    expect(httpClient.defaults.timeout).toBe(10_000);
  });

  it('adds the bearer token and clears the session on 401', async () => {
    sessionStore.start(TOKEN_JEFE);
    let authHeader: unknown;
    await expect(
      httpClient.get('/lotes', {
        adapter: async (config) => {
          authHeader = config.headers.get('Authorization');
          throw axiosError(401);
        },
      }),
    ).rejects.toMatchObject({ kind: 'unauthorized' });
    expect(authHeader).toBe(`Bearer ${TOKEN_JEFE}`);
    expect(sessionStore.get()).toBeNull();
  });
});
