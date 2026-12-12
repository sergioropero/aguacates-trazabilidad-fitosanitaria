# Guía de extensión: mercado de destino por lote y carencias por mercado

Esta guía le permite a un desarrollador recién llegado agregar la exportación a Estados Unidos en el servidor y en el cliente sin ayuda.

**Requisito (enunciado 5.3):** "Pronto se exportará a Estados Unidos, con mercado de destino por lote y carencias propias por producto".

**Lo que cambia:**

- Cada lote tiene un mercado de destino (`UE` o `EEUU`). Los lotes existentes quedan en `UE`.
- Cada producto tiene una carencia por mercado. La carencia actual pasa a ser la de `UE`.
- La fecha de cosecha de un lote se calcula con la carencia del mercado del lote.

**Lo que no cambia:** el reingreso (horas sin entrar al lote) y la dosis máxima son de la etiqueta, no del mercado. Los estados, la paginación, la validación del POST y la inmutabilidad de las aplicaciones siguen igual.

Antes de empezar, lea `DECISIONES.md` (en especial D-04, D-05 y D-06) y `INCIDENTE.md`. La regla más importante del sistema es que **el estado de un lote nunca puede dejar fuera una aplicación** y que, ante la duda, se falla cerrado (se impide cosechar).

---

## 1. Mapa de la arquitectura

### Servidor (.NET 8, 4 capas + CQRS con MediatR)

Las dependencias apuntan hacia el dominio: `Api → Application → Domain` e `Infrastructure → Application → Domain`.

| Capa | Proyecto | Qué contiene | Archivos clave |
|---|---|---|---|
| Domain | `server/src/Aguacates.Domain` | Entidades y reglas puras, sin E/S ni reloj. | `Lotes/Lote.cs`, `Aplicaciones/Aplicacion.cs`, `Aplicaciones/ReglasFitosanitarias.cs`, `Lotes/CalculadoraEstadoLote.cs`, `Lotes/EstadoLote.cs`, `Catalogo/Producto.cs`, `Fechas/HoraColombia.cs` |
| Application | `server/src/Aguacates.Application` | Casos de uso: un comando (escritura) y una consulta (lectura), validadores, DTO y puertos (interfaces). | `Aplicaciones/RegistrarAplicacionCommand.cs`, `Lotes/ConsultarLotesQuery.cs`, `Lotes/EstadoLoteDto.cs`, `Common/Puertos.cs`, `Common/Contratos.cs` |
| Infrastructure | `server/src/Aguacates.Infrastructure` | EF Core (SQLite local, SQL Server en TEST/PRD), repositorios, catálogo y datos iniciales. | `Persistencia/AppDbContext.cs`, `Persistencia/Repositorios.cs`, `Persistencia/DatosIniciales.cs`, `Catalogo/CatalogoProductos.cs` |
| API | `server/src/Aguacates.Api` | Endpoints, autenticación JWT, middleware de errores y configuración. | `Program.cs` (incluye `ProductoConfig`), `Endpoints.cs`, `Middleware/ErrorHandlingMiddleware.cs`, `appsettings.json` |

Pruebas: `server/tests/Aguacates.Tests` (`Dominio/` sin base de datos, `Api/` con `ApiFactory` y reloj falso, `Rendimiento/`).

### Cliente (React 18 + Vite + TypeScript)

| Capa | Carpeta | Qué contiene |
|---|---|---|
| domain | `client/src/domain` | Tipos del contrato (`types.ts`), catálogo (`catalogo.ts`), validación del formulario (`validacionAplicacion.ts`), fechas. |
| application | `client/src/application` | Hooks de casos de uso (`useLotes.ts`, `useRegistrarAplicacion.ts`) y la regla de vigencia (`frescura.ts`). |
| infrastructure | `client/src/infrastructure` | Llamadas HTTP (`api/lotesApi.ts`, `api/aplicacionesApi.ts`, `http/httpClient.ts`), sesión en memoria y caché sin conexión (`storage/lotesCache.ts`). |
| presentation | `client/src/presentation` | Pantalla y componentes (`LotesSection.tsx`, `EstadoLoteDetalle.tsx`, `EstadoBadge.tsx`, `RegistroAplicacionForm.tsx`). |

