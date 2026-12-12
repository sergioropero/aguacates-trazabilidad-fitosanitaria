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
        // SQLite allows a single writer: queue writes in-process instead of relying on SQLITE_BUSY retries
        // (long back-off). Not needed with SQL Server (row locks) in TEST/PRD.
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
        // Step 1: per-plot maxima over ALL applications (never a window of the latest N, root cause of
        // the v1 incident). Each MAX is an index seek on (FincaCodigo, LoteCodigo, date).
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

        // Step 2: only rows that can decide a status: from the smallest per-plot maximum on (a short,
        // indexed date range), plus over-dose rows. Exact per-plot filtering happens in memory.
        var desdeCosecha = maximos.Values.Min(m => m.Cosecha!.Value);
        var desdeReingreso = maximos.Values.Min(m => m.Reingreso!.Value);
        // Three range queries joined with UNION: a single OR made SQLite scan the whole farm index.
        var excedida = true;
        var deFinca = db.Aplicaciones.AsNoTracking().Where(a => a.FincaCodigo == finca);
        if (lotes is not null) deFinca = deFinca.Where(a => lotes.Contains(a.LoteCodigo));
        var candidatas = deFinca.Where(a => a.CosechaDesdeUtc >= desdeCosecha)
            .Union(deFinca.Where(a => a.ReingresoDesdeUtc >= desdeReingreso))
            // Explicit "= @true" comparison: a bare boolean column is not used as an index key by SQLite.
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
