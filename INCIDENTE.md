# Análisis del incidente LE-09 (13 de noviembre de 2026)

## Resumen

El 13 de noviembre de 2026 la cuadrilla C3 cosechó el lote LE-09 de la finca La Esperanza. El laboratorio de la planta de empaque encontró 0,034 mg/kg de residuo del acaricida AB-18 (límite UE: 0,01 mg/kg) y retuvo el lote de cosecha K-7781 (2.840 kg).

LE-09 había recibido AB-18 (INS-02, carencia de 21 días calendario, reingreso de 12 h) con fin el 30 de octubre a las 15:15 (hora de Colombia). La cosecha estaba permitida solo desde el **20 de noviembre a las 00:00**. El 13 de noviembre el lote debía mostrarse **EN_CARENCIA**.

La v1 de la API calculaba el estado con las **500 aplicaciones más recientes de la finca**. Con el volumen de la temporada de lluvias (69 aplicaciones/día en noviembre), esa ventana solo cubría unos 7 días. La aplicación del 30 de octubre quedó fuera, la API devolvió `cosecha_desde = null` para LE-09 y el celular, que interpretaba `null` como HABILITADO, lo mostró habilitado.

**Causa raíz:** defecto de lógica en el servidor (cálculo del estado con una ventana por cantidad), agravado por una regla del cliente que fallaba abierta (`null` = HABILITADO). No fue un error humano, ni de infraestructura, ni de zona horaria.

## Línea de tiempo (hora de Colombia, UTC-5)

| Fecha y hora | Origen | Evento | Registro |
|---|---|---|---|
| 2026-10-30 15:15 | Campo | Termina la aplicación de AB-18 (INS-02) en LE-09 (20:15Z). | `16:05:12 ... fin=2026-10-30T20:15:00Z` |
| 2026-10-30 15:32:10 | Jefe de aplicación | Se registra la aplicación A-30412, 17 minutos después del fin. | `16:05:12 ... ultima=A-30412 producto=INS-02 ... registrada=2026-10-30T20:32:10Z` |
| 2026-11-13 04:00:02 | tarea | El 12-nov se registraron 74 aplicaciones en 41 lotes. | `RESUMEN finca=LE dia=2026-11-12 aplicaciones_registradas=74` |
| 2026-11-13 04:00:03 | tarea | El promedio diario sube de 14 (sep) a 38 (oct) y a 69 (nov). | `promedio_aplicaciones_dia sep=14 oct=38 nov=69` |
| 2026-11-13 04:30:00 | api | Métricas normales. | `METRICAS cpu=11% mem=38% pool_bd=2/20 p95_get_lotes=210ms` |
| 2026-11-13 05:18:40 | api | El GET de cel-02 lee 500 aplicaciones; la más antigua es del 06-nov 13:05. | `aplicaciones_leidas=500 aplicacion_mas_antigua=2026-11-06T13:05-05:00 cli=cel-02` |
| 2026-11-13 05:18:40 | api | LE-09 queda sin aplicaciones en la ventana y sin fechas. | `DEBUG estado lote=LE-09 aplicaciones_en_ventana=0 cosecha_desde=null reingreso_desde=null` |
| 2026-11-13 05:18:40 | api | LE-17, con aplicaciones dentro de la ventana, sí sale bien. | `DEBUG estado lote=LE-17 aplicaciones_en_ventana=3 cosecha_desde=2026-11-14T00:00-05:00` |
| 2026-11-13 05:18:42–43 | cel-02 | Respuesta fresca (1,9 s); muestra 33 habilitados. | `GET /v1/lotes ok total=1.9s`, `render habilitados=33 ...` |
| 2026-11-13 05:21:25 | cel-04 | Tras 10 s sin respuesta, cel-04 muestra datos del día anterior sin advertir que están vencidos. | `WARN ... muestra datos guardados el 2026-11-12 14:02` |
| 2026-11-13 05:31:44 | cel-02 | El coordinador asigna C3 a LE-09, que se muestra HABILITADO. | `asignacion cuadrilla=C3 lote=LE-09 estado_mostrado=HABILITADO` |
| 2026-11-13 05:32:10 | cel-02 | El coordinador no asigna LE-17 (EN_CARENCIA): sigue la pantalla. | `asignacion cuadrilla=C1 lote=LE-17 estado_mostrado=EN_CARENCIA no_asignada` |
| 2026-11-13 06:02:00 | bd | Consulta lenta de un informe de la sede (después de la asignación). | `WARN consulta lenta informe_inventario_agroquimicos dur=2.8s ... origen=tarea_programada_sede` |
| 2026-11-13 13:55:40 | api | Cierre de la cosecha de C3 en LE-09: 2.840 kg, lote K-7781. | `INFO cosecha cerrada cuadrilla=C3 lote=LE-09 kg=2840 lote_cosecha=K-7781` |
| 2026-11-13 15:20:33 | lab | Residuo de AB-18 sobre el límite UE. | `residuo_AB-18=0.034mg/kg limite_UE=0.01mg/kg NO_CONFORME` |
| 2026-11-13 15:21:02 | lab | K-7781 retenido en la planta. | `lote_cosecha=K-7781 origen=LE-09 retenido en planta de empaque` |
| 2026-11-13 16:05:12 | api (oficina) | La consulta del historial de LE-09 muestra la aplicación del 30-oct. | `GET /v1/aplicaciones?lote=LE-09 200 ... items=6 ultima=A-30412 producto=INS-02` |
| 2026-11-13 16:05:13 | api | El servidor y el almacenamiento usan UTC. | `zona_horaria_servidor=UTC almacenamiento_fechas=UTC` |

