# Registro de decisiones — DS-FS-20261119-7lzn
Inicio: 2026-12-12 14:03:56 · Fin de la Parte 1: 2026-12-12 15:00 · Fin: 2026-12-12 15:58:57

## Supuestos

| # | Supuesto | Por qué lo asumí | Qué cambiaría si es falso |
|---|---|---|---|
| S-01 | Los lotes LE-07 a LE-48 son sintéticos, de 4,10 ha cada uno, para sumar 196 ha con los 6 de ejemplo. | El enunciado da 48 lotes y 196 ha, pero solo detalla 6. | Se cargarían las áreas reales; la lógica no cambia. |
| S-02 | La zona horaria de negocio es `America/Bogota` (UTC−5, sin horario de verano). | Los datos están en hora de Colombia y la carencia se cuenta en días calendario. | Con fincas en otra zona, la zona sería un atributo de la finca. |
| S-03 | La regla de 72 h aplica solo al POST, no a los datos iniciales. | Los datos iniciales son históricos (p. ej., 25 de octubre). | No se podría reproducir el escenario de prueba. |
| S-04 | Una dosis igual a la máxima es válida; solo la mayor bloquea. | El glosario dice "mayor que la máxima". | Cambia el operador y los bordes de prueba. |
| S-05 | Con carencia de 0 días se puede cosechar desde las 00:00 del mismo día, sujeto al reingreso. | Aplicación directa de la regla de días calendario. | Cambia `cosecha_desde` de FUN-01 y FER-01. |
| S-06 | La fecha de cosecha de un lote es la más tardía entre fin de carencia y fin de reingreso de todas sus aplicaciones. | "Se cumplen la carencia y el reingreso de todas sus aplicaciones". | Cambiaría el cálculo del estado. |
| S-07 | El determinante es la aplicación con la fecha de cosecha más tardía (en empate, la de fin más reciente). Un lote sin aplicaciones está HABILITADO de forma explícita, sin determinante. | Definición de determinante del glosario. | Cambia solo el campo `determinante`. |
| S-08 | Un lote BLOQUEADO lo sigue estando aunque venzan carencia y reingreso; su determinante es la aplicación excedida más reciente. | Solo el laboratorio lo libera, fuera de esta funcionalidad. | Habría que modelar la liberación. |
| S-09 | Cada aplicación conserva las reglas del producto vigentes al registrarla; un cambio de catálogo no la recalcula. | La aplicación es un hecho inmutable. | Habría que recalcular fechas al cambiar el catálogo. |
| S-10 | "No futura" admite 2 minutos de tolerancia. | El reloj del celular puede ir adelantado y el formulario propone "ahora". | Se rechazarían envíos legítimos. |
| S-11 | La cédula enmascarada muestra los 4 últimos dígitos (`XXXX2877`). | Formato del contrato y de los registros de la v1. | Solo cambia la función de enmascarado. |
| S-12 | Misma `Idempotency-Key` con otros datos → 409. | El contrato no lo define. | Cambia el código en el middleware. |

## Decisiones

### D-01 .NET 8 + React con TypeScript
- **Tema:** stack
- **Contexto:** Tecnología aprobada y ejecutable localmente; esta funcionalidad la mantendrá el equipo del cliente.
- **Alternativas consideradas:** (a) .NET + React: el stack con el que se trabaja en el ambiente del cliente Grupo BIOS; tipado en ambos lados y `decimal` exacto para dosis. (b) Node/TypeScript de punta a punta: un solo lenguaje, pero no es el stack del cliente y los números son de punto flotante. (c) Python + React: rápido de escribir, ajeno al cliente.
- **Decisión:** (a).
- **Por qué:** Se recomienda trabajar con el stack que el cliente ya conoce; facilita el mantenimiento y la sustentación.
- **Consecuencias y trade-offs:** Dos lenguajes: las reglas de validación se escriben dos veces (D-12).
- **Dónde se ve:** `server/`, `client/`.

