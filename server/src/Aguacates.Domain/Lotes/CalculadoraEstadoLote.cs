namespace Aguacates.Domain.Lotes;

/// <summary>
/// Calcula el estado de cosecha de un lote con TODAS sus aplicaciones (sin ventana: el incidente de
/// la v1 vino de leer solo las 500 más recientes de la finca). El estado siempre es explícito; el
/// cliente nunca lo deduce de una fecha nula (D-06).
/// </summary>
public static class CalculadoraEstadoLote
{
    public static EstadoLote Calcular(Lote lote, IReadOnlyCollection<AplicacionVigente> aplicaciones, DateTime ahoraUtc)
    {
        if (aplicaciones.Count == 0)
            return new EstadoLote(lote.Codigo, lote.AreaHa, EstadoCosecha.HABILITADO, null, null, null);

        var reingresoDesde = aplicaciones.Max(a => a.ReingresoDesdeUtc);
        var cosechaDesde = aplicaciones.Max(a => a.CosechaDesdeUtc);

        // Bloqueado hasta que el laboratorio lo libere (fuera de esta funcionalidad), aunque hayan vencido los períodos (S-08).
        var excedidas = aplicaciones.Where(a => a.DosisExcedida).ToList();
        if (excedidas.Count > 0)
        {
            var bloqueante = excedidas.MaxBy(a => a.FechaHoraFinUtc)!;
            return new EstadoLote(lote.Codigo, lote.AreaHa, EstadoCosecha.BLOQUEADO, reingresoDesde, cosechaDesde,
                new Determinante(bloqueante.ProductoCodigo, bloqueante.FechaHoraFinUtc));
        }

        // Determinante: la aplicación que fija la fecha de cosecha; en empate, la de fin más reciente (S-07).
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