## Hipótesis

### H1. El coordinador leyó mal la pantalla (hipótesis implícita al cuestionarlo)

- **Evidencia:** `05:31:44 cel-02 INFO asignacion cuadrilla=C3 lote=LE-09 estado_mostrado=HABILITADO`. El celular registró que mostró HABILITADO. Un minuto después el mismo coordinador **no** asignó LE-17 porque se veía EN_CARENCIA (`05:32:10 ... no_asignada`): actuó según la pantalla.
- **Veredicto:** **descartada**. El coordinador tiene razón: la pantalla lo mostraba habilitado.

### H2. El jefe de aplicación no registró el acaricida (o lo registró tarde)

- **Evidencia:** `16:05:12 api GET /v1/aplicaciones?lote=LE-09 ... ultima=A-30412 producto=INS-02 fin=2026-10-30T20:15:00Z registrada=2026-10-30T20:32:10Z`. La aplicación existe y se registró 17 minutos después de terminar, dentro del plazo de 72 h.
- **Veredicto:** **descartada**. El jefe de aplicación tiene razón.

### H3. Inestabilidad de infraestructura (caída, lentitud o error de base de datos)

- **Evidencia:**
  - `04:30:00 METRICAS cpu=11% mem=38% pool_bd=2/20 p95_get_lotes=210ms` y `07:30:00 METRICAS cpu=14% mem=40% pool_bd=3/20 p95_get_lotes=215ms`: carga baja y estable.
  - `05:18:40 api GET /v1/lotes?finca=LE 200 dur=196ms ... cli=cel-02`: la petición que originó la asignación respondió 200 en 196 ms, y el celular la recibió completa (`05:18:42 cel-02 GET /v1/lotes ok total=1.9s`).
  - `06:02:00 bd WARN consulta lenta ... origen=tarea_programada_sede`: es otro proceso (un informe de la sede) y ocurrió 30 minutos **después** de la asignación.
- **Veredicto:** **descartada**. El servidor estuvo estable y respondió correctamente según su propia lógica; la respuesta era incorrecta en contenido, no por falla de infraestructura.

### H4. Las fechas en UTC adelantan o esconden la carencia (sospecha de desarrollo)

- **Evidencia:**
  - `16:05:13 api INFO zona_horaria_servidor=UTC almacenamiento_fechas=UTC`: el almacenamiento en UTC es coherente.
  - `fin=2026-10-30T20:15:00Z` equivale a 2026-10-30 15:15 en Colombia: la conversión es correcta.
  - Un desfase de 5 horas no puede ocultar una carencia de 21 días: el 13-nov faltaban 7 días para el 20-nov.
  - El DEBUG muestra la causa real: `aplicaciones_en_ventana=0 cosecha_desde=null`. La aplicación no se evaluó; no se evaluó mal.
- **Veredicto:** **descartada como causa raíz**. Sin embargo, contar los días calendario en UTC sí sería un defecto latente distinto: una aplicación terminada a las 10:00 del 3-nov habilitaría la cosecha el 9-nov a las 19:00, 5 horas antes de lo permitido. Esta funcionalidad lo evita (D-05).

### H5. El celular mostró un estado guardado (caché) y no el actual

- **Evidencia:** para cel-02, que hizo la asignación, la respuesta fue fresca (`05:18:40 ... 200 dur=196ms cli=cel-02` y `05:18:42 cel-02 GET /v1/lotes ok total=1.9s`), 13 minutos antes de asignar. En cambio, cel-04 sí mostró datos de otro turno sin bloquear su uso: `05:21:25 cel-04 WARN GET /v1/lotes sin respuesta tras 10000ms; muestra datos guardados el 2026-11-12 14:02`.
- **Veredicto:** **descartada para este incidente** (cel-02 tenía datos frescos), pero **confirmada como riesgo contribuyente**: cel-04 pudo haber asignado cuadrillas con datos de 15 horas de antigüedad.

