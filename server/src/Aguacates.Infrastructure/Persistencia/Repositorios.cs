using Aguacates.Application.Common;
using Aguacates.Domain.Aplicaciones;
using Aguacates.Domain.Lotes;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Aguacates.Infrastructure.Persistencia;

public sealed class LoteRepository(AppDbContext db) : ILoteRepository
{
    public Task<Lote?> ObtenerAsync(string finca, string codigo, CancellationToken ct) =>
        db.Lotes.AsNoTracking().FirstOrDefaultAsync(l => l.FincaCodigo == finca && l.Codigo == codigo, ct);

    public async Task<IReadOnlyList<Lote>> ListarPorFincaAsync(string finca, CancellationToken ct) =>
        await db.Lotes.AsNoTracking().Where(l => l.FincaCodigo == finca).OrderBy(l => l.Codigo).ToListAsync(ct);
}

public sealed class AplicacionRepository(AppDbContext db) : IAplicacionRepository
{
    private static readonly SemaphoreSlim EscrituraSqlite = new(1, 1);

    private sealed record Fila(string LoteCodigo, string ProductoCodigo, DateTime FechaHoraFinUtc,
        DateTime ReingresoDesdeUtc, DateTime CosechaDesdeUtc, bool DosisExcedida);

    private static readonly System.Linq.Expressions.Expression<Func<Aplicacion, Fila>> Proyeccion =
        a => new Fila(a.LoteCodigo, a.ProductoCodigo, a.FechaHoraFinUtc, a.ReingresoDesdeUtc, a.CosechaDesdeUtc, a.DosisExcedida);

    public Task<Aplicacion?> ObtenerPorIdempotencyKeyAsync(string finca, string key, CancellationToken ct) =>
        db.Aplicaciones.AsNoTracking().FirstOrDefaultAsync(a => a.FincaCodigo == finca && a.IdempotencyKey == key, ct);

    public async Task<bool> AgregarAsync(Aplicacion aplicacion, CancellationToken ct)
    {
        // SQLite admite un solo escritor: se encolan las escrituras en el proceso en vez de depender de los
        // reintentos por SQLITE_BUSY (esperas largas). No hace falta con SQL Server (bloqueo por fila) en TEST/PRD.
        await EscrituraSqlite.WaitAsync(ct);
        db.Aplicaciones.Add(aplicacion);
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqliteException { SqliteErrorCode: 19 } && aplicacion.IdempotencyKey is not null)
        {
            db.Entry(aplicacion).State = EntityState.Detached;
            return false;
        }
        finally
        {
            EscrituraSqlite.Release();
        }
    }

    public async Task<ILookup<string, AplicacionVigente>> ObtenerVigentesAsync(
        string finca, IReadOnlyCollection<string>? lotes, CancellationToken ct)
    {
        // Paso 1: máximos por lote sobre TODAS las aplicaciones (nunca una ventana de las últimas N, causa raíz
        // del incidente de la v1). Cada MAX es una búsqueda en el índice (FincaCodigo, LoteCodigo, fecha).
        var lotesFinca = db.Lotes.AsNoTracking().Where(l => l.FincaCodigo == finca);
        if (lotes is not null) lotesFinca = lotesFinca.Where(l => lotes.Contains(l.Codigo));

        var maximos = (await lotesFinca
            .Select(l => new
            {
                Lote = l.Codigo,
                Cosecha = db.Aplicaciones.Where(a => a.FincaCodigo == finca && a.LoteCodigo == l.Codigo).Max(a => (DateTime?)a.CosechaDesdeUtc),
                Reingreso = db.Aplicaciones.Where(a => a.FincaCodigo == finca && a.LoteCodigo == l.Codigo).Max(a => (DateTime?)a.ReingresoDesdeUtc),
            })
            .ToListAsync(ct))
            .Where(m => m.Cosecha is not null)
            .ToDictionary(m => m.Lote);

        if (maximos.Count == 0) return Array.Empty<string>().ToLookup(x => x, _ => default(AplicacionVigente)!);

        // Paso 2: solo las filas que pueden decidir un estado: desde el menor de los máximos por lote (un rango
        // de fechas corto e indexado), más las de dosis excedida. El filtro exacto por lote se hace en memoria.
        var desdeCosecha = maximos.Values.Min(m => m.Cosecha!.Value);
        var desdeReingreso = maximos.Values.Min(m => m.Reingreso!.Value);
        // Tres consultas por rango unidas con UNION: un único OR hacía que SQLite recorriera todo el índice de la finca.
        var excedida = true;
        var deFinca = db.Aplicaciones.AsNoTracking().Where(a => a.FincaCodigo == finca);
        if (lotes is not null) deFinca = deFinca.Where(a => lotes.Contains(a.LoteCodigo));
        var candidatas = deFinca.Where(a => a.CosechaDesdeUtc >= desdeCosecha)
            .Union(deFinca.Where(a => a.ReingresoDesdeUtc >= desdeReingreso))
            // Comparación explícita "= @true": SQLite no usa una columna booleana sola como clave de índice.
            .Union(deFinca.Where(a => a.DosisExcedida == excedida))
            .Select(Proyeccion);

        var lista = await candidatas.ToListAsync(ct);
        var filas = lista
            .Where(f => maximos.TryGetValue(f.LoteCodigo, out var m)
                && (f.DosisExcedida || f.CosechaDesdeUtc == m.Cosecha || f.ReingresoDesdeUtc == m.Reingreso));

        return filas.ToLookup(
            f => f.LoteCodigo,
            f => new AplicacionVigente(f.ProductoCodigo,
                DateTime.SpecifyKind(f.FechaHoraFinUtc, DateTimeKind.Utc),
                DateTime.SpecifyKind(f.ReingresoDesdeUtc, DateTimeKind.Utc),
                DateTime.SpecifyKind(f.CosechaDesdeUtc, DateTimeKind.Utc),
                f.DosisExcedida));
    }
}
