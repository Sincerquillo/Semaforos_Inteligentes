using System.Globalization;

namespace Semaforos_Inteligentes.Web.Services;

/// <summary>
/// Hora de Santo Domingo para mostrar las fechas. En la base todo se guarda en UTC
/// (sección 6.3, punto 8); en las pantallas se muestra la hora local, que es UTC−4 todo
/// el año (sin horario de verano).
/// </summary>
public static class HoraLocal
{
    public static readonly TimeZoneInfo Zona = BuscarZona();

    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-DO");

    private static TimeZoneInfo BuscarZona()
    {
        // Nombre IANA (Linux y Windows con ICU) y nombre de Windows; si ninguno existe, UTC−4 fijo.
        foreach (string id in new[] { "America/Santo_Domingo", "SA Western Standard Time" })
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
            {
                // Se prueba el siguiente nombre.
            }
        }
        return TimeZoneInfo.CreateCustomTimeZone("Santo Domingo", TimeSpan.FromHours(-4), "Santo Domingo (UTC−4)", "Santo Domingo (UTC−4)");
    }

    public static DateTime DesdeUtc(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Zona);

    /// <summary>Por ejemplo, «14:05:09».</summary>
    public static string Hora(DateTime utc) => DesdeUtc(utc).ToString("HH:mm:ss", Cultura);

    /// <summary>Por ejemplo, «06/12/2026 14:05:09».</summary>
    public static string FechaHora(DateTime utc) => DesdeUtc(utc).ToString("dd/MM/yyyy HH:mm:ss", Cultura);

    /// <summary>Por ejemplo, «2026-12-06 14:05:09», para el CSV (se ordena bien como texto).</summary>
    public static string FechaHoraOrdenable(DateTime utc) => DesdeUtc(utc).ToString("yyyy-MM-dd HH:mm:ss", Cultura);

    /// <summary>El día de hoy en Santo Domingo.</summary>
    public static DateOnly Hoy(TimeProvider reloj) => DateOnly.FromDateTime(DesdeUtc(reloj.GetUtcNow().UtcDateTime));

    /// <summary>Inicio y fin, en UTC, de un día de Santo Domingo.</summary>
    public static (DateTime DesdeUtc, DateTime HastaUtc) Dia(DateOnly dia)
    {
        var desde = TimeZoneInfo.ConvertTimeToUtc(dia.ToDateTime(TimeOnly.MinValue), Zona);
        return (desde, desde.AddDays(1));
    }
}