### H6. El catálogo de productos tenía mal la carencia de AB-18

- **Evidencia:** el catálogo define INS-02 con carencia de 21 días (sección 4.1). LE-17, con aplicaciones dentro de la ventana, sí se calculó EN_CARENCIA con `cosecha_desde=2026-11-14T00:00-05:00`, coherente con el catálogo y con el conteo de días calendario.
- **Veredicto:** **descartada**.

### H7. La ventana de las 500 aplicaciones más recientes de la finca deja fuera aplicaciones vigentes (hipótesis propia)

- **Evidencia:**
  - `05:18:40 ... aplicaciones_leidas=500 aplicacion_mas_antigua=2026-11-06T13:05-05:00`: la API leyó exactamente el tope y la aplicación más antigua es del 6-nov. Todo lo anterior, incluido el 30-oct, no se evaluó.
  - `05:18:40 DEBUG estado lote=LE-09 aplicaciones_en_ventana=0 cosecha_desde=null reingreso_desde=null`.
  - Volumen: `promedio_aplicaciones_dia sep=14 oct=38 nov=69` y 74 el 12-nov. Con 69 por día, 500 aplicaciones cubren unos 7 días, mientras que la carencia más larga del catálogo es de 21 días: harían falta unas 1.450 aplicaciones. En septiembre (14 por día) la ventana cubría unos 35 días y el defecto no se manifestaba. En octubre (38 por día) ya cubría solo unos 13 días: el defecto existía desde el inicio de la temporada de lluvias y se manifestó cuando una carencia larga quedó fuera.
  - La ventana sigue corriéndose durante el día (`09:03:18 ... aplicacion_mas_antigua=2026-11-07T06:20-05:00`, `11:58:07 ... 2026-11-07T11:45-05:00`).
  - La ventana es de la finca, no del lote: la actividad en los otros 47 lotes basta para sacar de la ventana la aplicación de LE-09.
- **Veredicto:** **confirmada**.

### H8. El cliente interpreta un dato ausente como "habilitado" (hipótesis propia)

- **Evidencia:** la regla de la v1 (sección 4.1): "El celular muestra HABILITADO todo lote cuya cosecha_desde sea nula o ya haya pasado". La API devolvió `cosecha_desde=null` para LE-09 y el celular mostró HABILITADO (`05:31:44 ... estado_mostrado=HABILITADO`).
- **Veredicto:** **confirmada como agravante**. La API no distinguía "el lote no tiene aplicaciones" de "no conozco sus aplicaciones", y el cliente resolvía la duda a favor de cosechar.

## Causa raíz

El estado de cosecha se calculaba con una **ventana por cantidad**: las 500 aplicaciones más recientes **de toda la finca**, en lugar de todas las aplicaciones del lote o, al menos, una ventana por tiempo. Cuando el volumen subió en la temporada de lluvias, la aplicación de AB-18 del 30 de octubre salió de la ventana. Para la API, LE-09 parecía no tener aplicaciones y devolvió `cosecha_desde = null`. El celular aplicó una regla que fallaba abierta (`null` = HABILITADO) y mostró el lote habilitado.

## Capa

- **Principal: servidor, capa de API/lectura** (cálculo del estado del lote en el GET `/v1/lotes`).
- **Agravante: cliente, capa de presentación/aplicación** (regla `null` = HABILITADO y ausencia de control de vigencia del dato).
- **No intervinieron:** registro (el dato existía), infraestructura (estable), almacenamiento de fechas (UTC correcto) ni catálogo.

## Factores contribuyentes

1. **Defecto latente dependiente del volumen.** La ventana funcionaba con 14 aplicaciones por día y falló con 69. Ninguna prueba ejercitaba más de 500 aplicaciones.
2. **Señal ignorada.** `aplicaciones_leidas=500` en cada GET indicaba que el tope se alcanzaba siempre; nadie la monitoreaba ni generaba alerta.
3. **Contrato ambiguo.** `cosecha_desde = null` significaba a la vez "sin aplicaciones" y "sin información"; el estado no era explícito.
4. **Cliente que falla abierto.** Ante la duda mostraba la opción más riesgosa (cosechar).
5. **Datos sin vigencia visible.** cel-04 mostró datos de otro turno (12-nov 14:02) sin advertir su antigüedad ni impedir asignar con ellos.
6. **Sin control previo a la cosecha.** El laboratorio detecta el problema después de cosechar, cuando la fruta ya está perdida.

## Cómo esta funcionalidad evita que se repita

