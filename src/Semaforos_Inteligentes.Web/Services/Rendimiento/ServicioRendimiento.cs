using Microsoft.EntityFrameworkCore;
using Semaforos_Inteligentes.Web.Data;
using Semaforos_Inteligentes.Web.Entities;

namespace Semaforos_Inteligentes.Web.Services.Rendimiento;

/// <summary>Cuándo arrancó la aplicación: es el inicio del periodo «sesión» (7C-3).</summary>
public sealed class InicioAplicacion(TimeProvider reloj)
{
    public DateTime DesdeUtc { get; } = reloj.GetUtcNow().UtcDateTime;
}

public enum PeriodoRendimiento
{
    /// <summary>Desde que arrancó la aplicación.</summary>
    Sesion,

    /// <summary>Un día elegido, en hora de Santo Domingo.</summary>
    Dia,
}

/// <param name="Interseccion">"A", "B" o "AB" (las dos).</param>
public sealed record FiltroRendimiento(PeriodoRendimiento Periodo, DateOnly Dia, string Interseccion);

/// <param name="EsperaMediaS">Segundos desde que un acceso empieza a pedir paso hasta su verde; null sin esperas medidas.</param>
/// <param name="TiempoHastaVerdeS">De las emergencias atendidas: segundos desde la solicitud hasta su verde.</param>
public sealed record IndicadoresRendimiento(
    int ActivacionesSensores,
    int TurnosVerde,
    double? EsperaMediaS,
    int EsperasMedidas,
    int EmergenciasAtendidas,
    double? TiempoHastaVerdeS);

/// <summary>Activaciones de sensores de un acceso en cada intervalo del mapa de calor.</summary>
public sealed record FilaDemanda(string Interseccion, Orientacion Acceso, IReadOnlyList<int> Activaciones);

public sealed record MapaDemanda(IReadOnlyList<DateTime> InicioColumnasUtc, TimeSpan Intervalo, IReadOnlyList<FilaDemanda> Filas)
{
    public int Maximo => Filas.Count == 0 ? 0 : Filas.Max(f => f.Activaciones.DefaultIfEmpty(0).Max());
}

/// <summary>Cómo terminaron los verdes de una intersección. Motivo null = sin dato (firmware anterior a la 6B).</summary>
public sealed record FinesVerde(string Interseccion, IReadOnlyDictionary<MotivoFinVerde, int> PorMotivo, int SinDato)
{
    public int Total => PorMotivo.Values.Sum() + SinDato;
}

public sealed record EsperaAcceso(string Interseccion, Orientacion Acceso, double? MediaS, int Cantidad);

public sealed record ResultadoRendimiento(
    FiltroRendimiento Filtro,
    DateTime DesdeUtc,
    DateTime HastaUtc,
    IReadOnlyList<string> Intersecciones,
    IndicadoresRendimiento Indicadores,
    MapaDemanda Demanda,
    IReadOnlyList<FinesVerde> Fines,
    IReadOnlyList<EsperaAcceso> Esperas)
{
    public bool SinDatos => Indicadores.ActivacionesSensores == 0 && Indicadores.TurnosVerde == 0
        && Fines.All(f => f.Total == 0) && Indicadores.EmergenciasAtendidas == 0;
}

/// <summary>
/// Rendimiento (sección 8.3, pantalla 4, y 7C-3): métricas descriptivas calculadas con los
/// eventos guardados, sin estadística avanzada ni predicciones. Solo lee la base.
/// <list type="bullet">
/// <item>Se cuentan activaciones de sensores (un sensor que empieza a detectar), no vehículos.</item>
/// <item>Turnos de verde: cada vez que una luz pasó a verde (en el corredor, Este y Oeste cuentan por separado).</item>
/// <item>Espera hasta el verde: desde que un acceso en rojo empieza a pedir paso hasta que recibe
/// el verde. Si los vehículos se van antes, esa espera no cuenta. Solo se mide dentro del periodo.</item>
/// <item>Cómo terminó cada verde: el campo "fin" de cada amarillo (F0-10). Con un firmware
/// anterior a la 6B, esos verdes quedan «sin dato».</item>
/// </list>
/// </summary>
public sealed class ServicioRendimiento
{
    private static readonly int[] MinutosPosibles = [1, 5, 10, 15, 30, 60, 120, 180, 360, 720, 1440];
    private const int MaximoColumnas = 24;