### Cómo fluye una petición

**POST `/api/v1/aplicaciones`** (solo `JEFE_APLICACION`):

1. `Endpoints.MapEndpoints` recibe `RegistrarAplicacionRequest` y el encabezado `Idempotency-Key`, y envía un `RegistrarAplicacionCommand` por MediatR.
2. `ValidationBehavior` ejecuta `RegistrarAplicacionValidator` (FluentValidation). Si falla, el middleware responde 400 con `errores`.
3. `RegistrarAplicacionHandler` busca el lote de la finca de la sesión (`ILoteRepository.ObtenerAsync`; si no existe, 404), revisa la idempotencia y llama a `Aplicacion.Registrar`, que calcula y guarda las fechas (`ReingresoDesdeUtc`, `CosechaDesdeUtc`) y la copia de las reglas del producto.
4. `IAplicacionRepository.AgregarAsync` guarda; luego `ObtenerVigentesAsync` + `CalculadoraEstadoLote.Calcular` devuelven el estado actualizado del lote dentro de la `Aplicacion` (201).

**GET `/api/v1/lotes`**:

1. `Endpoints` envía un `ConsultarLotesQuery` (validado por `ConsultarLotesValidator`).
2. `ConsultarLotesHandler` lista los lotes de la finca y pide a `ObtenerVigentesAsync` las aplicaciones que pueden decidir el estado de cada lote (las de fecha máxima de cosecha y de reingreso, y las de dosis excedida), **sobre todo el historial**.
3. Calcula el estado de cada lote con `CalculadoraEstadoLote.Calcular`, filtra, pagina y responde `PagedResult<EstadoLoteDto>` con `calculado_en`.

En el cliente: `LotesSection` → `useLotes` → `listarLotes` (`lotesApi.ts`) → `httpClient`; la respuesta se guarda en `lotesCache` y `estaDesactualizado` decide si los datos sirven para asignar cuadrillas.

---

## 2. Decisión de diseño: dónde guardar la fecha de cosecha por mercado

Hoy cada `Aplicacion` guarda **una** `CosechaDesdeUtc`, calculada al registrar con la carencia del producto. Con mercados, esa fecha depende del mercado del lote. El caso difícil es **qué pasa si un lote cambia de mercado** (de UE a EEUU o al revés) después de tener aplicaciones.

| Opción | Ventaja | Desventaja |
|---|---|---|
| A. Guardar en la aplicación solo la fecha del mercado vigente al registrar. | Mínimo cambio. | Si el lote cambia de mercado, las fechas guardadas quedan mal y habría que modificarlas, lo que viola la inmutabilidad (`AppDbContext.SaveChangesAsync` lo impide). |
| B. Calcular la fecha en cada GET con la carencia del catálogo. | Siempre usa el mercado actual. | Pierde la copia de reglas vigentes al aplicar (trazabilidad, D-04) y vuelve lenta la consulta. |
| **C. Al registrar, guardar una fila derivada por cada mercado** en una tabla nueva `aplicaciones_cosecha_mercado` (aplicación, mercado, carencia copiada, fecha de cosecha). El estado usa la fila del mercado actual del lote. | Cambiar el mercado de un lote no exige recalcular ni modificar nada: el estado cambia al instante. Mantiene la copia inmutable de reglas. Consultas indexadas. | Una fila más por aplicación y mercado (80.000 filas con 40.000 aplicaciones y 2 mercados). |

**Decisión recomendada: opción C.** La aplicación original (el hecho) no se toca; la tabla nueva es derivada, se escribe solo con `INSERT` y en la misma transacción que la aplicación.

**Reglas de negocio que debe confirmar con el agrónomo antes de programar** (regístrelas en `DECISIONES.md` como supuestos):

