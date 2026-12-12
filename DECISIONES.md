# Registro de decisiones — DS-FS-20261119-7lzn
Inicio: 2026-12-12 14:03:56 · Fin de la Parte 1: 2026-12-12 15:00 · Fin: <hora>

## Supuestos
| # | Supuesto | Por qué lo asumí | Qué cambiaría si es falso |
|---|---|---|---|
| S-01 | Los lotes LE-07 a LE-48 se generan como datos sintéticos, con áreas que suman 196 ha junto con LE-01 a LE-06. | El enunciado indica 48 lotes y 196 ha, pero solo detalla 6. | Se cargarían las áreas reales desde el maestro de lotes; la lógica no cambia. |
| S-02 | La zona horaria de negocio es `America/Bogota` (UTC-5, sin horario de verano) y los días de carencia se cuentan en días calendario de esa zona. | El glosario define la carencia en días calendario y los datos están en hora de Colombia. | Si hubiera fincas en otra zona, la zona se volvería atributo de la finca. |
| S-03 | La regla "no futura y como máximo 72 h antes del registro" aplica solo al POST, no a los datos iniciales de la sección 4.1. | Los datos iniciales son históricos (p. ej., 2026-10-25) y deben cargarse para calcular estados. | Habría que rechazar la carga histórica, lo que haría imposible reproducir el escenario de prueba. |
| S-04 | Una dosis por hectárea igual a la máxima es válida; solo la estrictamente mayor bloquea el lote. | El glosario dice "mayor que la máxima". | Cambiaría el operador de comparación y los casos borde de prueba. |
| S-05 | Con carencia de 0 días, la cosecha está permitida desde las 00:00 del mismo día de la aplicación, sujeta al período de reingreso. | Aplicación directa de la regla de días calendario del glosario. | Cambiaría el cálculo de `cosecha_desde` para FUN-01 y FER-01. |
| S-06 | La fecha desde la que se puede cosechar es el máximo entre el fin de la carencia y el fin del reingreso, sobre todas las aplicaciones del lote. | El glosario exige cumplir carencia y reingreso de todas las aplicaciones. | El determinante podría elegirse de otra forma. |
| S-07 | El determinante es la aplicación con la fecha de cosecha permitida más tardía; en empate, la de fin más reciente. Un lote sin aplicaciones no tiene determinante y está HABILITADO de forma explícita (no por ausencia de dato). | El glosario define el determinante como la aplicación que fija la fecha de cosecha. | Cambiaría el campo `determinante` de la respuesta, no el estado. |
| S-08 | Un lote BLOQUEADO lo sigue estando aunque hayan vencido carencia y reingreso, porque solo el laboratorio lo libera (fuera de este corte). | El glosario dice "hasta que el laboratorio lo libere". | Habría que modelar la liberación como un evento adicional. |
| S-09 | La cédula enmascarada muestra siempre los 4 últimos dígitos (`XXXX2877`). | Formato del contrato y de los registros de la v1. | Solo cambiaría la función de enmascarado. |
| S-10 | En un lote BLOQUEADO, el determinante es la aplicación con dosis excedida más reciente. | Es la que impide cosechar, aunque no fije la fecha. | Cambiaría solo el campo `determinante` de los lotes bloqueados. |
| S-11 | Las fechas del catálogo y de las aplicaciones registradas no cambian si el agrónomo modifica el catálogo: cada aplicación conserva las reglas vigentes al registrarla. | Trazabilidad: la aplicación es un hecho inmutable. | Habría que recalcular las fechas derivadas al cambiar el catálogo. |
| S-12 | Se admite una tolerancia de 2 minutos en "no futura" por diferencias de reloj de los celulares. | El cliente propone "ahora" por defecto y los relojes no están sincronizados. | Se rechazaría el envío con el reloj del celular adelantado unos segundos. |

