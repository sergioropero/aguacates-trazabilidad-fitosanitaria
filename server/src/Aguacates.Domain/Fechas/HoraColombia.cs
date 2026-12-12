namespace Aguacates.Domain.Fechas;

/// <summary>
/// Business calendar of the farms. Dates are stored in UTC, but withholding periods are counted
/// in calendar days of America/Bogota (D-05).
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
        // Colombia has no daylight saving time: a fixed offset is an exact fallback.
        return TimeZoneInfo.CreateCustomTimeZone("COT", TimeSpan.FromHours(-5), "Colombia", "COT");
    }

    public static DateTimeOffset ALocal(DateTime utc) =>
        TimeZoneInfo.ConvertTime(new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)), Zona);

    /// <summary>00:00 local time of the given calendar date, expressed in UTC.</summary>
    public static DateTime MedianocheLocalEnUtc(DateOnly fecha)
    {
        var local = fecha.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return new DateTimeOffset(local, Zona.GetUtcOffset(local)).UtcDateTime;
    }
}