1. El estado de un lote se calcula con el mercado **actual** del lote. Si un lote pasa de UE a EEUU y la carencia de EEUU es más larga, el lote puede volver a EN_CARENCIA. Es lo correcto: la fruta irá a EEUU.
2. Todo producto debe tener carencia para **todos** los mercados. Si falta una, la API **no arranca** (falla cerrado). Nunca use la carencia de UE como valor por defecto para EEUU: podría habilitar la cosecha antes de tiempo.
3. El cambio de mercado de un lote es una acción auditada (quién y cuándo). Queda fuera de esta guía; aquí basta con el valor en la base de datos.

---

## 3. Paso a paso

Trabaje en este orden y ejecute las pruebas al final de cada paso. Escriba primero la prueba que falla (sección 4) y después el código.

### Paso 1. Dominio (`server/src/Aguacates.Domain`)

**1.1 Nuevo enum** `Lotes/MercadoDestino.cs`:

```csharp
namespace Aguacates.Domain.Lotes;

/// <summary>Destination market of a plot's fruit. Each market has its own withholding periods.</summary>
public enum MercadoDestino
{
    UE,
    EEUU,
}
```

**1.2 Mercado en `Lote`** (`Lotes/Lote.cs`). El parámetro opcional mantiene compilando los usos actuales (`DatosIniciales`, pruebas):

```csharp
public MercadoDestino Mercado { get; private set; } = MercadoDestino.UE;

public Lote(string codigo, string fincaCodigo, decimal areaHa, MercadoDestino mercado = MercadoDestino.UE)
{
    if (areaHa <= 0) throw new ArgumentOutOfRangeException(nameof(areaHa), "Area must be positive.");
    Codigo = codigo;
    FincaCodigo = fincaCodigo;
    AreaHa = areaHa;
    Mercado = mercado;
}
```

**1.3 Carencias por mercado en `Producto`** (`Catalogo/Producto.cs`). Se conserva `CarenciaDias` (es la de UE) para no romper a quien ya lo usa. Agregue `using Aguacates.Domain.Lotes;` al archivo:

```csharp
public sealed record Producto(
    string Codigo,
    string Nombre,
    string Unidad,
    decimal DosisMaximaPorHa,
    int CarenciaDias,
    int ReingresoHoras,
    IReadOnlyDictionary<MercadoDestino, int>? CarenciasPorMercado = null)
{
    /// <summary>Withholding days for a market. Fails closed: a missing market is a configuration error.</summary>
    public int CarenciaPara(MercadoDestino mercado)
    {
        if (CarenciasPorMercado is null) return mercado == MercadoDestino.UE
            ? CarenciaDias
            : throw new InvalidOperationException($"Product {Codigo} has no withholding period for {mercado}.");
        return CarenciasPorMercado.TryGetValue(mercado, out var dias)
            ? dias
            : throw new InvalidOperationException($"Product {Codigo} has no withholding period for {mercado}.");
    }
}
```

**1.4 Fechas por mercado.** `ReglasFitosanitarias.CosechaDesde(finUtc, carenciaDias, reingresoDesdeUtc)` **no cambia**: ya recibe la carencia como parámetro. Lo que cambia es qué carencia se le pasa. Cree el registro derivado `Aplicaciones/CosechaPorMercado.cs`:

```csharp
using Aguacates.Domain.Lotes;

namespace Aguacates.Domain.Aplicaciones;

/// <summary>
/// Derived, immutable harvest date of one application for one market. Written once, together
/// with the application; never updated (traceability).
/// </summary>
public class CosechaPorMercado
{
    public Guid AplicacionId { get; private set; }
    public string FincaCodigo { get; private set; } = default!;
    public string LoteCodigo { get; private set; } = default!;
    public MercadoDestino Mercado { get; private set; }
    public int CarenciaDias { get; private set; }
    public DateTime CosechaDesdeUtc { get; private set; }

    private CosechaPorMercado() { }

    internal CosechaPorMercado(Aplicacion a, MercadoDestino mercado, int carenciaDias, DateTime cosechaDesdeUtc)
    {
        AplicacionId = a.Id;
        FincaCodigo = a.FincaCodigo;
        LoteCodigo = a.LoteCodigo;
        Mercado = mercado;
        CarenciaDias = carenciaDias;
        CosechaDesdeUtc = cosechaDesdeUtc;
    }
}
```