## Decisiones
### D-01 Stack tecnológico alineado con IAS
- **Tema:** stack
- **Contexto:** La tecnología es libre entre las aprobadas por IAS y debe ejecutarse localmente; la solución será sustentada y extendida por otros desarrolladores de la empresa.
- **Alternativas consideradas:**
  - .NET 8 Web API + React 18/Vite/TypeScript: es el stack de los proyectos actuales de IAS (CreacionItems, PasaporteBioseguridad, PortalCapacitaciones); el equipo lo conoce. Contra: más ceremonia que un stack de script.
  - Node.js (Express/Nest) full TypeScript: permite compartir esquemas de validación entre cliente y servidor. Contra: se aleja del stack de backend de la empresa y aumenta el costo de mantenimiento para el equipo.
- **Decisión:** .NET 8 (ASP.NET Core) para la API y React 18 + Vite + TypeScript para el cliente.
- **Por qué:** Mantenibilidad: quien extienda el corte (GUIA-EXTENSION.md) trabajará sobre el stack que ya usa la empresa.
- **Consecuencias y trade-offs:** Las reglas de validación se duplican en C# y TypeScript; se mitiga con una tabla única de reglas documentada y pruebas en ambas capas.
- **Dónde se ve:** `server/`, `client/`.

### D-02 Persistencia: SQLite en local, SQL Server en TEST/PRD
- **Tema:** datos
- **Contexto:** La solución debe ejecutarse localmente y ser evaluada por terceros; IAS usa SQL Server en sus ambientes.
- **Alternativas consideradas:**
  - SQL Server en Docker: fiel a producción. Contra: exige Docker al evaluador y consume tiempo de configuración.
  - SQLite con EF Core: cero instalación, archivo local, mismas consultas LINQ. Contra: tipos de fecha más limitados (no traduce comparaciones de `DateTimeOffset`).
  - Base en memoria de EF: rápida. Contra: no valida índices ni comportamiento relacional real.
- **Decisión:** EF Core 8 con SQLite para ejecución local y pruebas; en TEST/PRD se usaría SQL Server cambiando solo el proveedor y la cadena de conexión.
- **Por qué:** Ejecutable localmente sin dependencias externas, con un motor relacional real que permite medir rendimiento con índices.
- **Consecuencias y trade-offs:** Las fechas se guardan como `DateTime` UTC (ver D-05); la medición de rendimiento en SQLite no es idéntica a SQL Server, pero es representativa en volumen (40.000 aplicaciones).
- **Dónde se ve:** `server/src/*.Infrastructure`, `appsettings.json`.

### D-03 Arquitectura en 4 capas (como Codigo_Barras_PIC) con CQRS
- **Tema:** arquitectura
- **Contexto:** El corte será extendido por otros desarrolladores (mercado de destino, carencias por mercado) y debe ser reconocible para el equipo de IAS.
- **Alternativas consideradas:**
  - Un solo proyecto con carpetas: más rápido de construir. Contra: nada impide que el dominio dependa de EF o de HTTP.
  - Capas Domain / Application / Infrastructure / API (estructura de Codigo_Barras_PIC): dependencias hacia el dominio, reglas testeables sin base de datos. Contra: más proyectos y ceremonia.
  - Vertical slices sin capas: cohesión por caso de uso. Contra: se aleja de la convención del equipo.
- **Decisión:** 4 capas: Domain (entidades y motor de reglas puro), Application (comandos y consultas CQRS, validación, puertos), Infrastructure (EF Core, repositorios), API (endpoints, middleware, autenticación). CQRS con MediatR: `RegistrarAplicacionCommand` (escritura) y `ConsultarLotesQuery` (lectura).
- **Por qué:** El cálculo de estado es la regla crítica del negocio (causa del incidente); aislarlo en Domain permite probarlo con los 6 lotes sin infraestructura. Escritura y lectura tienen necesidades distintas (validación e idempotencia frente a paginación y rendimiento).
- **Consecuencias y trade-offs:** Más archivos para dos endpoints. Se usa MediatR 12.x (licencia Apache, igual que en CreacionItems) y no la 13+, que cambió a licencia comercial.
- **Dónde se ve:** `server/src/*`.

