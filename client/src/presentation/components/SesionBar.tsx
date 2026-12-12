import { useState } from 'react';
import { cerrarSesion, iniciarSesion } from '../../application/useSesion';
import type { Sesion } from '../../domain/types';

const TOKENS = {
  JEFE_APLICACION: import.meta.env.VITE_TOKEN_JEFE_APLICACION ?? '',
  COORDINADOR_COSECHA: import.meta.env.VITE_TOKEN_COORDINADOR_COSECHA ?? '',
} as const;

const ETIQUETA_ROL = {
  JEFE_APLICACION: 'Jefe de aplicación',
  COORDINADOR_COSECHA: 'Coordinador de cosecha',
} as const;

type RolSimulado = keyof typeof TOKENS;

const BOTON = 'min-h-[44px] rounded border-2 border-blue-800 bg-white px-4 py-2 font-semibold text-blue-900';

export function SesionBar({ sesion, tokens = TOKENS }: { sesion: Sesion | null; tokens?: Record<RolSimulado, string> }) {
  const [rol, setRol] = useState<RolSimulado>('JEFE_APLICACION');
  const [aviso, setAviso] = useState<string | null>(null);

  if (sesion) {
    return (
      <div className="flex flex-wrap items-center justify-between gap-2 rounded bg-gray-100 p-2">
        <p>
          {sesion.rol ? ETIQUETA_ROL[sesion.rol] : 'Rol desconocido'} · Finca {sesion.finca ?? '—'}
        </p>
        <button type="button" className={BOTON} onClick={cerrarSesion}>
          Cerrar sesión
        </button>
      </div>
    );
  }

  return (
    <form
      aria-labelledby="sesion-titulo"
      className="flex flex-col gap-2 rounded bg-gray-100 p-3"
      onSubmit={(e) => {
        e.preventDefault();
        const token = tokens[rol];
        if (!token) {
          setAviso('No hay token configurado para este rol (ver README: variables VITE_TOKEN_*).');
          return;
        }
        setAviso(null);
        iniciarSesion(token);
      }}
    >
      <h2 id="sesion-titulo" className="text-lg font-bold">
        Sesión simulada
      </h2>
      <label htmlFor="rol-simulado" className="font-semibold">
        Rol
      </label>
      <select
        id="rol-simulado"
        className="min-h-[44px] rounded border-2 border-gray-700 bg-white px-2"
        value={rol}
        onChange={(e) => setRol(e.target.value as RolSimulado)}
      >
        <option value="JEFE_APLICACION">{ETIQUETA_ROL.JEFE_APLICACION}</option>
        <option value="COORDINADOR_COSECHA">{ETIQUETA_ROL.COORDINADOR_COSECHA}</option>
      </select>
      <button type="submit" className={BOTON}>
        Iniciar sesión
      </button>
      {aviso && (
        <p role="alert" className="font-semibold text-red-800">
          {aviso}
        </p>
      )}
    </form>
  );
}