**1.5 `Aplicacion.Registrar`** (`Aplicaciones/Aplicacion.cs`) calcula una fila por mercado y guarda el mercado del lote en el momento de registrar (dato de auditoría). Agregue:

```csharp
public MercadoDestino MercadoAlRegistrar { get; private set; }
public IReadOnlyList<CosechaPorMercado> CosechasPorMercado { get; private set; } = [];
```

y, al final de `Registrar`, antes de devolver:

```csharp
var aplicacion = new Aplicacion { /* ... campos actuales ... */ MercadoAlRegistrar = lote.Mercado };
aplicacion.CosechasPorMercado = Enum.GetValues<MercadoDestino>()
    .Select(m => new CosechaPorMercado(aplicacion, m, producto.CarenciaPara(m),
        ReglasFitosanitarias.CosechaDesde(finUtc, producto.CarenciaPara(m), reingresoDesde)))
    .ToList();
return aplicacion;
```

Las columnas actuales `CarenciaDias` y `CosechaDesdeUtc` de la aplicación se mantienen con el valor de **UE** (compatibilidad con los datos ya guardados). El cálculo del estado deja de leerlas y usa `CosechasPorMercado`.

**1.6 `CalculadoraEstadoLote` no cambia.** Recibe `AplicacionVigente` con la `CosechaDesdeUtc` ya resuelta para el mercado del lote. Solo agregue el mercado a la salida, en `Lotes/EstadoLote.cs`:

```csharp
public sealed record EstadoLote(
    string Lote,
    decimal AreaHa,
    EstadoCosecha Estado,
    DateTime? ReingresoDesdeUtc,
    DateTime? CosechaDesdeUtc,
    Determinante? Determinante,
    MercadoDestino Mercado = MercadoDestino.UE);
```

y en `CalculadoraEstadoLote.Calcular` pase `lote.Mercado` en los tres `new EstadoLote(...)`.

### Paso 2. Infraestructura (`server/src/Aguacates.Infrastructure`)

**2.1 Mapeo EF** en `Persistencia/AppDbContext.cs`:

```csharp
public DbSet<CosechaPorMercado> CosechasPorMercado => Set<CosechaPorMercado>();

// In OnModelCreating, entity Lote:
e.Property(l => l.Mercado).HasConversion<string>().HasMaxLength(10);

// Entity Aplicacion:
e.Property(a => a.MercadoAlRegistrar).HasConversion<string>().HasMaxLength(10);
e.HasMany(a => a.CosechasPorMercado).WithOne().HasForeignKey(c => c.AplicacionId).OnDelete(DeleteBehavior.Restrict);

b.Entity<CosechaPorMercado>(e =>
{
    e.ToTable("aplicaciones_cosecha_mercado");
    e.HasKey(c => new { c.AplicacionId, c.Mercado });
    e.Property(c => c.Mercado).HasConversion<string>().HasMaxLength(10);
    e.Property(c => c.FincaCodigo).HasMaxLength(10);
    e.Property(c => c.LoteCodigo).HasMaxLength(20);
    // Status read path: max harvest date per plot and market without scanning other farms (D-04).
    e.HasIndex(c => new { c.FincaCodigo, c.LoteCodigo, c.Mercado, c.CosechaDesdeUtc });
    e.HasIndex(c => new { c.FincaCodigo, c.Mercado, c.CosechaDesdeUtc });
});
```

**2.2 Inmutabilidad.** Extienda la protección de `SaveChangesAsync` a la tabla nueva:

```csharp
if (ChangeTracker.Entries().Any(x => x.Entity is Aplicacion or CosechaPorMercado
        && x.State is EntityState.Modified or EntityState.Deleted))
    throw new InvalidOperationException("Applications are immutable: they cannot be modified or deleted.");
```