### D-02 SQLite local; SQL Server en TEST/PRD
- **Tema:** datos
- **Contexto:** Debe correr local sin instalar nada más. En el cliente, la API se despliega en IIS y la base de datos está en un servidor SQL Server dedicado; no se usa Docker.
- **Alternativas consideradas:** (a) SQL Server en Docker: igual al motor de producción, pero el cliente no usa Docker y exige instalarlo al evaluador. (b) SQL Server instalado localmente: fiel, pero requiere instalación y configuración. (c) EF InMemory: no prueba índices ni transacciones. (d) SQLite en archivo con EF Core.
- **Decisión:** (d) para local y pruebas; en TEST/PRD se cambia el proveedor y la cadena de conexión al servidor SQL Server, con la API en IIS.
- **Por qué:** Corre con `dotnet run`, permite medir rendimiento con índices reales y pasar a SQL Server solo cambia la configuración de EF Core.
- **Consecuencias y trade-offs:** Un solo escritor (D-16); `EnsureCreated` en vez de migraciones.
- **Dónde se ve:** `Infrastructure/DependencyInjection.cs`, `appsettings.json`.

### D-03 Arquitectura en 4 capas con CQRS
- **Tema:** arquitectura
- **Contexto:** Esta funcionalidad debe poder extenderse (mercado de destino) y la regla de estado, que falló en la v1, debe probarse aislada.
- **Alternativas consideradas:** (a) Un solo proyecto: más rápido, pero mezcla reglas con EF y HTTP. (b) MVC con servicios: conocido, pero la regla queda atada a la base. (c) Domain / Application / Infrastructure / Api con comandos y consultas (MediatR).
- **Decisión:** (c): `RegistrarAplicacionCommand` (escritura) y `ConsultarLotesQuery` (lectura). Application se organiza por funcionalidad (`Aplicaciones/`, `Lotes/`), cada una con sus DTO en una subcarpeta `Dtos/`.
- **Por qué:** La regla crítica queda en el dominio, probada sin base de datos; escritura y lectura tienen necesidades distintas.
- **Consecuencias y trade-offs:** Más archivos para dos endpoints. MediatR 12 (licencia libre), no la 13 (comercial).
- **Dónde se ve:** `server/src/*`.

### D-04 Estado calculado con todas las aplicaciones
- **Tema:** diseño
- **Contexto:** La v1 leía solo las 500 aplicaciones más recientes de la finca y perdió el acaricida de LE-09.
- **Alternativas consideradas:** (a) Ventana por cantidad (v1): incorrecta cuando sube el volumen. (b) Ventana por tiempo: depende de la carencia máxima del catálogo. (c) Tabla de estado por lote actualizada en cada POST: rápida, pero puede desincronizarse. (d) Fechas calculadas al registrar cada aplicación y máximo por lote sobre todas.
- **Decisión:** (d).
- **Por qué:** Ninguna aplicación puede quedar por fuera del cálculo.
- **Consecuencias y trade-offs:** Requiere índices para cumplir el rendimiento (D-15).
- **Dónde se ve:** `Domain/Aplicaciones/Aplicacion.cs`, `Domain/Lotes/CalculadoraEstadoLote.cs`.

### D-05 Fechas en UTC; carencia en días de Colombia
- **Tema:** datos
- **Contexto:** Desarrollo sospechaba de las fechas en UTC; la carencia se cuenta en días calendario.
- **Alternativas consideradas:** (a) Hora local del servidor: depende de su configuración. (b) Todo en UTC: los días UTC adelantan la cosecha 5 horas. (c) Guardar en UTC y contar los días en hora de Colombia.
- **Decisión:** (c), con el reloj inyectado (`TimeProvider`) para fijar la hora en pruebas.
- **Por qué:** Por experiencia, guardar en UTC evita errores al cambiar de servidor; el negocio piensa en días de la finca.
- **Consecuencias y trade-offs:** Conversión explícita en el dominio, cubierta con pruebas de medianoche.
- **Dónde se ve:** `Domain/Fechas/HoraColombia.cs`, `ReglasFitosanitarias.cs`.

