using Aguacates.Application.Common;
using Aguacates.Domain.Aplicaciones;
using Aguacates.Domain.Lotes;
using Microsoft.EntityFrameworkCore;

namespace Aguacates.Infrastructure.Persistencia;

/// <summary>Datos iniciales de la sección 4.1 (sintéticos). La regla de 72 h no aplica a la carga histórica (S-03).</summary>
public static class DatosIniciales
{
    public const string Finca = "LE";

    private static readonly (string Codigo, decimal Area)[] LotesEjemplo =
    [
        ("LE-01", 4.20m), ("LE-02", 3.85m), ("LE-03", 5.10m), ("LE-04", 2.60m), ("LE-05", 4.75m), ("LE-06", 3.30m),
    ];

    private static readonly (string Lote, string Producto, decimal Cantidad, string Cedula, string Fin)[] AplicacionesEjemplo =
    [
        ("LE-05", "INS-02", 2.80m, "93412877", "2026-10-25T09:10:00-05:00"),
        ("LE-01", "INS-02", 2.40m, "1094556123", "2026-11-02T15:40:00-05:00"),
        ("LE-03", "FUN-02", 3.00m, "1094556123", "2026-11-12T07:30:00-05:00"),
        ("LE-01", "INS-01", 1.50m, "1110482395", "2026-11-16T10:15:00-05:00"),
        ("LE-04", "INS-01", 1.20m, "93412877", "2026-11-18T11:00:00-05:00"),
        ("LE-02", "FUN-01", 10.00m, "1110482395", "2026-11-18T16:00:00-05:00"),
        ("LE-05", "FER-01", 18.00m, "1094556123", "2026-11-19T04:50:00-05:00"),
    ];

    /// <summary>48 lotes y 196 ha: los 6 de ejemplo (23,80 ha) más 42 sintéticos de 4,10 ha (S-01).</summary>
    public static IEnumerable<Lote> Lotes() =>
        LotesEjemplo.Select(l => new Lote(l.Codigo, Finca, l.Area))
            .Concat(Enumerable.Range(7, 42).Select(i => new Lote($"LE-{i:00}", Finca, 4.10m)));

    public static async Task CargarAsync(AppDbContext db, ICatalogoProductos catalogo, CancellationToken ct = default)
    {
        await db.Database.EnsureCreatedAsync(ct);
        // WAL: los lectores no bloquean al escritor (20 registros concurrentes mientras los coordinadores consultan).
        await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;", ct);
        if (await db.Lotes.AnyAsync(ct)) return;

        var lotes = Lotes().ToList();
        db.Lotes.AddRange(lotes);
        foreach (var a in AplicacionesEjemplo)
        {
            var fin = DateTimeOffset.Parse(a.Fin);
            db.Aplicaciones.Add(Aplicacion.Registrar(
                lotes.Single(l => l.Codigo == a.Lote), catalogo.Buscar(a.Producto)!, a.Cantidad, a.Cedula,
                fin, fin, registradaPor: "carga-inicial"));
        }
        await db.SaveChangesAsync(ct);
    }
}