| Control | Dónde | Prueba que lo demuestra |
|---|---|---|
| El estado se calcula sobre **todas** las aplicaciones de cada lote, sin ventana por cantidad ni de finca: MAX por lote sobre todas las filas, con índice `(FincaCodigo, LoteCodigo, CosechaDesdeUtc)` (D-04). | `server/src/Aguacates.Infrastructure/Persistencia/Repositorios.cs` (`AplicacionRepository.ObtenerVigentesAsync`), `AppDbContext.cs` (índices) | `server/tests/Aguacates.Tests/Api/LotesApiTests.cs` → `IncidenteLE09Tests.Acaricida_fuera_de_las_ultimas_500_aplicaciones_mantiene_LE09_en_carencia`: reproduce el 13-nov 05:18:40 con 600 aplicaciones más recientes en otro lote; LE-09 sigue EN_CARENCIA con `cosecha_desde = 2026-11-20T00:00:00-05:00`. |
| Cada aplicación guarda, al registrarse y de forma inmutable, una copia de las reglas del producto y sus fechas (`ReingresoDesdeUtc`, `CosechaDesdeUtc`, `DosisExcedida`). | `server/src/Aguacates.Domain/Aplicaciones/Aplicacion.cs` (`Aplicacion.Registrar`), `AppDbContext.SaveChangesAsync` (rechaza modificar o borrar) | `Dominio/CalculadoraEstadoLoteTests.cs` → `Incidente_LE09_acaricida_de_hace_14_dias_sigue_en_carencia`; `Api/AplicacionesApiTests.cs` → `Las_aplicaciones_no_se_modifican`. |
| El servidor siempre devuelve un **estado explícito** (`HABILITADO`, `EN_CARENCIA`, `RESTRINGIDO`, `BLOQUEADO`); un lote sin aplicaciones es HABILITADO de forma explícita, no por ausencia de dato (S-07). | `server/src/Aguacates.Domain/Lotes/CalculadoraEstadoLote.cs` | `CalculadoraEstadoLoteTests.LE06_sin_aplicaciones_habilitado_explicito_sin_determinante`; `LotesApiTests.Los_6_lotes_de_ejemplo_a_las_0530_tienen_el_estado_esperado`. |
| El cliente **nunca deduce el estado de una fecha nula**: muestra el `estado` que envía el servidor. | `client/src/presentation/components/EstadoBadge.tsx`, `LotesSection.tsx` | `client/src/presentation/App.test.tsx`. |
| **Vigencia de 10 minutos**: la respuesta incluye `calculado_en`; si el dato tiene más de 10 minutos o viene del almacenamiento local, el cliente muestra "Datos desactualizados: no usar para asignar cuadrillas" y nunca el indicador verde de HABILITADO (D-06, D-07). | `client/src/application/frescura.ts` (`estaDesactualizado`), `client/src/infrastructure/storage/lotesCache.ts`, `EstadoBadge.tsx` | `client/src/presentation/App.test.tsx`. |
| Carencia en **días calendario de Colombia**, no de UTC; almacenamiento en UTC (D-05). | `server/src/Aguacates.Domain/Aplicaciones/ReglasFitosanitarias.cs` (`CosechaDesde`), `server/src/Aguacates.Domain/Fechas/HoraColombia.cs` | `CalculadoraEstadoLoteTests.Carencia_en_dias_calendario_de_Colombia_no_de_UTC`, `Borde_de_carencia_a_medianoche_de_Colombia`. |
| El rendimiento no obliga a volver a una ventana: GET p95 ≤ 250 ms con 40.000 aplicaciones. | `AplicacionRepository.ObtenerVigentesAsync` (dos pasos indexados) | `Rendimiento/RendimientoTests.cs` → `Get_lotes_p95_por_debajo_de_250ms_con_40000_aplicaciones`. |

## Acciones recomendadas

1. **Inmediato (v1 en producción):** desactivar la regla `null` = HABILITADO en el celular y ampliar la ventana a una ventana por tiempo de al menos la carencia máxima del catálogo más un margen, hasta desplegar esta funcionalidad.
2. **Revisión retroactiva:** recalcular con todas las aplicaciones el estado de los lotes cosechados desde el 1 de octubre (cuando la ventana bajó de 21 días) y cruzarlo con los lotes de cosecha enviados al laboratorio o exportados.
3. **Desplegar esta funcionalidad** con sus pruebas de regresión (`IncidenteLE09Tests`) como parte obligatoria de la integración continua.
4. **Monitoreo:** alertar si una consulta de estado alcanza un tope de lectura, y registrar `calculado_en` y la antigüedad del dato mostrado en cada asignación de cuadrilla.
5. **Control de proceso:** que la asignación de cuadrilla quede registrada con el estado y el `calculado_en` usados, para auditoría.
6. **Pruebas con volumen de temporada alta** (75 aplicaciones por día, 40.000 en el historial) en TEST antes de cada versión.