**2.3 Consulta del estado** en `Persistencia/Repositorios.cs`, método `AplicacionRepository.ObtenerVigentesAsync`. Es el punto más delicado: aquí estuvo la causa del incidente. Mantenga la idea actual (máximos por lote sobre **todas** las filas, y luego solo las filas candidatas), pero la fecha de cosecha se lee de `CosechasPorMercado` filtrando por el mercado del lote:

```csharp
var maximos = (await lotesFinca
    .Select(l => new
    {
        Lote = l.Codigo,
        Mercado = l.Mercado,
        Cosecha = db.CosechasPorMercado
            .Where(c => c.FincaCodigo == finca && c.LoteCodigo == l.Codigo && c.Mercado == l.Mercado)
            .Max(c => (DateTime?)c.CosechaDesdeUtc),
        Reingreso = db.Aplicaciones.Where(a => a.FincaCodigo == finca && a.LoteCodigo == l.Codigo)
            .Max(a => (DateTime?)a.ReingresoDesdeUtc),
    })
    .ToListAsync(ct))
    .Where(m => m.Cosecha is not null)
    .ToDictionary(m => m.Lote);
```

En el paso 2, la proyección `Fila` debe tomar `CosechaDesdeUtc` de la fila de `CosechasPorMercado` cuyo `Mercado` coincide con el del lote (un `Join` por `AplicacionId`), y el filtro en memoria compara contra `m.Cosecha` igual que hoy. **No** agregue ninguna ventana por cantidad o por tiempo, y no olvide que las aplicaciones con `DosisExcedida` siempre deben llegar a la calculadora.

**2.4 Catálogo en configuración** (`server/src/Aguacates.Api/appsettings.json`, sección `Catalogo`). `CarenciaDias` sigue siendo la de UE; `CarenciasPorMercado` es obligatoria para todos los mercados. Los valores de EEUU de este ejemplo son **ilustrativos**: los define el agrónomo.

```json
"Catalogo": [
  { "Codigo": "FUN-01", "Nombre": "Fungicida cúprico CX-50", "Unidad": "kg", "DosisMaximaPorHa": 3.0, "CarenciaDias": 0, "ReingresoHoras": 24,
    "CarenciasPorMercado": { "UE": 0, "EEUU": 0 } },
  { "Codigo": "INS-02", "Nombre": "Acaricida AB-18", "Unidad": "L", "DosisMaximaPorHa": 0.6, "CarenciaDias": 21, "ReingresoHoras": 12,
    "CarenciasPorMercado": { "UE": 21, "EEUU": 28 } }
]
```

**2.5 Lectura de la configuración** (`ProductoConfig` al final de `server/src/Aguacates.Api/Program.cs`). Valide al arrancar que cada producto tenga carencia para cada mercado:

```csharp
public Dictionary<string, int> CarenciasPorMercado { get; set; } = new();

public Producto ToDomain()
{
    var carencias = CarenciasPorMercado.ToDictionary(
        kv => Enum.Parse<MercadoDestino>(kv.Key), kv => kv.Value);
    var faltantes = Enum.GetValues<MercadoDestino>().Where(m => !carencias.ContainsKey(m)).ToList();
    if (faltantes.Count > 0 || carencias.Values.Any(d => d < 0))
        throw new InvalidOperationException($"Catalog: product {Codigo} needs a non-negative withholding period for {string.Join(", ", faltantes)}.");
    return new(Codigo, Nombre, Unidad, DosisMaximaPorHa, carencias[MercadoDestino.UE], ReingresoHoras, carencias);
}
```

Así `CarenciaDias` siempre coincide con la carencia de UE.

**2.6 Datos iniciales** (`Persistencia/DatosIniciales.cs`). `new Lote(l.Codigo, Finca, l.Area)` ya queda en UE por el valor por defecto. Si quiere un lote de ejemplo en EEUU, agréguelo de forma explícita, pero **no cambie** los 6 lotes de ejemplo: las pruebas de la sección 4.1 dependen de ellos.

**2.7 Base de datos.**

