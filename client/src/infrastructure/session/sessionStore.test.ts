import { afterEach, describe, expect, it } from 'vitest';
import { TOKEN_COORDINADOR, TOKEN_JEFE } from '../../test/fixtures';
import { decodificarToken, sessionStore } from './sessionStore';

describe('sessionStore', () => {
  afterEach(() => sessionStore.clear());

  it('decodes role and farm from the short role claim', () => {
    expect(decodificarToken(TOKEN_JEFE)).toMatchObject({ rol: 'JEFE_APLICACION', finca: 'LE' });
  });

  it('decodes the .NET long role claim', () => {
    expect(decodificarToken(TOKEN_COORDINADOR).rol).toBe('COORDINADOR_COSECHA');
  });

  it('returns null role for a malformed token', () => {
    expect(decodificarToken('basura').rol).toBeNull();
  });

  it('keeps the session in memory only', () => {
    sessionStore.start(TOKEN_JEFE);
    expect(sessionStore.get()?.rol).toBe('JEFE_APLICACION');
    expect(localStorage.length).toBe(0);
    expect(sessionStorage.length).toBe(0);
    sessionStore.clear();
    expect(sessionStore.get()).toBeNull();
  });
});