    private readonly SemaforosContext _bd;
    private readonly InicioAplicacion _inicio;
    private readonly TimeProvider _reloj;

    public ServicioRendimiento(SemaforosContext bd, InicioAplicacion inicio, TimeProvider reloj)
    {
        _bd = bd;
        _inicio = inicio;
        _reloj = reloj;
    }

    public async Task<ResultadoRendimiento> CalcularAsync(FiltroRendimiento filtro, CancellationToken cancelacion)
    {
        var ahora = _reloj.GetUtcNow().UtcDateTime;
        var (desde, hasta) = filtro.Periodo == PeriodoRendimiento.Sesion
            ? (_inicio.DesdeUtc, ahora)
            : HoraLocal.Dia(filtro.Dia);
        string[] codigos = filtro.Interseccion switch
        {
            "A" => ["A"],
            "B" => ["B"],
            _ => ["A", "B"],
        };

        var sensores = await _bd.EventosSensor.AsNoTracking()
            .Where(e => e.FechaUtc >= desde && e.FechaUtc < hasta && codigos.Contains(e.Sensor.Acceso.Interseccion.Codigo))
            .Select(e => new Evento(e.FechaUtc, e.Id, e.Sensor.Acceso.Interseccion.Codigo, e.Sensor.Acceso.Orientacion,
                e.Sensor.Posicion, e.Detecta, null))
            .ToListAsync(cancelacion);
        var luces = await _bd.CambiosSemaforo.AsNoTracking()
            .Where(c => c.FechaUtc >= desde && c.FechaUtc < hasta && codigos.Contains(c.Acceso.Interseccion.Codigo))
            .Select(c => new Evento(c.FechaUtc, c.Id, c.Acceso.Interseccion.Codigo, c.Acceso.Orientacion, 0, false, c.ColorNuevo))
            .ToListAsync(cancelacion);
        var amarillos = await _bd.EventosFase.AsNoTracking()
            .Where(f => f.FechaUtc >= desde && f.FechaUtc < hasta && f.Fase == FaseControlador.Amarillo
                && codigos.Contains(f.Interseccion.Codigo))
            .Select(f => new { f.Interseccion.Codigo, f.MotivoFin })
            .ToListAsync(cancelacion);
        var emergencias = await _bd.SolicitudesEmergencia.AsNoTracking()
            .Where(s => s.FechaVerdeUtc >= desde && s.FechaVerdeUtc < hasta && codigos.Contains(s.Acceso.Interseccion.Codigo))
            .Select(s => new { s.FechaRecepcionUtc, FechaVerdeUtc = s.FechaVerdeUtc!.Value })
            .ToListAsync(cancelacion);

        var esperas = MedirEsperas(sensores, luces);
        var indicadores = new IndicadoresRendimiento(
            sensores.Count(e => e.Detecta),
            luces.Count(l => l.Color == ColorSemaforo.Verde),
            esperas.Count == 0 ? null : esperas.Average(e => e.Segundos),
            esperas.Count,
            emergencias.Count,
            emergencias.Count == 0 ? null : emergencias.Average(e => (e.FechaVerdeUtc - e.FechaRecepcionUtc).TotalSeconds));

        var fines = codigos.Select(codigo =>
        {
            var deEsta = amarillos.Where(a => a.Codigo == codigo).ToList();
            var porMotivo = Enum.GetValues<MotivoFinVerde>()
                .ToDictionary(m => m, m => deEsta.Count(a => a.MotivoFin == m));
            return new FinesVerde(codigo, porMotivo, deEsta.Count(a => a.MotivoFin is null));
        }).ToList();

        var porAcceso = codigos.SelectMany(codigo => Enum.GetValues<Orientacion>().Select(acceso =>
        {
            var deEste = esperas.Where(e => e.Interseccion == codigo && e.Acceso == acceso).ToList();
            return new EsperaAcceso(codigo, acceso, deEste.Count == 0 ? null : deEste.Average(e => e.Segundos), deEste.Count);
        })).ToList();

        return new ResultadoRendimiento(filtro, desde, hasta, codigos, indicadores, Demanda(sensores, codigos, desde, hasta), fines, porAcceso);
    }

