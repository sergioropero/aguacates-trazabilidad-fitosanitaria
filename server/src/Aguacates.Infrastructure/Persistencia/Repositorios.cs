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
    public Task<Aplicacion?> ObtenerPorIdempotencyKeyAsync(string finca, string key, CancellationToken ct) =>
        db.Aplicaciones.AsNoTracking().FirstOrDefaultAsync(a => a.FincaCodigo == finca && a.IdempotencyKey == key, ct);

    public async Task<bool> AgregarAsync(Aplicacion aplicacion, CancellationToken ct)
    {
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
    }

    public async Task<ILookup<string, AplicacionVigente>> ObtenerVigentesAsync(
        string finca, IReadOnlyCollection<string>? lotes, CancellationToken ct)
    {
        var finca_ = db.Aplicaciones.AsNoTracking().Where(a => a.FincaCodigo == finca);
        if (lotes is not null) finca_ = finca_.Where(a => lotes.Contains(a.LoteCodigo));

        var maximos = finca_
            .GroupBy(a => a.LoteCodigo)
            .Select(g => new
            {
                Lote = g.Key,
                Cosecha = g.Max(a => a.CosechaDesdeUtc),
                Reingreso = g.Max(a => a.ReingresoDesdeUtc),
            });

        // Only the rows that can decide the status travel to memory: ALL applications are evaluated
        // by the database, never a window of the latest N (root cause of the v1 incident).
        var filas = await (
            from a in finca_
            join m in maximos on a.LoteCodigo equals m.Lote
            where a.DosisExcedida || a.CosechaDesdeUtc == m.Cosecha || a.ReingresoDesdeUtc == m.Reingreso
            select new { a.LoteCodigo, a.ProductoCodigo, a.FechaHoraFinUtc, a.ReingresoDesdeUtc, a.CosechaDesdeUtc, a.DosisExcedida })
            .ToListAsync(ct);

        return filas.ToLookup(
            f => f.LoteCodigo,
            f => new AplicacionVigente(f.ProductoCodigo,
                DateTime.SpecifyKind(f.FechaHoraFinUtc, DateTimeKind.Utc),
                DateTime.SpecifyKind(f.ReingresoDesdeUtc, DateTimeKind.Utc),
                DateTime.SpecifyKind(f.CosechaDesdeUtc, DateTimeKind.Utc),
                f.DosisExcedida));
    }
}
