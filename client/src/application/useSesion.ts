import { useSyncExternalStore } from 'react';
import type { Sesion } from '../domain/types';
import { sessionStore } from '../infrastructure/session/sessionStore';

export function useSesion(): Sesion | null {
  return useSyncExternalStore(sessionStore.subscribe, sessionStore.get, sessionStore.get);
}

export const iniciarSesion = (token: string) => sessionStore.start(token);
export const cerrarSesion = () => sessionStore.clear();