### D-04 Cálculo del estado sobre todas las aplicaciones, con fechas precalculadas al registrar
- **Tema:** rendimiento
- **Contexto:** La v1 calculaba el estado con las 500 aplicaciones más recientes de la finca y omitió el acaricida de LE-09 (causa del incidente). El GET debe cumplir p95 ≤ 250 ms con 40.000 aplicaciones.
- **Alternativas consideradas:**
  - Ventana por cantidad (v1): rápida. Contra: incorrecta cuando sube el volumen (69 aplicaciones/día cubren solo ~7 días y la carencia máxima es 21).
  - Ventana por tiempo según la carencia máxima del catálogo: correcta hoy. Contra: el bloqueo por dosis no vence, y un cambio de catálogo exige recalcular la ventana.
  - Tabla de proyección de estado por lote actualizada en cada POST: lectura O(1). Contra: más complejidad, riesgo de desincronización y concurrencia por lote.
  - Guardar en cada aplicación su `cosecha_desde`, `reingreso_hasta` y si excedió la dosis (inmutables), y agregar por lote con índice: correcta y simple.
- **Decisión:** La última. Al registrar se guarda una copia de las reglas del producto (dosis máxima, carencia, reingreso) y las fechas calculadas; el GET agrega por lote sobre todas sus aplicaciones con un índice por lote.
- **Por qué:** Corrección primero (no hay ventana que pueda dejar fuera una aplicación) con un costo bajo: ~670 aplicaciones por lote.
- **Consecuencias y trade-offs:** Si el agrónomo cambia el catálogo, las aplicaciones ya registradas conservan las reglas vigentes al aplicarlas (trazabilidad). Una tabla de proyección queda como optimización futura.
- **Dónde se ve:** `Domain` (motor de estado), `Infrastructure` (índice), prueba de rendimiento.

### D-05 Fechas: guardar en UTC, calcular días calendario en hora de Colombia
- **Tema:** datos
- **Contexto:** Desarrollo sospecha de las fechas en UTC; la carencia se cuenta en días calendario y la operación está en Colombia.
- **Alternativas consideradas:**
  - Guardar y calcular en hora local: simple. Contra: depende de la zona del servidor; por experiencia en IAS, los servidores con zona distinta generan errores de cálculo.
  - Guardar y calcular todo en UTC: uniforme. Contra: los días calendario UTC adelantan la cosecha 5 horas (aplicación del 3-nov a las 10:00 → habilitaría desde el 9-nov a las 19:00 en vez del 10-nov a las 00:00).
  - Guardar en UTC y calcular días calendario en `America/Bogota`.
- **Decisión:** La tercera. La API recibe y devuelve ISO 8601 con offset; el reloj se inyecta (`TimeProvider`) para pruebas deterministas.
- **Por qué:** UTC evita ambigüedades de almacenamiento y de zona del servidor; la regla de negocio se expresa en el calendario de la finca.
- **Consecuencias y trade-offs:** Hay que convertir explícitamente en el dominio; se cubre con pruebas de borde a medianoche.
- **Dónde se ve:** `Domain` (cálculo de fechas), pruebas.

### D-06 Fallar cerrado ante datos ausentes o vencidos
- **Tema:** seguridad
- **Contexto:** La v1 interpretó `cosecha_desde = null` como HABILITADO y mostró un estado de otro turno sin advertir su antigüedad.
- **Alternativas consideradas:**
  - Mantener la regla de la v1 (null o fecha pasada = habilitado): simple. Contra: es la causa del incidente.
  - El servidor devuelve siempre un estado explícito y el cliente no muestra HABILITADO si el dato tiene más de 10 minutos.
- **Decisión:** La segunda. El cliente nunca deduce el estado de una fecha nula; con datos de más de 10 minutos muestra el listado como "Datos desactualizados: no usar para asignar cuadrillas", sin el indicador verde de habilitado.
- **Por qué:** Requisito de vigencia y riesgo de exportación: una cosecha errada cuesta el lote completo (2.840 kg retenidos).
- **Consecuencias y trade-offs:** Sin señal, el coordinador ve información pero no la confirmación de habilitado; se prefiere el falso negativo al falso positivo.
- **Dónde se ve:** Respuesta `EstadoLote`, pantalla de lotes.

