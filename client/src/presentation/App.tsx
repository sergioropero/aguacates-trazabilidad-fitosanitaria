import { useCallback, useState } from 'react';
import { useSesion } from '../application/useSesion';
import { LotesSection } from './components/LotesSection';
import { RegistroAplicacionForm } from './components/RegistroAplicacionForm';
import { SesionBar } from './components/SesionBar';

export function App() {
  const sesion = useSesion();
  const [refreshKey, setRefreshKey] = useState(0);
  const onRegistrado = useCallback(() => setRefreshKey((k) => k + 1), []);

  return (
    <div className="mx-auto w-full max-w-2xl p-3 text-gray-900">
      <header>
        <h1 className="text-2xl font-bold">Trazabilidad fitosanitaria</h1>
      </header>
      <main className="mt-3">
        <SesionBar sesion={sesion} />
        {sesion && (
          // key: se vuelve a montar al cambiar de sesión para que no sobreviva nada digitado por el usuario anterior.
          <div key={sesion.token}>
            {sesion.rol === 'JEFE_APLICACION' && (
              <RegistroAplicacionForm refreshKey={refreshKey} onRegistrado={onRegistrado} />
            )}
            <LotesSection refreshKey={refreshKey} />
          </div>
        )}
      </main>
    </div>
  );
}
