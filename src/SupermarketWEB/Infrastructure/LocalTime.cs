namespace SupermarketWEB.Infrastructure;

/// <summary>
/// Conversión entre las fechas UTC que se almacenan y los días locales que ve el usuario.
/// </summary>
public static class LocalTime
{
    public static DateOnly Today(this TimeProvider timeProvider) =>
        DateOnly.FromDateTime(timeProvider.GetLocalNow().DateTime);

    /// <summary>
    /// Instante UTC en el que empieza el día local indicado.
    /// </summary>
    /// <remarks>
    /// Donde el horario de verano empieza a medianoche (p. ej. America/Santiago), las 00:00 de ese día
    /// no existen: el día empieza cuando el reloj salta, con la diferencia horaria que regía antes.
    /// </remarks>
    public static DateTime StartOfDayUtc(this TimeProvider timeProvider, DateOnly day)
    {
        var zone = timeProvider.LocalTimeZone;
        var midnight = day.ToDateTime(TimeOnly.MinValue);

        if (!zone.IsInvalidTime(midnight))
        {
            return TimeZoneInfo.ConvertTimeToUtc(midnight, zone);
        }

        return DateTime.SpecifyKind(midnight - zone.GetUtcOffset(midnight.AddTicks(-1)), DateTimeKind.Utc);
    }

    /// <summary>
    /// Instante UTC en el que termina el día local indicado (límite exclusivo). El último día
    /// representable no tiene día siguiente, así que su fin es <see cref="DateTime.MaxValue"/>.
    /// </summary>
    public static DateTime EndOfDayUtc(this TimeProvider timeProvider, DateOnly day) =>
        day == DateOnly.MaxValue
            ? DateTime.SpecifyKind(DateTime.MaxValue, DateTimeKind.Utc)
            : timeProvider.StartOfDayUtc(day.AddDays(1));

    public static DateTime ToLocal(this TimeProvider timeProvider, DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), timeProvider.LocalTimeZone);
}
