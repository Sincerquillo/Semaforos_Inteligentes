using System.Globalization;
using Semaforos_Inteligentes.Web.Entities;
using Semaforos_Inteligentes.Web.Services.Estado;

namespace Semaforos_Inteligentes.Web.Services.Coordinacion;

/// <summary>
/// Reglas de la coordinación A–B (sección 7.2), como las confirmó el equipo el
/// 2026-12-05. No tiene reloj ni red: recibe la hora y el estado de A y de B, y decide
/// qué pedirle a cada intersección. Así se puede probar segundo a segundo.
///
/// <para><b>Regla 1 — Corredor Este–Oeste.</b></para>
/// <list type="bullet">
/// <item>Se activa cuando los 6 sensores de un sentido están llenos 4 s seguidos: hacia
/// el este, Oeste de A y Oeste de B; hacia el oeste, Este de B y Este de A.</item>
/// <item>Mientras dura, A y B dan verde a Este y Oeste a la vez, pero solo a los que
/// tienen vehículos (Always-Red). Eso lo hace cada controlador.</item>
/// <item>Termina cuando Este y Oeste quedan sin vehículos en A y en B (después del verde
/// mínimo), o a los 35 s si esperan vehículos en Norte o Sur. Si se corta a los 35 s,
/// no vuelve hasta que esos accesos reciban verde.</item>
/// <item>Una emergencia en A o en B lo corta enseguida.</item>
/// </list>
///
/// <para><b>Regla 2 — Retención hacia la vía receptora.</b></para>
/// <list type="bullet">
/// <item>Una vía está llena con sus 3 sensores activos 3 s seguidos.</item>
/// <item>Si el Oeste de B está lleno, se retiene el Oeste de A; si el Este de A está
/// lleno, se retiene el Este de B. El retenido no recibe verde.</item>
/// <item>La espera con vehículos dura 20 s como máximo. Después el acceso se libera
/// aunque la vía siga llena, conserva su lugar en la fila y no se vuelve a retener
/// hasta que reciba verde.</item>
/// <item>No hay retenciones mientras el corredor está activo.</item>
/// <item>Si el acceso que alimenta también está lleno, ese sentido tiene sus 6 sensores
/// llenos: es tránsito denso y no se retiene, porque a los 4 s llega el corredor
/// (decisión del equipo del 2026-12-06).</item>
/// </list>
/// </summary>
public sealed class ReglasCoordinacion
{
    private const string A = "A";
    private const string B = "B";

    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-DO");

    /// <summary>Los 6 accesos de cada sentido (índice = SentidoCorredor).</summary>
    private static readonly (string Interseccion, Orientacion Acceso)[][] AccesosDeSentido =
    [
        [(A, Orientacion.Oeste), (B, Orientacion.Oeste)],
        [(B, Orientacion.Este), (A, Orientacion.Este)],
    ];

    private static readonly (string Interseccion, Orientacion Acceso)[] EsteYOeste =
        [(A, Orientacion.Este), (A, Orientacion.Oeste), (B, Orientacion.Este), (B, Orientacion.Oeste)];

    private static readonly (string Interseccion, Orientacion Acceso)[] NorteYSur =
        [(A, Orientacion.Norte), (A, Orientacion.Sur), (B, Orientacion.Norte), (B, Orientacion.Sur)];

    /// <summary>Regla 2: la vía receptora y el acceso que la alimenta (PC-06: B está al este de A).</summary>
    private static readonly ((string Interseccion, Orientacion Acceso) Receptora, (string Interseccion, Orientacion Acceso) Alimentador)[] Pares =
    [
        ((B, Orientacion.Oeste), (A, Orientacion.Oeste)),
        ((A, Orientacion.Este), (B, Orientacion.Este)),
    ];

    private readonly DateTime?[] _llenoDesde = new DateTime?[2];
    private readonly Dictionary<(string, Orientacion), DateTime> _receptoraLlenaDesde = [];
    private readonly HashSet<(string, Orientacion)> _esperandoNorteSur = [];
    private readonly Dictionary<(string, Orientacion), Retencion> _retenciones = [];
    private readonly HashSet<(string, Orientacion)> _exentos = [];
    private Corredor? _corredor;

    public ParametrosCoordinacion Parametros { get; set; } = ParametrosCoordinacion.PorDefecto;

