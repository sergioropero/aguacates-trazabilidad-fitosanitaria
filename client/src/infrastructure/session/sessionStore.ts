// In-memory session only (D-09): never persisted to localStorage/sessionStorage/IndexedDB.
import type { Rol, Sesion } from '../../domain/types';

type Listener = () => void;

let current: Sesion | null = null;
const listeners = new Set<Listener>();

const ROLE_CLAIMS = ['role', 'http://schemas.microsoft.com/ws/2008/06/identity/claims/role'];

function base64UrlDecode(segment: string): string {
  const base64 = segment.replace(/-/g, '+').replace(/_/g, '/');
  const padded = base64 + '='.repeat((4 - (base64.length % 4)) % 4);
  const binary = atob(padded);
  const bytes = Uint8Array.from(binary, (c) => c.charCodeAt(0));
  return new TextDecoder().decode(bytes);
}

/** Decodes role and farm from the JWT payload (display only; the server validates the signature). */
export function decodificarToken(token: string): Sesion {
  try {
    const payload = JSON.parse(base64UrlDecode(token.split('.')[1] ?? '')) as Record<string, unknown>;
    let rawRol: unknown;
    for (const claim of ROLE_CLAIMS) {
      if (payload[claim] !== undefined) {
        rawRol = payload[claim];
        break;
      }
    }
    const rolValue = Array.isArray(rawRol) ? rawRol[0] : rawRol;
    const rol: Rol | null =
      rolValue === 'JEFE_APLICACION' || rolValue === 'COORDINADOR_COSECHA' ? rolValue : null;
    const finca = typeof payload.finca === 'string' ? payload.finca : null;
    return { token, rol, finca };
  } catch {
    return { token, rol: null, finca: null };
  }
}

export const sessionStore = {
  get(): Sesion | null {
    return current;
  },
  start(token: string): Sesion {
    current = decodificarToken(token);
    listeners.forEach((l) => l());
    return current;
  },
  clear(): void {
    if (current === null) return;
    current = null;
    listeners.forEach((l) => l());
  },
  subscribe(listener: Listener): () => void {
    listeners.add(listener);
    return () => listeners.delete(listener);
  },
};
