# Aguacates Cordillera — Trazabilidad fitosanitaria

Registro de aplicaciones fitosanitarias y estado de cosecha de los lotes de la finca La Esperanza (LE).
Prueba técnica DS-FS-20261119-7lzn. Decisiones en [DECISIONES.md](DECISIONES.md), análisis del incidente en
[INCIDENTE.md](INCIDENTE.md), riesgos en [RIESGOS.md](RIESGOS.md) y guía para extender en
[GUIA-EXTENSION.md](GUIA-EXTENSION.md).

## Requisitos

- .NET SDK 8 o superior (el proyecto apunta a `net8.0`; requiere el runtime ASP.NET Core 8).
- Node.js 20 o superior con npm.

No se necesita base de datos instalada: localmente se usa SQLite (`server/src/Aguacates.Api/aguacates.db`,
se crea y se llena con los datos de la sección 4.1 al arrancar). En TEST/PRD se usaría SQL Server (D-02).

## Instalar

```bash
npm run install:all
```

## Probar (un solo comando)

```bash
npm test
```

Ejecuta las pruebas del servidor (xUnit: dominio, API por HTTP y rendimiento) y las del cliente
(Vitest: reglas, pantalla y revisión automática de accesibilidad con axe-core).

| Comando | Qué hace |
|---|---|
| `npm run test:server` | Solo servidor (46 pruebas, incluye las 2 de rendimiento). |
| `npm run test:client` | Solo cliente. |
| `npm run test:rendimiento` | Solo rendimiento, mostrando el p95 medido. |

Las pruebas de los 6 lotes de ejemplo fijan el reloj en 2026-11-19 05:30 (hora de Colombia).

## Ejecutar

1. Generar los tokens de la sesión simulada (solo ambiente Development, D-10) y guardarlos para el cliente:

   ```powershell
   dotnet run --project server/src/Aguacates.Api -- generar-tokens | Select-String '^VITE_' | ForEach-Object { $_.Line } | Out-File -Encoding ascii client/.env.development.local
   ```

   En PowerShell, `>` guarda en UTF-16 y Vite no lo lee; este comando guarda solo las líneas `VITE_` en ASCII. Reiniciar `npm run web` después de generarlos.

   Genera `VITE_TOKEN_JEFE_APLICACION` y `VITE_TOKEN_COORDINADOR_COSECHA` (finca LE, vigencia 12 h).

2. API en `http://localhost:5080`:

   ```bash
   npm run api
   ```

3. Cliente en `http://localhost:5173` (en otra terminal; hace proxy de `/api` hacia la API):

   ```bash
   npm run web
   ```

4. En la pantalla, elegir el rol en "Sesión simulada" e iniciar sesión.

Al ejecutar con el reloj real, los datos de ejemplo de noviembre ya cumplieron sus períodos: LE-04 sigue BLOQUEADO
y el resto aparece HABILITADO. Los estados del 19-nov a las 05:30 se verifican en las pruebas.

## API

| Método | Ruta | Rol | Notas |
|---|---|---|---|
| POST | `/api/v1/aplicaciones` | `JEFE_APLICACION` | Encabezado opcional `Idempotency-Key` (reintentos sin duplicados; misma clave con otros datos → 409). |
| GET | `/api/v1/lotes?estado=&pagina=&tamano=` | ambos | `tamano` máximo 50. |

Errores: 400 `{ "errores": [ { "campo", "mensaje" } ] }`, 401 sin token, 403 rol sin permiso,
404 lote fuera de la finca, 409 clave de idempotencia reutilizada, 500 mensaje genérico con `trace_id`.
Todas las respuestas llevan `Cache-Control: no-store`.

### Reglas de validación (iguales en cliente y servidor, D-12)

| Campo | Regla |
|---|---|
| `lote` | Obligatorio; debe existir en la finca de la sesión (si no, 404). |
| `producto` | Obligatorio; código del catálogo. |
| `cantidad` | Obligatoria, mayor que 0, máximo 2 decimales. |
| `cedula_aplicador` | Obligatoria, 6 a 10 dígitos. |
| `fecha_hora_fin` | Obligatoria, ISO 8601 con zona horaria; no futura (tolerancia de 2 min por reloj del celular) y como máximo 72 h antes del registro. |

La dosis por hectárea mayor que la máxima **no** es un error: se registra y el lote queda BLOQUEADO (D-11).

## Estructura

```text
server/
  src/Aguacates.Domain          Entidades (Lote, Aplicacion), reglas puras y cálculo de estado
  src/Aguacates.Application     CQRS (MediatR): RegistrarAplicacionCommand, ConsultarLotesQuery, validación, puertos
  src/Aguacates.Infrastructure  EF Core + SQLite, repositorios, catálogo, datos iniciales
  src/Aguacates.Api             Endpoints, JWT, middleware de errores, configuración (catálogo en appsettings.json)
  tests/Aguacates.Tests         Dominio, API por HTTP (WebApplicationFactory) y rendimiento
client/
  src/domain                    Tipos del contrato, catálogo, reglas de validación
  src/infrastructure            Cliente HTTP (interceptor), API, sesión en memoria, caché del último listado
  src/application               Hooks: lotes (offline y vigencia), registro (idempotencia)
  src/presentation              Pantalla y componentes
```