### D-06 Ante la duda, no habilitar
- **Tema:** seguridad
- **Contexto:** La v1 mostraba HABILITADO cuando la fecha venía vacía y no avisaba la antigüedad del dato.
- **Alternativas consideradas:** (a) Regla de la v1: causa del incidente. (b) Estado siempre explícito desde el servidor y, en el cliente, sin verde de HABILITADO si el dato tiene más de 10 minutos o viene del caché.
- **Decisión:** (b), con el aviso "Datos desactualizados: no usar para asignar cuadrillas".
- **Por qué:** Se prefiere no habilitar a habilitar por error: una cosecha errada costó 2.840 kg.
- **Consecuencias y trade-offs:** Sin señal el coordinador ve el listado, pero sin confirmación de habilitado.
- **Dónde se ve:** `client/src/application/frescura.ts`, `EstadoBadge.tsx`.

### D-07 Sin señal: solo el último listado de lotes
- **Tema:** diseño
- **Contexto:** El coordinador debe seguir consultando sin señal; ningún dato personal puede quedar en el celular.
- **Alternativas consideradas:** (a) PWA con service worker: puede cachear respuestas con datos personales. (b) Guardar en `localStorage` solo el último listado de lotes, que no tiene datos personales.
- **Decisión:** (b).
- **Por qué:** Cubre el caso con el menor riesgo de privacidad.
- **Consecuencias y trade-offs:** Requiere haber cargado una vez; sin sincronización en segundo plano.
- **Dónde se ve:** `client/src/infrastructure/storage/lotesCache.ts`.

### D-08 Reintentos sin duplicados: Idempotency-Key
- **Tema:** patrón
- **Contexto:** Si un envío falla no se vuelve a digitar; las aplicaciones no se pueden borrar.
- **Alternativas consideradas:** (a) Reintentar sin control: duplicados. (b) Detectar duplicados por contenido: rechazaría aplicaciones legítimas iguales. (c) Clave generada por el cliente, con índice único en la base.
- **Decisión:** (c). El formulario fallido se conserva en memoria; si el usuario cambia datos, se genera una clave nueva.
- **Por qué:** Un registro por intento, también con reenvíos simultáneos.
- **Consecuencias y trade-offs:** Si se cierra la pestaña, el formulario se pierde (no se guarda la cédula en el celular).
- **Dónde se ve:** `RegistrarAplicacionCommand.cs`, `useRegistrarAplicacion.ts`.

### D-09 Datos personales (Ley 1581)
- **Tema:** seguridad
- **Contexto:** Celulares compartidos entre turnos; la cédula es dato personal.
- **Alternativas consideradas:** (a) Sesión en `localStorage`: queda para el siguiente turno. (b) Token y formulario solo en memoria, `Cache-Control: no-store` y cédula enmascarada en la API.
- **Decisión:** (b).
- **Por qué:** Nada personal queda en el celular, el navegador ni su caché.
- **Consecuencias y trade-offs:** Recargar la página pide iniciar sesión de nuevo.
- **Dónde se ve:** `Program.cs`, `sessionStore.ts`, `AplicacionDto.Enmascarar`.

### D-10 Sesión simulada con JWT
- **Tema:** seguridad
- **Contexto:** No hay proveedor real; el token trae usuario, rol y finca.
- **Alternativas consideradas:** (a) Encabezados sin firma: no valida nada. (b) JWT firmados con una llave local, validados igual que en producción.
- **Decisión:** (b), generados con `dotnet run -- generar-tokens` solo en Development.
- **Por qué:** La autorización por rol y finca es la misma que en producción.
- **Cómo entraría la identidad corporativa:** `AddJwtBearer` contra Microsoft Entra ID; rol como *app role* (JEFE_APLICACION, COORDINADOR_COSECHA) y finca como claim; MSAL en el cliente con el token en memoria.
- **Consecuencias y trade-offs:** La llave de desarrollo solo existe en `appsettings.Development.json`.
- **Dónde se ve:** `Seguridad/Sesion.cs`, `Program.cs`.