- **Local:** la API crea el esquema con `EnsureCreatedAsync` (en `DatosIniciales.CargarAsync`), que **no** actualiza una base existente. Detenga la API y borre `aguacates.db` (y `aguacates.db-wal`, `aguacates.db-shm`) del directorio desde el que la ejecuta; se recrea al arrancar. Las pruebas crean su propia base.
- **TEST/PRD (SQL Server):** use migraciones de EF Core (`dotnet ef migrations add MercadoDestino`). La migración debe:
  1. agregar `lotes.Mercado` con valor por defecto `'UE'`;
  2. agregar `aplicaciones.MercadoAlRegistrar` con valor por defecto `'UE'`;
  3. crear `aplicaciones_cosecha_mercado` y **llenarla solo con INSERT** desde el historial: para `UE`, copiar `CarenciaDias` y `CosechaDesdeUtc` de cada aplicación (son la copia original); para `EEUU`, calcular con la carencia de EEUU del catálogo a la fecha de la migración (documente este supuesto: antes no existía carencia para EEUU). Nunca actualice filas de `aplicaciones`.
  4. Verificar después de la migración que toda aplicación tiene una fila por mercado; si falta alguna, el estado podría salir HABILITADO sin serlo.

### Paso 3. Application y API

**3.1 DTO** (`server/src/Aguacates.Application/Lotes/Dtos/EstadoLoteDto.cs`). Campo nuevo al final; en JSON sale como `mercado` (la API usa `snake_case`). Es un cambio **aditivo** del contrato: los clientes actuales lo ignoran.

```csharp
public sealed record EstadoLoteDto(
    string Lote,
    decimal AreaHa,
    string Estado,
    DateTimeOffset? ReingresoDesde,
    DateTimeOffset? CosechaDesde,
    DeterminanteDto? Determinante,
    string Mercado)
{
    public static EstadoLoteDto Desde(EstadoLote e) => new(
        /* ... campos actuales ... */,
        e.Mercado.ToString());
}
```

**3.2 Filtro opcional por mercado en el GET** (solo si el coordinador lo necesita):

- `ConsultarLotesQuery`: agregue `string? Mercado = null` **al final** de los parámetros.
- `ConsultarLotesValidator`: `RuleFor(q => q.Mercado).Must(m => m is null || Enum.TryParse<MercadoDestino>(m, false, out _)).OverridePropertyName("mercado").WithMessage("Mercado no válido. Use UE o EEUU.");`
- `ConsultarLotesHandler`: agregue `.Where(e => query.Mercado is null || e.Mercado.ToString() == query.Mercado)` junto al filtro por estado, **antes** de paginar (el `total` es el del filtro).
- `Endpoints.cs`: agregue `string? mercado` al `MapGet` y páselo al query.

**3.3 POST: el validador no cambia.** El mercado no viaja en el cuerpo: sale del lote. El `estado_lote` de la respuesta incluirá `mercado` automáticamente.

### Paso 4. Cliente (`client/src`)

1. **`domain/types.ts`**:

   ```ts
   export type MercadoDestino = 'UE' | 'EEUU';

   export interface EstadoLote {
     // ...campos actuales
     mercado: MercadoDestino;
   }
   ```

2. **`infrastructure/storage/lotesCache.ts`**: la función `sanitizar` reconstruye cada lote campo por campo. **Agregue `mercado: item.mercado`**; si no lo hace, el mercado desaparece del listado sin conexión.
3. **`infrastructure/api/lotesApi.ts`** (solo si agregó el filtro): agregue `mercado?: MercadoDestino` a `LotesQuery` y envíelo como parámetro de la URL.
4. **`domain/catalogo.ts`**: el cliente no calcula carencias (el servidor es la autoridad), así que no necesita las carencias por mercado. No duplique esa regla en el cliente.
5. **Presentación**:
   - `presentation/components/LotesSection.tsx`: muestre el mercado junto al lote y el área, como texto (no solo color), por ejemplo `LE-09 (4.1 ha · EEUU)`.
   - `presentation/components/EstadoLoteDetalle.tsx`: agregue un `<dt>Mercado de destino</dt><dd>…</dd>`, para que al registrar una aplicación se vea con qué mercado se calculó la fecha.
   - Si agregó el filtro, use un `<select>` con `<label>` asociado, igual que el filtro de estado (WCAG 2.2 AA).