    public ResultadoCoordinacion Evaluar(DateTime ahora, VistaInterseccion a, VistaInterseccion b)
    {
        var eventos = new List<EventoDecidido>();
        var ca = a.Controlador;
        var cb = b.Controlador;
        bool coordinacionEnA = ca?.Coordinacion is not null;

        if (ca is null || cb is null)
        {
            string falta = ca is null && cb is null ? "de A ni de B" : ca is null ? "de A" : "de B";
            Reiniciar(eventos, $"No hay datos actualizados {falta}.");
            var enPausa = new VistaCoordinacion("SinDatos",
                $"Coordinación en pausa: no hay datos actualizados {falta}. Cada intersección sigue su propia fila.",
                null, [], [], [], coordinacionEnA, Parametros);
            return new ResultadoCoordinacion(PedidoCoordinacion.Normal, PedidoCoordinacion.Normal, eventos, enPausa);
        }

        VistaAcceso Acceso((string Interseccion, Orientacion Acceso) x) =>
            (x.Interseccion == A ? ca : cb).Accesos[(int)x.Acceso];
        bool Lleno((string, Orientacion) x) => Acceso(x).Ocupacion == 3;
        bool ConVehiculos((string, Orientacion) x) => Acceso(x).Ocupacion > 0;
        bool EnVerde((string, Orientacion) x) => Acceso(x).Luz == nameof(ColorSemaforo.Verde);
        bool EnRojo((string, Orientacion) x) => Acceso(x).Luz == nameof(ColorSemaforo.Rojo);

        // 1. Desde cuándo están llenos los sentidos y las vías receptoras.
        for (int s = 0; s < AccesosDeSentido.Length; s++)
        {
            _llenoDesde[s] = AccesosDeSentido[s].All(x => Lleno(x)) ? (_llenoDesde[s] ?? ahora) : null;
        }
        foreach (var (receptora, _) in Pares)
        {
            if (Lleno(receptora))
            {
                _receptoraLlenaDesde.TryAdd(receptora, ahora);
            }
            else
            {
                _receptoraLlenaDesde.Remove(receptora);
            }
        }
        // Quien ya recibió verde (o se quedó sin vehículos) ya fue atendido.
        _esperandoNorteSur.RemoveWhere(x => EnVerde(x) || !ConVehiculos(x));
        _exentos.RemoveWhere(x => EnVerde(x) || !ConVehiculos(x));

        bool emergencia = HayEmergencia(ca) || HayEmergencia(cb);

        // 2. ¿Termina el corredor?
        if (_corredor is { } corredor)
        {
            if (EsteYOeste.Any(x => ConVehiculos(x)))
            {
                corredor.UltimaDeteccion = ahora;
            }
            var duracion = ahora - corredor.Desde;
            var esperan = NorteYSur.Where(x => ConVehiculos(x)).ToList();

            string? motivo = null;
            if (emergencia)
            {
                motivo = "Hay una emergencia en curso: el corredor se corta para atenderla.";
            }
            else if (duracion >= Ms(Parametros.VerdeMinimoMs) && ahora - corredor.UltimaDeteccion >= Ms(Parametros.ExtensionMs))
            {
                motivo = "Este y Oeste quedaron sin vehículos en A y en B.";
            }
            else if (duracion >= Ms(Parametros.MaximoCorredorMs) && esperan.Count > 0)
            {
                motivo = $"Llegó al máximo de {Segundos(Parametros.MaximoCorredorMs)} s con vehículos esperando en {Lista(esperan)}.";
                _esperandoNorteSur.UnionWith(esperan);
            }

            if (motivo is not null)
            {
                eventos.Add(new EventoDecidido(TipoEventoCoordinacion.CorredorDesactivado, A, null, motivo));
                _corredor = null;
            }
        }

        // 3. ¿Se activa el corredor? (si los dos sentidos cumplen, el que se llenó primero)
        if (_corredor is null && !emergencia && _esperandoNorteSur.Count == 0)
        {
            int elegido = -1;
            for (int s = 0; s < AccesosDeSentido.Length; s++)
            {
                if (_llenoDesde[s] is { } desde && ahora - desde >= Ms(Parametros.ActivacionMs)
                    && (elegido < 0 || desde < _llenoDesde[elegido]!.Value))
                {
                    elegido = s;
                }
            }
            if (elegido >= 0)
            {
                var sentido = (SentidoCorredor)elegido;
                _corredor = new Corredor(sentido, ahora);
                string motivo = $"Sentido {NombreSentido(sentido)}: los 6 sensores ({TextoAccesos(sentido)}) llenos durante "
                    + $"{Segundos(Parametros.ActivacionMs)} s.";
                if (!coordinacionEnA)
                {
                    motivo += " Solo se aplica en B: A no acepta el comando de coordinación (firmware anterior a la Fase 6B).";
                }
                eventos.Add(new EventoDecidido(TipoEventoCoordinacion.CorredorActivado, A, null, motivo));
            }
        }

        // 4. Retenciones (regla 2).
        foreach (var (receptora, alimentador) in Pares)
        {
            bool aplicable = alimentador.Interseccion == B || coordinacionEnA;
            bool llena = _receptoraLlenaDesde.TryGetValue(receptora, out var llenaDesde)
                && ahora - llenaDesde >= Ms(Parametros.SaturacionMs);
            bool esperando = ConVehiculos(alimentador) && EnRojo(alimentador);
            // Con el que alimenta también lleno, el sentido tiene sus 6 sensores llenos: lo resuelve el corredor.
            bool alimentadorLleno = Lleno(alimentador);

            if (_retenciones.TryGetValue(alimentador, out var retencion))
            {
                // Los 20 s cuentan solo mientras hay vehículos esperando en rojo.
                retencion.EsperaDesde = esperando ? (retencion.EsperaDesde ?? ahora) : null;

                string? fin = null;
                if (_corredor is not null)
                {
                    fin = "Se activó el corredor Este–Oeste: no hay retenciones mientras dure.";
                }
                else if (!aplicable)
                {
                    fin = "A dejó de aceptar el comando de coordinación.";
                }
                else if (!llena)
                {
                    fin = $"La vía receptora ({Nombre(receptora)}) ya no está llena.";
                }
                else if (alimentadorLleno)
                {
                    fin = $"{Nombre(alimentador)} también está lleno: es tránsito denso y se espera el corredor Este–Oeste.";
                }
                else if (retencion.EsperaDesde is { } espera && ahora - espera >= Ms(Parametros.RetencionMaximaMs))
                {
                    fin = $"Llegó al máximo de {Segundos(Parametros.RetencionMaximaMs)} s de espera: el acceso se libera "
                        + "aunque la vía receptora siga llena.";
                    _exentos.Add(alimentador);
                }

                if (fin is not null)
                {
                    _retenciones.Remove(alimentador);
                    eventos.Add(new EventoDecidido(TipoEventoCoordinacion.RetencionFinalizada,
                        alimentador.Interseccion, alimentador.Acceso, fin));
                }
            }
            else if (llena && aplicable && !alimentadorLleno && _corredor is null && !_exentos.Contains(alimentador))
            {
                _retenciones[alimentador] = new Retencion(receptora, ahora) { EsperaDesde = esperando ? ahora : null };
                eventos.Add(new EventoDecidido(TipoEventoCoordinacion.RetencionIniciada,
                    alimentador.Interseccion, alimentador.Acceso,
                    $"La vía receptora ({Nombre(receptora)}) está llena: sus 3 sensores activos durante "
                    + $"{Segundos(Parametros.SaturacionMs)} s."));
            }
        }

        return new ResultadoCoordinacion(Pedido(A), Pedido(B), eventos, Vista(ahora, Acceso, coordinacionEnA));
    }