### D-07 Consulta sin conexión: solo el último listado de lotes
- **Tema:** diseño
- **Contexto:** La señal es intermitente y el coordinador debe seguir consultando lo que ya cargó; ningún dato personal puede quedar en el celular.
- **Alternativas consideradas:**
  - PWA completa con service worker que cachea respuestas: robusta. Contra: el caché HTTP puede guardar respuestas con datos personales y es difícil de controlar.
  - Guardar en almacenamiento local solo el último listado de lotes (sin datos personales) con su `calculado_en`.
- **Decisión:** La segunda: ante cualquier fallo de red o timeout de 10 s se muestra el último listado guardado con su antigüedad, sujeto a D-06.
- **Por qué:** Cubre el caso de uso con el menor riesgo de privacidad; el listado de lotes no contiene datos personales.
- **Consecuencias y trade-offs:** No funciona sin haber cargado al menos una vez; no hay sincronización en segundo plano.
- **Dónde se ve:** Cliente, capa de infraestructura de lotes.

### D-08 Reintento sin redigitar y sin duplicados: Idempotency-Key
- **Tema:** patrón
- **Contexto:** Si un envío falla no se vuelve a digitar; los registros de la v1 muestran reintentos automáticos sin señal (cel-03), que pueden duplicar aplicaciones inmutables.
- **Alternativas consideradas:**
  - Reintentar sin control: simple. Contra: duplicados que no se pueden borrar (trazabilidad).
  - Detectar duplicados por contenido (lote, producto, fin): sin cambios de contrato. Contra: puede rechazar dos aplicaciones legítimas idénticas.
  - Encabezado `Idempotency-Key` generado por el cliente al crear el formulario.
- **Decisión:** `Idempotency-Key` con restricción única en base de datos; repetir la clave devuelve la aplicación ya creada. El formulario fallido se conserva en memoria (no en almacenamiento) para reintentar.
- **Por qué:** Garantiza un único registro por intento del usuario sin falsos positivos.
- **Consecuencias y trade-offs:** Agrega un encabezado al contrato (compatible). Si se cierra la pestaña, el formulario se pierde: se acepta para no guardar la cédula en el celular.
- **Dónde se ve:** Comando de registro, cliente HTTP, formulario.

### D-09 Protección de datos personales (Ley 1581)
- **Tema:** seguridad
- **Contexto:** Los celulares se comparten entre turnos; la cédula del aplicador es un dato personal.
- **Alternativas consideradas:**
  - Guardar sesión y datos en `localStorage` (patrón de CreacionItems): sesión persistente. Contra: datos personales y tokens quedan para el siguiente turno.
  - Token y formulario solo en memoria, respuestas con `Cache-Control: no-store`, cédula enmascarada en API y registros.
- **Decisión:** La segunda; al cerrar sesión o recibir 401 se limpia todo lo que esté en memoria; el caché de lotes no contiene datos personales.
- **Por qué:** Cumple el requisito de no dejar datos personales en el celular, el navegador ni su caché.
- **Consecuencias y trade-offs:** Recargar la página exige iniciar sesión de nuevo.
- **Dónde se ve:** Middleware y encabezados de la API, interceptor y almacenamiento del cliente.

### D-10 Sesión simulada con JWT; Entra ID en TEST/PRD
- **Tema:** seguridad
- **Contexto:** No se integra un proveedor real; el token identifica usuario, rol y finca.
- **Alternativas consideradas:**
  - Encabezados sin firma (`X-User`, `X-Role`): trivial. Contra: no ejerce la validación real de tokens.
  - JWT firmados localmente con la misma validación `JwtBearer` que usaría producción.
- **Decisión:** JWT de desarrollo firmados con una llave local (solo ambiente Development); en TEST/PRD, Microsoft Entra ID (ya usado por IAS vía Azure.Identity y Microsoft Graph): app roles `JEFE_APLICACION` y `COORDINADOR_COSECHA`, y la finca como claim (atributo de usuario o grupo).
- **Por qué:** El código de autorización (rol y finca) es el mismo en ambos ambientes; solo cambia el emisor.
- **Consecuencias y trade-offs:** Los tokens de desarrollo no deben existir fuera de Development.
- **Dónde se ve:** Configuración de autenticación de la API, README.

