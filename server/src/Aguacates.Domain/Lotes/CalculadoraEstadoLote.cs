namespace Aguacates.Domain.Lotes;

/// <summary>
/// Computes the harvest status of a plot from ALL its applications (no window: the v1 incident came
/// from reading only the latest 500 applications of the farm). The status is always explicit; the
/// client never infers it from a null date (D-06).
/// </summary>
public static class CalculadoraEstadoLote
{
    public static EstadoLote Calcular(Lote lote, IReadOnlyCollection<AplicacionVigente> aplicaciones, DateTime ahoraUtc)
    {
        if (aplicaciones.Count == 0)
            return new EstadoLote(lote.Codigo, lote.AreaHa, EstadoCosecha.HABILITADO, null, null, null);

        var reingresoDesde = aplicaciones.Max(a => a.ReingresoDesdeUtc);
        var cosechaDesde = aplicaciones.Max(a => a.CosechaDesdeUtc);

        // Blocked until the lab releases it (out of this slice), regardless of elapsed periods (S-08).
        var excedidas = aplicaciones.Where(a => a.DosisExcedida).ToList();
        if (excedidas.Count > 0)
        {
            var bloqueante = excedidas.MaxBy(a => a.FechaHoraFinUtc)!;
            return new EstadoLote(lote.Codigo, lote.AreaHa, EstadoCosecha.BLOQUEADO, reingresoDesde, cosechaDesde,
                new Determinante(bloqueante.ProductoCodigo, bloqueante.FechaHoraFinUtc));
        }

        // Determinant: the application that sets the harvest date; ties go to the latest end (S-07).
        var determinante = aplicaciones
            .OrderByDescending(a => a.CosechaDesdeUtc)
            .ThenByDescending(a => a.FechaHoraFinUtc)
            .First();

        var estado = ahoraUtc < reingresoDesde ? EstadoCosecha.RESTRINGIDO
            : ahoraUtc < cosechaDesde ? EstadoCosecha.EN_CARENCIA
            : EstadoCosecha.HABILITADO;

        return new EstadoLote(lote.Codigo, lote.AreaHa, estado, reingresoDesde, cosechaDesde,
            new Determinante(determinante.ProductoCodigo, determinante.FechaHoraFinUtc));
    }
}
