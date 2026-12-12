using Aguacates.Domain.Fechas;

namespace Aguacates.Domain.Aplicaciones;

/// <summary>Pure business rules of the glossary. No I/O, no clock: every input is explicit.</summary>
public static class ReglasFitosanitarias
{
    /// <summary>Re-entry period: hours counted from the end of the application.</summary>
    public static DateTime ReingresoDesde(DateTime finUtc, int reingresoHoras) => finUtc.AddHours(reingresoHoras);

    /// <summary>
    /// Withholding period in calendar days of Colombia: with 7 days, an application finished at any
    /// time of 3-Nov allows harvesting from 00:00 of 10-Nov. Harvest also requires the re-entry
    /// period to be over, so the result is the later of both (S-05, S-06).
    /// </summary>
    public static DateTime CosechaDesde(DateTime finUtc, int carenciaDias, DateTime reingresoDesdeUtc)
    {
        var diaLocal = DateOnly.FromDateTime(HoraColombia.ALocal(finUtc).DateTime);
        var finCarencia = HoraColombia.MedianocheLocalEnUtc(diaLocal.AddDays(carenciaDias));
        return finCarencia > reingresoDesdeUtc ? finCarencia : reingresoDesdeUtc;
    }

    /// <summary>Only a dose strictly greater than the label maximum blocks the plot (S-04).</summary>
    public static bool DosisExcedida(decimal dosisPorHa, decimal dosisMaximaPorHa) => dosisPorHa > dosisMaximaPorHa;
}