### D-11 La dosis excedida no es un error de validación
- **Tema:** diseño
- **Contexto:** El glosario dice que una aplicación con dosis mayor a la máxima "ya ocurrió: se registra igual y el lote queda BLOQUEADO".
- **Alternativas consideradas:**
  - Rechazar con 400: evita datos "malos". Contra: pierde la trazabilidad de un hecho real y deja el lote sin bloquear.
  - Registrar con 201 y bloquear el lote; el cliente advierte antes de enviar sin impedirlo.
- **Decisión:** La segunda.
- **Por qué:** La trazabilidad y el bloqueo son el control de riesgo; rechazar el registro lo anularía.
- **Consecuencias y trade-offs:** La validación (formato, rangos, 72 h) y la regla de negocio (bloqueo) quedan separadas explícitamente.
- **Dónde se ve:** Motor de estado, formulario.

### D-12 Validación coherente en cliente y servidor
- **Tema:** patrón
- **Contexto:** Los errores deben indicar qué campo corregir y la validación debe coincidir en ambas capas.
- **Alternativas consideradas:**
  - Compartir esquemas generando TypeScript desde C#: una sola fuente. Contra: herramienta adicional y tiempo.
  - FluentValidation en el servidor (como en IAS) y un esquema equivalente en el cliente, con una tabla de reglas documentada y pruebas en ambas capas.
- **Decisión:** La segunda. El servidor es la autoridad; el cliente valida para la experiencia de uso y muestra los errores del servidor por campo.
- **Por qué:** Menor costo y convención del equipo.
- **Consecuencias y trade-offs:** Riesgo de divergencia, mitigado con pruebas sobre los mismos casos.
- **Dónde se ve:** Validador del comando, esquema del formulario, README.

### D-13 Respuestas genéricas que respetan el contrato
- **Tema:** patrón
- **Contexto:** Se quiere una clase genérica de respuestas como en CreacionItems (`StatusResponse<T>`), pero el contrato fija respuestas exactas (201 con Aplicacion, 400 con `errores`, GET con `items`, `pagina`, `tamano`, `total`, `calculado_en`).
- **Alternativas consideradas:**
  - Envolver todo en `StatusResponse<T>`: consistencia con CreacionItems. Contra: rompe el contrato dado.
  - Genéricos alineados al contrato: `PagedResult<T>` para listados y `ErrorResponse` con `errores` para validación.
  - Agregar un `Result<T>` interno entre handlers y endpoints: evita excepciones en el flujo. Contra: más código en cada endpoint para dos casos de uso.
- **Decisión:** `PagedResult<T>` y `ErrorResponse`; los errores de negocio viajan como excepciones tipadas (`ValidacionException`, `NoEncontradoException`, `ConflictoIdempotenciaException`) que el middleware traduce (D-14). Se descartó `Result<T>` por tiempo y porque el middleware centraliza la traducción. El cliente usa los mismos tipos (`PagedResult<T>`, `CampoError`).
- **Por qué:** Reutilización sin violar el contrato.
- **Consecuencias y trade-offs:** Difiere de la convención de CreacionItems; se justifica por el contrato.
- **Dónde se ve:** `Application/Common`, `client/src/infrastructure/http`.

### D-14 Middleware de errores e interceptor HTTP
- **Tema:** seguridad
- **Contexto:** CreacionItems tiene un middleware de errores y un interceptor de axios; el middleware actual devuelve `exception.Message` y la excepción interna al cliente, y el interceptor guarda el usuario en `localStorage`.
- **Alternativas consideradas:**
  - Copiar los de CreacionItems: rápido. Contra: filtran detalles internos y dejan datos en el celular.
  - Reutilizar el patrón corrigiéndolo.