    private PedidoCoordinacion Pedido(string interseccion)
    {
        if (_corredor is not null)
        {
            return new PedidoCoordinacion(true, []);
        }
        var retenidos = _retenciones.Keys
            .Where(clave => clave.Item1 == interseccion)
            .Select(clave => clave.Item2)
            .Order()
            .ToArray();
        return retenidos.Length == 0 ? PedidoCoordinacion.Normal : new PedidoCoordinacion(false, retenidos);
    }

    /// <summary>Sin datos de A o de B no se puede coordinar: todo vuelve al modo normal.</summary>
    private void Reiniciar(List<EventoDecidido> eventos, string motivo)
    {
        if (_corredor is not null)
        {
            eventos.Add(new EventoDecidido(TipoEventoCoordinacion.CorredorDesactivado, A, null, $"{motivo} El corredor se desactiva."));
            _corredor = null;
        }
        foreach (var alimentador in _retenciones.Keys.OrderBy(clave => clave.Item1).ToList())
        {
            eventos.Add(new EventoDecidido(TipoEventoCoordinacion.RetencionFinalizada, alimentador.Item1, alimentador.Item2,
                $"{motivo} La retención termina."));
        }
        _retenciones.Clear();
        Array.Clear(_llenoDesde);
        _receptoraLlenaDesde.Clear();
        _esperandoNorteSur.Clear();
        _exentos.Clear();
    }