6. **`test/fixtures.ts`**: agregue `mercado: 'UE'` (y algún lote `'EEUU'`) a `lotesPage`.

---

## 4. Pruebas que debe agregar

Escriba cada prueba antes del código y compruebe que falla.

**Dominio** (`server/tests/Aguacates.Tests/Dominio/`, sin base de datos):

1. Misma aplicación, distinto mercado → distinta `cosecha_desde`. Con INS-02 (UE 21, EEUU 28 en el catálogo de la prueba) terminado el 2026-10-30 15:15 (Colombia): en un lote UE, cosecha desde el 2026-11-20 00:00; en un lote EEUU, desde el 2026-11-27 00:00.
2. Borde a medianoche de Colombia con la carencia de EEUU: un minuto antes, EN_CARENCIA; a las 00:00, HABILITADO (copie el patrón de `Borde_de_carencia_a_medianoche_de_Colombia`).
3. El reingreso no depende del mercado: con FUN-01 (reingreso de 24 h), RESTRINGIDO hasta la misma hora en UE y en EEUU.
4. `Producto.CarenciaPara` lanza error si falta el mercado (falla cerrado).
5. Un lote creado sin mercado queda en UE.

**API** (`server/tests/Aguacates.Tests/Api/`, con `ApiFactory`):

6. `GET /api/v1/lotes` devuelve `mercado` en cada lote, y los 6 lotes de ejemplo siguen con el estado esperado (`Los_6_lotes_de_ejemplo_a_las_0530_tienen_el_estado_esperado` debe seguir en verde sin cambios).
7. Cambiar el mercado de un lote (con `api.ConDbAsync`) cambia su estado en el siguiente GET sin modificar ninguna fila de `aplicaciones`.
8. Si agregó el filtro: `?mercado=EEUU` devuelve solo esos lotes y el `total` del filtro; `?mercado=XX` devuelve 400 con `campo = "mercado"`.
9. La regresión del incidente (`IncidenteLE09Tests`) sigue en verde, y agregue una variante con LE-09 en EEUU.
10. La API no arranca si un producto del catálogo no tiene carencia para EEUU.
11. Rendimiento: `RendimientoTests.Get_lotes_p95_por_debajo_de_250ms_con_40000_aplicaciones` sigue por debajo del límite con la tabla nueva.

**Cliente** (`client/src/presentation/App.test.tsx`):

12. El listado muestra el mercado de cada lote como texto.
13. El listado guardado sin conexión conserva el mercado.
14. La prueba de axe (`has no axe violations ...`) sigue sin violaciones.

---

## 5. Lista de verificación (definición de terminado)

- [ ] `MercadoDestino` existe en el dominio y todos los lotes existentes quedan en `UE`.
- [ ] Todo producto del catálogo tiene carencia para cada mercado; la API no arranca si falta una.
- [ ] Ninguna aplicación existente se modificó; la tabla derivada solo recibe `INSERT`.
- [ ] El estado usa la carencia del mercado **actual** del lote y sigue leyendo **todo** el historial (sin ventanas).
- [ ] `mercado` aparece en `EstadoLote` en la API, el cliente y el caché sin conexión.
- [ ] Las pruebas nuevas fallaron antes del cambio y pasan después; las existentes siguen en verde.
- [ ] Se actualizaron `README.md` (contrato y configuración) y `DECISIONES.md` (decisión del diseño y supuestos de la sección 2).
- [ ] La base local se recreó y la migración de TEST/PRD se probó con una copia de datos reales.

## 6. Comandos

Desde la raíz del repositorio:

```bash
npm test                      # todas las pruebas (servidor y cliente)
dotnet test server            # solo el servidor
npm --prefix client test      # solo el cliente
```

Si una prueba de rendimiento falla en su equipo, ejecútela de nuevo sin otros procesos pesados antes de concluir que hay una regresión; si persiste, revise que los índices nuevos se crearon.