- **Decisión:** Middleware que traduce validación → 400 `errores`, no encontrado → 404, acceso denegado → 403 y cualquier otra excepción → 500 con mensaje genérico y `traceId` (el detalle solo en el log, con cédula enmascarada). Interceptor que agrega Bearer, `Idempotency-Key` y timeout de 10 s, traduce errores y limpia la sesión en memoria ante 401.
- **Por qué:** Mantiene la convención del equipo y corrige los riesgos de seguridad y privacidad.
- **Consecuencias y trade-offs:** Los mensajes de 500 son menos informativos para el usuario; el diagnóstico se hace con el `traceId`.
- **Dónde se ve:** `server/src/*.Api/Middleware`, `client/src/infrastructure/http`.

### D-15 Lectura del estado en dos pasos con consultas por rango (guiado por la medición)
- **Tema:** rendimiento
- **Contexto:** La primera versión (JOIN contra un GROUP BY por lote) midió p95 = 462 ms con 60 lotes y 40.000 aplicaciones, por encima de los 250 ms exigidos.
- **Alternativas consideradas:**
  - Tabla de proyección por lote actualizada en el POST: lectura trivial. Contra: concurrencia por lote y riesgo de desincronización; más código.
  - Funciones propias de SQLite (columnas "bare" con MAX): rápidas. Contra: no portables a SQL Server.
  - Dos pasos: (1) MAX por lote con subconsultas correlacionadas sobre el índice (búsquedas puntuales, 3 ms); (2) traer solo filas desde el menor de esos máximos, más las de dosis excedida, con tres consultas por rango unidas por UNION; el filtro exacto por lote se hace en memoria.
- **Decisión:** Dos pasos. Se encontraron y corrigieron dos causas medidas: un OR entre condiciones obligaba a recorrer todo el índice de la finca, y una columna booleana sin comparación explícita (`DosisExcedida`) no se usaba como clave de índice en SQLite (se compara con un parámetro).
- **Por qué:** Mantiene la corrección (todas las aplicaciones participan en el MAX, sin ventana) y es LINQ portable. Resultado medido: p95 = 14 ms.
- **Consecuencias y trade-offs:** Si un lote no tiene aplicaciones recientes, el rango del paso 2 crece (sigue siendo correcto, solo más lento). Índices adicionales encarecen un poco la escritura.
- **Dónde se ve:** `Infrastructure/Persistencia/Repositorios.cs` (`ObtenerVigentesAsync`), `AppDbContext.cs`, `tests/.../Rendimiento`.

### D-16 Escrituras en SQLite: WAL y cola en proceso
- **Tema:** rendimiento
- **Contexto:** 20 POST concurrentes midieron p95 = 2,2 s: SQLite admite un solo escritor y los reintentos por `SQLITE_BUSY` tienen esperas largas.
- **Alternativas consideradas:**
  - Subir el timeout de bloqueo: no reduce la espera.
  - Modo WAL (lectores no bloquean al escritor) y un `SemaphoreSlim` que encola las escrituras dentro del proceso.
  - Cambiar a SQL Server localmente: resuelve con bloqueo por fila. Contra: D-02.
- **Decisión:** WAL + cola en proceso. Resultado medido: p95 = 36 ms con 20 concurrentes.
- **Por qué:** Es la limitación propia del motor local; en TEST/PRD (SQL Server) la cola no es necesaria.
- **Consecuencias y trade-offs:** La cola solo funciona con una instancia de la API (aceptable con SQLite, que tampoco escala horizontalmente).
- **Dónde se ve:** `Repositorios.cs` (`AgregarAsync`), `DatosIniciales.cs`.

### D-17 Misma clave de idempotencia con otros datos: 409, y el cliente rota la clave
- **Tema:** patrón
- **Contexto:** Tras un fallo de red el usuario puede corregir un dato antes de reintentar; reutilizar la clave devolvería una aplicación distinta a la digitada.
- **Alternativas consideradas:**
  - Devolver siempre la aplicación previa: oculta que los datos cambiaron.
  - Responder 409 si el cuerpo difiere y que el cliente genere una clave nueva cuando el formulario cambia.