### D-11 La dosis excedida no es un error
- **Tema:** diseño
- **Contexto:** "Ya ocurrió: se registra igual y el lote queda BLOQUEADO".
- **Alternativas consideradas:** (a) Rechazar con 400: se pierde la trazabilidad y el lote no se bloquea. (b) Registrar con 201 y bloquear; el cliente advierte sin impedir el envío.
- **Decisión:** (b).
- **Por qué:** El registro es el control de riesgo.
- **Consecuencias y trade-offs:** Validación de formato y regla de negocio quedan separadas.
- **Dónde se ve:** `ReglasFitosanitarias.DosisExcedida`, `RegistroAplicacionForm.tsx`.

### D-12 Validación igual en las dos capas
- **Tema:** patrón
- **Contexto:** Validación coherente en cliente y servidor; errores por campo.
- **Alternativas consideradas:** (a) Generar el esquema del cliente desde el servidor: una fuente, más herramientas. (b) FluentValidation en el servidor y un módulo equivalente en el cliente, con pruebas en ambos.
- **Decisión:** (b). El servidor es la autoridad; sus errores se muestran en el mismo campo.
- **Por qué:** Cinco reglas simples no justifican generar código.
- **Consecuencias y trade-offs:** Si cambia una regla hay que tocar dos archivos (tabla en el README).
- **Dónde se ve:** `RegistrarAplicacionValidator`, `client/src/domain/validacionAplicacion.ts`.

### D-13 Respuestas genéricas según el contrato
- **Tema:** patrón
- **Contexto:** Se quiere una clase genérica para respuestas y lecturas, pero el contrato fija los formatos.
- **Alternativas consideradas:** (a) Sobre genérico `{ success, data, message }`: rompe el contrato. (b) `PagedResult<T>` para listados y `ErrorResponse` con `errores` por campo.
- **Decisión:** (b), con los mismos tipos en el cliente.
- **Por qué:** Reutilizable sin romper el contrato.
- **Consecuencias y trade-offs:** Los errores de negocio viajan como excepciones tipadas (D-14).
- **Dónde se ve:** `Application/Common/Contratos.cs`, `client/src/domain/types.ts`.

### D-14 Middleware de errores e interceptor HTTP
- **Tema:** patrón
- **Contexto:** Errores en el formato del contrato desde un solo lugar; el cliente adjunta el token en cada llamada.
- **Alternativas consideradas:** (a) `try/catch` en cada endpoint: repetido. (b) Middleware que traduce excepciones (400, 404, 409 y 500 genérico con `trace_id`, sin exponer mensajes internos); interceptor de axios con token, timeout de 10 s y errores tipados.
- **Decisión:** (b).
- **Por qué:** Un solo punto de traducción en cada capa.
- **Consecuencias y trade-offs:** El 500 es poco informativo para el usuario; se diagnostica con el `trace_id`.
- **Dónde se ve:** `Api/Middleware/ErrorHandlingMiddleware.cs`, `client/src/infrastructure/http/httpClient.ts`.

### D-15 Lectura del estado con consultas por rango
- **Tema:** rendimiento
- **Contexto:** La primera medición dio GET p95 = 462 ms con 40.000 aplicaciones (límite: 250 ms).
- **Alternativas consideradas:** (a) Tabla de estado precalculada: más código y riesgo de desfase. (b) Funciones propias de SQLite: no portables. (c) Dos pasos: máximo por lote con el índice, y luego solo las filas recientes que pueden decidir el estado.
- **Decisión:** (c). Resultado: GET p95 = 14 ms.
- **Por qué:** Sigue usando todas las aplicaciones y es LINQ portable a SQL Server.
- **Consecuencias y trade-offs:** Más índices; un lote sin aplicaciones recientes agranda el rango (sigue siendo correcto).
- **Dónde se ve:** `Repositorios.cs` (`ObtenerVigentesAsync`), `RendimientoTests`.