    private VistaCoordinacion Vista(DateTime ahora, Func<(string, Orientacion), VistaAcceso> acceso, bool coordinacionEnA)
    {
        var sentidos = Enumerable.Range(0, AccesosDeSentido.Length)
            .Select(s => new VistaSentido(
                NombreSentido((SentidoCorredor)s),
                TextoAccesos((SentidoCorredor)s),
                AccesosDeSentido[s].Sum(x => acceso(x).Sensores.Count(activo => activo)),
                _llenoDesde[s] is { } desde ? Redondear(ahora - desde) : null))
            .ToArray();

        var retenciones = _retenciones
            .OrderBy(par => par.Key.Item1)
            .Select(par => new VistaRetencion(
                par.Key.Item1,
                par.Key.Item2.ToString(),
                Nombre(par.Value.Receptora),
                par.Value.Desde,
                par.Value.EsperaDesde is { } espera ? Redondear(ahora - espera) : null))
            .ToArray();

        var esperando = _esperandoNorteSur.Select(Nombre).Order().ToArray();

        VistaCorredor? corredor = null;
        string estado;
        string detalle;
        if (_corredor is { } c)
        {
            corredor = new VistaCorredor(NombreSentido(c.Sentido), c.Desde, Redondear(ahora - c.Desde));
            estado = "Corredor";
            detalle = $"Corredor Este–Oeste activo (sentido {NombreSentido(c.Sentido)}): A y B dan verde a Este y Oeste "
                + "a la vez, solo a los que tienen vehículos.";
        }
        else if (retenciones.Length > 0)
        {
            estado = "Retencion";
            detalle = string.Join(" ", retenciones.Select(r =>
                $"{r.Acceso} de {r.Interseccion} retenido: la vía receptora ({r.ViaReceptora}) está llena."));
        }
        else
        {
            estado = "Normal";
            detalle = "Sin coordinación activa: cada intersección sigue su propia fila.";
        }
        if (esperando.Length > 0)
        {
            detalle += $" El corredor no vuelve hasta que reciban verde: {string.Join(", ", esperando)}.";
        }
        if (!coordinacionEnA)
        {
            detalle += " A no acepta el comando de coordinación (su firmware es anterior a la Fase 6B): "
                + "el corredor y las retenciones se aplican solo en B.";
        }

        return new VistaCoordinacion(estado, detalle, corredor, retenciones, sentidos, esperando, coordinacionEnA, Parametros);
    }

    private static bool HayEmergencia(VistaControlador controlador) =>
        controlador.Emergencia is not null || controlador.Turno == nameof(TurnoControlador.Emergencia);

    private static TimeSpan Ms(int milisegundos) => TimeSpan.FromMilliseconds(milisegundos);

    private static string Segundos(int milisegundos) => (milisegundos / 1000.0).ToString("0.#", Cultura);

    private static double Redondear(TimeSpan tiempo) => Math.Round(tiempo.TotalSeconds, 1);

    private static string Nombre((string Interseccion, Orientacion Acceso) x) => $"{x.Acceso} de {x.Interseccion}";

    private static string Lista(IEnumerable<(string, Orientacion)> accesos) => string.Join(", ", accesos.Select(Nombre));

    public static string NombreSentido(SentidoCorredor sentido) =>
        sentido == SentidoCorredor.OesteEste ? "Oeste → Este" : "Este → Oeste";

    public static string TextoAccesos(SentidoCorredor sentido) =>
        sentido == SentidoCorredor.OesteEste ? "Oeste de A y Oeste de B" : "Este de B y Este de A";

    private sealed class Corredor(SentidoCorredor sentido, DateTime desde)
    {
        public SentidoCorredor Sentido { get; } = sentido;
        public DateTime Desde { get; } = desde;
        public DateTime UltimaDeteccion { get; set; } = desde;
    }

    private sealed class Retencion((string Interseccion, Orientacion Acceso) receptora, DateTime desde)
    {
        public (string Interseccion, Orientacion Acceso) Receptora { get; } = receptora;
        public DateTime Desde { get; } = desde;

        /// <summary>Desde cuándo hay vehículos esperando en rojo en el acceso retenido.</summary>
        public DateTime? EsperaDesde { get; set; }
    }
}