- **Decisión:** La segunda. Encontrado al integrar cliente y servidor; cubierto con pruebas en ambas capas.
- **Por qué:** La clave identifica un intento concreto; datos distintos son un intento distinto.
- **Consecuencias y trade-offs:** Agrega el código 409 al contrato.
- **Dónde se ve:** `RegistrarAplicacionHandler`, `client/src/application/useRegistrarAplicacion.ts`.

### D-18 Fechas de entrada con zona horaria obligatoria y JSON snake_case
- **Tema:** diseño
- **Contexto:** Una fecha sin zona (`2026-11-19T05:00:00`) se interpretaría en la zona del servidor, que en la v1 era UTC.
- **Alternativas consideradas:**
  - Asumir hora de Colombia si no viene zona: cómodo. Contra: ambigüedad silenciosa.
  - Rechazar con 400 indicando el formato.
- **Decisión:** Rechazar; la API responde fechas en hora de Colombia con offset explícito. Nombres JSON en snake_case como el contrato (`JsonNamingPolicy.SnakeCaseLower`).
- **Por qué:** Las fechas son el corazón del cálculo; ninguna conversión implícita.
- **Consecuencias y trade-offs:** El cliente debe enviar el offset (lo hace al convertir el campo de fecha).
- **Dónde se ve:** `RegistrarAplicacionCommand.TryParseFecha`, `Program.cs`.

### D-19 Lote de otra finca responde 404, no 403
- **Tema:** seguridad
- **Contexto:** Cada usuario solo opera su finca; la finca sale del token, nunca del cuerpo ni de la consulta.
- **Alternativas consideradas:**
  - 403 para lotes de otra finca: más explícito. Contra: revela que el lote existe.
  - 404, igual que un lote inexistente (lo que dice el contrato).
- **Decisión:** 404. Política global que exige el claim `finca` en todas las rutas.
- **Por qué:** No filtrar información de otras fincas.
- **Consecuencias y trade-offs:** Mensaje menos específico para el usuario.
- **Dónde se ve:** `RegistrarAplicacionHandler`, `Program.cs` (política de respaldo).

### D-20 Filtrado y paginación del listado en memoria por finca
- **Tema:** rendimiento
- **Contexto:** El estado depende de "ahora", así que no se puede guardar; filtrar por estado en SQL exigiría repetir la regla en la consulta.
- **Alternativas consideradas:**
  - Expresar la regla de estado en SQL con el parámetro "ahora": paginación en base de datos. Contra: la regla queda duplicada en dos lenguajes.
  - Calcular los estados de todos los lotes de la finca (decenas) con la regla del dominio y filtrar/paginar en memoria.
- **Decisión:** La segunda; la parte pesada (40.000 aplicaciones) sí se reduce en la base de datos (D-15).
- **Por qué:** Una sola implementación de la regla crítica; 48 a 60 lotes por finca es un volumen pequeño.
- **Consecuencias y trade-offs:** No escala a miles de lotes por finca (registrado en RIESGOS.md).
- **Dónde se ve:** `ConsultarLotesHandler`.

### D-21 Inmutabilidad de las aplicaciones en la capa de persistencia
- **Tema:** datos
- **Contexto:** Trazabilidad: una aplicación no se modifica ni se elimina.
- **Alternativas consideradas:**
  - Solo no exponer endpoints de edición: frágil ante código futuro.
  - Entidad sin setters públicos y `SaveChangesAsync` que rechaza modificaciones o borrados de aplicaciones.
  - Triggers o permisos de base de datos: la protección más fuerte. Contra: específicos del motor.
- **Decisión:** La segunda en este corte; triggers/permisos recomendados para SQL Server.
- **Por qué:** Protege contra errores de programación sin depender del motor.
- **Consecuencias y trade-offs:** No protege contra acceso directo a la base de datos.
- **Dónde se ve:** `Aplicacion.cs`, `AppDbContext.SaveChangesAsync`, prueba `Las_aplicaciones_no_se_modifican`.