### D-16 Cola de escritura para SQLite
- **Tema:** rendimiento
- **Contexto:** La primera medición dio POST p95 = 2,2 s con 20 concurrentes: SQLite admite un solo escritor.
- **Alternativas consideradas:** (a) Subir el tiempo de espera: no baja la latencia. (b) Modo WAL y un semáforo de un solo escritor.
- **Decisión:** (b). Resultado: POST p95 = 36 ms.
- **Por qué:** Ordena las escrituras sin esperas por bloqueo.
- **Consecuencias y trade-offs:** Vale para una instancia y es propio de SQLite; en SQL Server se quita.
- **Dónde se ve:** `Repositorios.cs` (`AgregarAsync`), `DatosIniciales.cs`.

### D-17 Listado filtrado y paginado en memoria por finca
- **Tema:** diseño
- **Contexto:** El estado depende de la hora de la consulta, así que no se guarda.
- **Alternativas consideradas:** (a) Escribir la regla de estado también en SQL: duplica la regla crítica. (b) Calcular los 48 lotes con la regla del dominio y filtrar/paginar en memoria.
- **Decisión:** (b).
- **Por qué:** Una sola versión de la regla; una finca tiene decenas de lotes.
- **Consecuencias y trade-offs:** No escala a miles de lotes por finca (RIESGOS).
- **Dónde se ve:** `ConsultarLotesQuery.cs`.

### D-18 Lote de otra finca responde 404
- **Tema:** seguridad
- **Contexto:** Cada usuario opera solo su finca, que sale del token.
- **Alternativas consideradas:** (a) 403: revela que el lote existe. (b) 404, igual que un lote inexistente.
- **Decisión:** (b).
- **Por qué:** No da información de otras fincas.
- **Consecuencias y trade-offs:** Mensaje menos específico.
- **Dónde se ve:** `RegistrarAplicacionHandler`, prueba `Lote_que_no_es_de_la_finca_de_la_sesion_es_404`.

### D-19 Fechas de entrada con zona horaria obligatoria
- **Tema:** diseño
- **Contexto:** Una fecha sin zona se leería en la zona del servidor.
- **Alternativas consideradas:** (a) Asumir hora de Colombia: ambigüedad silenciosa. (b) Rechazar con 400 indicando el formato.
- **Decisión:** (b); las respuestas salen en hora de Colombia con offset.
- **Por qué:** Ninguna conversión implícita en el dato más sensible.
- **Consecuencias y trade-offs:** El cliente siempre envía el offset.
- **Dónde se ve:** `RegistrarAplicacionCommand.TryParseFecha`.

### D-20 Aplicaciones inmutables
- **Tema:** datos
- **Contexto:** Una aplicación no se modifica ni se elimina.
- **Alternativas consideradas:** (a) Solo no exponer edición. (b) Además, entidad sin setters públicos y `SaveChanges` que rechaza cambios. (c) Triggers en la base.
- **Decisión:** (b); (c) recomendado en SQL Server.
- **Por qué:** Protege ante errores de código sin depender del motor.
- **Consecuencias y trade-offs:** No protege contra scripts directos a la base.
- **Dónde se ve:** `Aplicacion.cs`, `AppDbContext.SaveChangesAsync`.

### D-21 Cliente: Vite, react-hook-form, axios y Tailwind, sin librería de componentes
- **Tema:** stack
- **Contexto:** Celular de 360 × 800 al aire libre, WCAG 2.2 AA.
- **Alternativas consideradas:** (a) Librería de componentes: más peso y menos control de accesibilidad. (b) HTML semántico con Tailwind.
- **Decisión:** (b): etiquetas visibles, `aria-invalid` y `aria-describedby` por campo, foco al primer error, `aria-live` para estados, objetivos de 44 px, estado con texto además de color, `lang="es"`.
- **Por qué:** Cumple AA y pesa poco con señal débil.
- **Consecuencias y trade-offs:** Diseño visual básico.
- **Dónde se ve:** `client/src/presentation/`.