    /// <summary>
    /// Columnas del mapa de calor: una por hora en un día; en la sesión, el intervalo más
    /// corto (1, 5, 10, 15, 30 o 60 minutos…) con el que caben 24 columnas como máximo.
    /// </summary>
    private static MapaDemanda Demanda(List<Evento> sensores, string[] codigos, DateTime desde, DateTime hasta)
    {
        var duracion = hasta - desde;
        int minutos = MinutosPosibles.FirstOrDefault(m => Math.Ceiling(duracion.TotalMinutes / m) <= MaximoColumnas, 1440);
        var intervalo = TimeSpan.FromMinutes(minutos);
        // La primera columna empieza en un múltiplo del intervalo, en hora de Santo Domingo.
        var local = HoraLocal.DesdeUtc(desde);
        var inicioLocal = local.Date.AddMinutes(Math.Floor(local.TimeOfDay.TotalMinutes / minutos) * minutos);
        var primera = desde - (local - inicioLocal);
        int columnas = Math.Max(1, (int)Math.Ceiling((hasta - primera) / intervalo));
        var inicios = Enumerable.Range(0, columnas).Select(i => primera + i * intervalo).ToList();

        var filas = codigos.SelectMany(codigo => Enum.GetValues<Orientacion>().Select(acceso =>
        {
            var cuentas = new int[columnas];
            foreach (var e in sensores)
            {
                if (e.Detecta && e.Interseccion == codigo && e.Acceso == acceso)
                {
                    int columna = (int)((e.FechaUtc - primera) / intervalo);
                    if (columna >= 0 && columna < columnas)
                    {
                        cuentas[columna]++;
                    }
                }
            }
            return new FilaDemanda(codigo, acceso, cuentas);
        })).ToList();
        return new MapaDemanda(inicios, intervalo, filas);
    }

    /// <summary>
    /// Recorre los cambios de sensores y de luces en orden. Una espera empieza cuando un
    /// acceso con la luz en rojo pasa de no tener vehículos a tenerlos, y termina cuando
    /// recibe el verde. Hasta ver el primer cambio de luz de un acceso, su color no se
    /// conoce y no se mide nada (así una espera que empezó antes del periodo no se cuenta mal).
    /// </summary>
    private static List<(string Interseccion, Orientacion Acceso, double Segundos)> MedirEsperas(List<Evento> sensores, List<Evento> luces)
    {
        var resultado = new List<(string, Orientacion, double)>();
        var detecta = new Dictionary<(string, Orientacion), bool[]>();
        var color = new Dictionary<(string, Orientacion), ColorSemaforo>();
        var esperaDesde = new Dictionary<(string, Orientacion), DateTime>();

        // Si un sensor y una luz cambian en el mismo instante, primero la luz.
        foreach (var e in luces.Concat(sensores).OrderBy(e => e.FechaUtc).ThenBy(e => e.Color is null).ThenBy(e => e.Id))
        {
            var clave = (e.Interseccion, e.Acceso);
            if (e.Color is { } nuevo)
            {
                color[clave] = nuevo;
                if (nuevo == ColorSemaforo.Verde && esperaDesde.Remove(clave, out var inicio))
                {
                    resultado.Add((e.Interseccion, e.Acceso, (e.FechaUtc - inicio).TotalSeconds));
                }
                continue;
            }

            var bits = detecta.TryGetValue(clave, out var b) ? b : detecta[clave] = new bool[3];
            bool antes = bits.Any(x => x);
            if (e.Posicion is >= 1 and <= 3)
            {
                bits[e.Posicion - 1] = e.Detecta;
            }
            bool ahora = bits.Any(x => x);
            if (!antes && ahora && color.TryGetValue(clave, out var actual) && actual == ColorSemaforo.Rojo)
            {
                esperaDesde[clave] = e.FechaUtc;
            }
            else if (antes && !ahora)
            {
                esperaDesde.Remove(clave);   // los vehículos se fueron sin recibir verde: no cuenta
            }
        }
        return resultado;
    }

    /// <summary>Un cambio de sensor (Color null) o de luz, con lo necesario para los cálculos.</summary>
    private sealed record Evento(DateTime FechaUtc, long Id, string Interseccion, Orientacion Acceso, int Posicion, bool Detecta,
        ColorSemaforo? Color);
}