### D-22 Estrategia de pruebas y verificación no funcional
- **Tema:** pruebas
- **Contexto:** La sección 7 exige pruebas con un solo comando, una medición de rendimiento y una revisión automática de accesibilidad.
- **Alternativas consideradas:**
  - Pruebas E2E con navegador (Playwright): más realistas. Contra: instalación de navegadores y tiempo.
  - Dominio puro + API por HTTP en memoria (WebApplicationFactory con SQLite real y reloj fijo) + cliente con Vitest/Testing Library + axe-core en jsdom.
  - k6 o NBomber para rendimiento: más completos. Contra: herramienta externa.
- **Decisión:** La segunda y medición de rendimiento como prueba xUnit (`npm test` en la raíz ejecuta todo).
- **Por qué:** Ejecutable por el evaluador sin instalar nada adicional.
- **Consecuencias y trade-offs:** Qué se probó y qué no: ver "Lo que dejé fuera". La medición excluye la red (servidor en memoria) y usa compilación Debug.
- **Dónde se ve:** `server/tests`, `client/src/**/*.test.ts(x)`, `package.json`.

### D-23 Uso de IA y trabajo en paralelo
- **Tema:** proceso
- **Contexto:** 120 minutos para tres partes; el uso de IA está permitido.
- **Alternativas consideradas:**
  - Construir todo en secuencia: más control. Contra: no alcanza el tiempo.
  - Fijar primero las decisiones y el contrato, y construir cliente y servidor en paralelo con asistentes de IA, revisando e integrando cada entrega.
- **Decisión:** La segunda; cada entrega se verificó con pruebas y con una prueba manual de la API real (curl), que encontró el caso del 409 (D-17).
- **Por qué:** El contrato fijo del enunciado hace independientes las dos capas.
- **Consecuencias y trade-offs:** La integración final se verificó con la API real pero no en un navegador.
- **Dónde se ve:** Historia de commits.

## Lo que dejé fuera y por qué

- **Qué probé:** reglas de dominio con los 6 lotes al 2026-11-19 05:30 y sus bordes (medianoche de carencia, fin de reingreso, dosis igual a la máxima, bloqueo permanente, días calendario de Colombia frente a UTC, incidente LE-09); API por HTTP (400 por campo, 401, 403, 404, 409, idempotencia, paginación, filtro, aislamiento por finca, `no-store`, inmutabilidad, regresión con 600 aplicaciones posteriores); rendimiento (GET p95 14 ms y POST p95 36 ms con 20 concurrentes, en proceso); cliente (validación, formulario, reintento con la misma clave, rotación de clave, vigencia de 10 minutos, caché sin datos personales, axe sin violaciones); prueba manual con la API real (curl).
- **Qué no probé y por qué:** contraste de color automático (axe no lo evalúa en jsdom; requiere navegador real o Lighthouse); pantalla en un navegador real a 360 × 800 y con lector de pantalla; latencia de red real; carga sostenida; Edge y Firefox. Faltó tiempo para pruebas E2E.
- **Liberación de lotes BLOQUEADO por el laboratorio:** el enunciado la deja fuera del corte.
- **Integración real con Entra ID:** el enunciado pide simularla (D-10).
- **Migraciones de EF:** localmente se usa `EnsureCreated`; para SQL Server se generarían migraciones versionadas.
- **Cifrado de la cédula en reposo:** se guarda completa por trazabilidad; se registra como riesgo (RIESGOS.md).
- **PWA con service worker:** descartada por el riesgo de guardar datos personales en caché (D-07).
- **Endpoints, pantallas o entidades adicionales:** el enunciado los excluye (el catálogo es configuración).

## Si tuviera más tiempo

- Pruebas E2E con Playwright en 360 × 800 (Chrome, Firefox y Edge) con axe en navegador real, incluido el contraste.
- Medición de rendimiento con k6 sobre HTTP real y con SQL Server.
- SQL Server con migraciones, triggers o permisos que impidan UPDATE/DELETE de aplicaciones, y cifrado de columna para la cédula.
- Integración con Entra ID (MSAL en el cliente, app roles y claim de finca).
- Generar los tipos y reglas del cliente a partir del contrato (OpenAPI) para evitar divergencias.
- Flujo de liberación de lotes bloqueados por el laboratorio y registro de auditoría de consultas.
