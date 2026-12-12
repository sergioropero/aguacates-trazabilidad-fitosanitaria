# Cliente móvil (Parte 2)

React 18 + Vite 5 + TypeScript + Tailwind 3, react-hook-form, axios. Pruebas con Vitest, Testing Library y axe-core.

## Instalar y ejecutar

```bash
cd client
npm install
cp .env.example .env.development.local   # pegar los tokens de desarrollo
npm run dev                              # http://localhost:5173 (proxy /api -> http://localhost:5080)
```

La API (`server/`) debe estar corriendo en `http://localhost:5080`.

## Variables de entorno

| Variable | Uso |
|---|---|
| `VITE_TOKEN_JEFE_APLICACION` | JWT de desarrollo del rol jefe de aplicación |
| `VITE_TOKEN_COORDINADOR_COSECHA` | JWT de desarrollo del rol coordinador de cosecha |

Los tokens los genera el comando del servidor descrito en el README raíz. Solo se usan en desarrollo (sesión simulada, D-10); el token se guarda en memoria, nunca en `localStorage`/`sessionStorage`.

## Probar

```bash
npm test          # vitest run: reglas de validación, cliente HTTP, sesión, formulario, listado, privacidad y axe (WCAG 2.x A/AA)
npm run build     # tsc + vite build
```

## Estructura

- `src/domain`: tipos del contrato, catálogo, fechas (America/Bogota) y reglas de validación compartidas por el formulario.
- `src/infrastructure`: cliente axios (Bearer, timeout 10 s, errores tipados), APIs, sesión en memoria y caché del último listado de lotes (sin datos personales).
- `src/application`: hooks (`useLotes`, `useRegistrarAplicacion`, `useSesion`, frescura de 10 min).
- `src/presentation`: pantalla, formulario y listado.

Limitación conocida: axe en jsdom no evalúa contraste de color; el contraste se eligió con pares de alto contraste de Tailwind (≥ 4.5:1) y debe confirmarse con Lighthouse/axe en el navegador.
