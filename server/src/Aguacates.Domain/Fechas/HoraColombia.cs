namespace Aguacates.Domain.Fechas;

/// <summary>
/// Calendario de negocio de las fincas. Las fechas se guardan en UTC, pero la carencia se cuenta
/// en días calendario de America/Bogota (D-05).
/// </summary>
public static class HoraColombia
{
    public static readonly TimeZoneInfo Zona = Resolver();

    private static TimeZoneInfo Resolver()
    {
        foreach (var id in new[] { "America/Bogota", "SA Pacific Standard Time" })
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
            catch (TimeZoneNotFoundException) { }
            catch (InvalidTimeZoneException) { }
        }
        // Colombia no tiene horario de verano: un offset fijo es un respaldo exacto.
        return TimeZoneInfo.CreateCustomTimeZone("COT", TimeSpan.FromHours(-5), "Colombia", "COT");
    }

    public static DateTimeOffset ALocal(DateTime utc) =>
        TimeZoneInfo.ConvertTime(new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)), Zona);

    /// <summary>00:00 hora local de la fecha calendario dada, expresada en UTC.</summary>
    public static DateTime MedianocheLocalEnUtc(DateOnly fecha)
    {
        var local = fecha.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return new DateTimeOffset(local, Zona.GetUtcOffset(local)).UtcDateTime;
    }
}