### D-22 Pruebas de integración y verificación no funcional
- **Tema:** pruebas
- **Contexto:** Las reglas clave dependen de la base, del reloj y del HTTP; se pide medir rendimiento y revisar accesibilidad.
- **Alternativas consideradas:** (a) Unitarias con mocks: no prueban índices ni el contrato. (b) `WebApplicationFactory` con SQLite real y reloj fijo. (c) k6 o Playwright: más reales, otras herramientas. (d) Rendimiento como prueba xUnit y axe-core en Vitest.
- **Decisión:** (b) y (d), todo con `npm test`.
- **Por qué:** Corren sin instalar nada más.
- **Consecuencias y trade-offs:** Medición sin red real; axe en jsdom no evalúa contraste.
- **Dónde se ve:** `server/tests`, `client/src/**/*.test.ts(x)`.

### D-23 Uso de IA
- **Tema:** proceso
- **Contexto:** El uso de IA está permitido; cada decisión debe poder defenderse.
- **Alternativas consideradas:** (a) Sin IA: no alcanza el tiempo. (b) IA como apoyo: yo defino contexto y decisiones, la IA propone e implementa, y yo reviso.
- **Decisión:** (b). Yo definí stack, arquitectura, fechas en UTC, idempotencia, respuestas genéricas, middleware e interceptor. La IA implementó y midió. En la revisión pedí: justificaciones breves frente a alternativas, comentarios en español, "esta funcionalidad" en vez de "corte", DTO por funcionalidad en `Dtos/` y reordenar los commits (cliente después del servidor). Recorrí con la IA el dominio, los handlers y la lectura por rangos.
- **Por qué:** Permite cubrir las tres partes sin delegar las decisiones.
- **Consecuencias y trade-offs:** El código se escribió más rápido de lo que se revisó; la revisión continúa para la sustentación.
- **Dónde se ve:** este registro e historia de commits.

## Qué probé y qué no

**Probé (automático, `npm test`):**
- Los 6 lotes de ejemplo al 2026-11-19 05:30 y sus bordes: medianoche de carencia, fin de reingreso, dosis igual a la máxima, bloqueo permanente, días de Colombia frente a UTC y el caso LE-09.
- API: 400 por campo, 401, 403, 404, 409, idempotencia, filtro, paginación, aislamiento por finca, `no-store`, inmutabilidad y regresión con 600 aplicaciones posteriores.
- Cliente: validación, formulario, reintento con la misma clave y clave nueva si cambian los datos, vigencia de 10 minutos, caché sin datos personales y axe sin violaciones.

**Medí (`npm run test:rendimiento`):** GET p95 = 14 ms con 40.000 aplicaciones; POST p95 = 36 ms con 20 concurrentes.

**Probé a mano:**
- La API levantada con curl (registro, enmascarado, `no-store`, 403 del coordinador).
- La pantalla en el navegador contra la API, en modo móvil 360 × 800: formulario vacío con errores por campo y foco en el primero; registro de FUN-01 en LE-02 con cédula enmascarada y el lote en RESTRINGIDO; dosis mayor que la máxima con advertencia y el lote en BLOQUEADO; API detenida con el listado del caché sin verde y el aviso de datos desactualizados. Todo funcionó.

**No probé:** contraste de color, lector de pantalla, Edge, Firefox y un Android real; rendimiento con SQL Server y red real.

## Lo que dejé fuera y por qué

- **Liberación de lotes BLOQUEADO:** fuera de esta funcionalidad según el enunciado.
- **Migraciones de EF Core:** `EnsureCreated` basta en local.
- **Cifrado de la cédula en la base:** registrado en RIESGOS.
- **PWA con service worker:** riesgo de guardar datos personales (D-07).
- **Pruebas E2E con navegador.**

## Si tuviera más tiempo

1. Un diseño visual más trabajado de la pantalla.
2. Playwright + axe en Chrome, Edge y Firefox a 360 × 800, incluido el contraste.
3. SQL Server con migraciones, triggers de inmutabilidad y cifrado de la cédula.
4. Entra ID real (D-10).
5. Prueba de carga con k6 sobre la API levantada.
