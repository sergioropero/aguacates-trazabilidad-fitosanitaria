using Aguacates.Domain.Fechas;

namespace Aguacates.Domain.Aplicaciones;

/// <summary>Reglas de negocio puras del glosario. Sin E/S ni reloj: toda entrada es explícita.</summary>
public static class ReglasFitosanitarias
{
    /// <summary>Período de reingreso: horas contadas desde el fin de la aplicación.</summary>
    public static DateTime ReingresoDesde(DateTime finUtc, int reingresoHoras) => finUtc.AddHours(reingresoHoras);

    /// <summary>
    /// Carencia en días calendario de Colombia: con 7 días, una aplicación terminada en cualquier
    /// momento del 3-nov permite cosechar desde las 00:00 del 10-nov. Cosechar también exige que el
    /// reingreso haya terminado, así que el resultado es la más tardía de ambas (S-05, S-06).
    /// </summary>
    public static DateTime CosechaDesde(DateTime finUtc, int carenciaDias, DateTime reingresoDesdeUtc)
    {
        var diaLocal = DateOnly.FromDateTime(HoraColombia.ALocal(finUtc).DateTime);
        var finCarencia = HoraColombia.MedianocheLocalEnUtc(diaLocal.AddDays(carenciaDias));
        return finCarencia > reingresoDesdeUtc ? finCarencia : reingresoDesdeUtc;
    }

    /// <summary>Solo una dosis estrictamente mayor que la máxima de la etiqueta bloquea el lote (S-04).</summary>
    public static bool DosisExcedida(decimal dosisPorHa, decimal dosisMaximaPorHa) => dosisPorHa > dosisMaximaPorHa;
}
