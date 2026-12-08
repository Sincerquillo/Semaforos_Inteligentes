using Semaforos_Inteligentes.Web.Entities;
using Semaforos_Inteligentes.Web.Services.Arduino;
using Semaforos_Inteligentes.Web.Services.Estado;
using Semaforos_Inteligentes.Web.Services.Registro;

namespace Semaforos_Inteligentes.Web.Services.Coordinacion;

/// <summary>
/// Coordinación A–B en el servidor (secciones 6.2 y 7.2). Cada 250 ms lee el estado de
/// A y de B, aplica las <see cref="ReglasCoordinacion"/> y le envía a cada intersección
/// el comando X que le corresponde.
/// <list type="bullet">
/// <item>Mientras haya corredor o retención, repite el comando cada segundo. Si el
/// servidor se detiene, cada controlador vuelve solo al modo normal a los 3 s.</item>
/// <item>A recibe el comando solo si lo acepta: el emulador sí; el Arduino, desde la
/// Fase 6B. Mientras tanto, el corredor y las retenciones se aplican solo en B.</item>
/// <item>Cada activación o fin del corredor y cada retención se guarda en EventosCoordinacion.</item>
/// </list>
/// Los controladores siguen cuidando la seguridad: verde mínimo, amarillo y despeje.
/// </summary>
public sealed class ServicioCoordinacion : BackgroundService
{
    public static readonly TimeSpan Intervalo = TimeSpan.FromMilliseconds(250);

    /// <summary>Cada cuánto se repite el comando X mientras hay corredor o retención.</summary>
    public static readonly TimeSpan Repeticion = TimeSpan.FromSeconds(1);

    private readonly EstadoIntersecciones _estado;
    private readonly IReadOnlyDictionary<string, IControladorInterseccion> _controladores;
    private readonly ColaEventos _cola;
    private readonly IProveedorParametros _parametros;
    private readonly TimeProvider _reloj;
    private readonly ILogger<ServicioCoordinacion> _registro;
    private readonly ReglasCoordinacion _reglas = new();
    private readonly Dictionary<string, Envio> _envios = new() { ["A"] = new(), ["B"] = new() };
    private VistaCoordinacion _vista;

    public ServicioCoordinacion(
        EstadoIntersecciones estado,
        IEnumerable<IControladorInterseccion> controladores,
        ColaEventos cola,
        IProveedorParametros parametros,
        TimeProvider reloj,
        ILogger<ServicioCoordinacion> registro)
    {
        _estado = estado;
        _controladores = controladores.ToDictionary(controlador => controlador.Interseccion);
        _cola = cola;
        _parametros = parametros;
        _reloj = reloj;
        _registro = registro;
        _vista = new VistaCoordinacion("SinDatos", "La coordinación está arrancando.", null, [], [], [], false,
            ParametrosCoordinacion.PorDefecto);
    }

    /// <summary>Estado de la coordinación para el endpoint y la página.</summary>
    public VistaCoordinacion Obtener() => Volatile.Read(ref _vista);

    /// <summary>
    /// Nuevos parámetros guardados desde Administración (Fase 7C): se usan desde la próxima
    /// vuelta, sin reiniciar la aplicación. Los controladores siguen cuidando la seguridad.
    /// </summary>
    public void ActualizarParametros(ParametrosCoordinacion parametros)
    {
        _reglas.Parametros = parametros;
        _registro.LogInformation("Coordinación: parámetros nuevos {Parametros}.", parametros);
    }

    protected override async Task ExecuteAsync(CancellationToken detener)
    {
        try
        {
            var valores = await _parametros.ObtenerValoresAsync(ParametrosCoordinacion.Claves, detener);
            _reglas.Parametros = ParametrosCoordinacion.Desde(valores);
            if (valores is null)
            {
                _registro.LogWarning("La coordinación usa los valores por defecto: no se pudieron leer los parámetros guardados.");
            }

            using var temporizador = new PeriodicTimer(Intervalo);
            while (await temporizador.WaitForNextTickAsync(detener))
            {
                Paso(detener);
            }
        }
        catch (OperationCanceledException) when (detener.IsCancellationRequested)
        {
            // La aplicación se está deteniendo.
        }
        catch (Exception ex)
        {
            // Sin el servidor, cada controlador vuelve solo al modo normal a los 3 s.
            _registro.LogError(ex, "La coordinación A–B se detuvo por un error.");
            Volatile.Write(ref _vista, new VistaCoordinacion("SinDatos",
                "La coordinación se detuvo por un error interno; el detalle está en el registro de la aplicación. "
                + "Cada intersección sigue su propia fila.", null, [], [], [], false, _reglas.Parametros));
        }
    }

    private void Paso(CancellationToken detener)
    {
        var a = _estado.ObtenerA();
        var b = _estado.ObtenerB();
        var ahora = _reloj.GetUtcNow().UtcDateTime;
        var resultado = _reglas.Evaluar(ahora, a, b);

        foreach (var evento in resultado.Eventos)
        {
            // El corredor depende de los sensores de A: lleva el origen de A (Real o Emulado).
            // Una retención en B es de una intersección simulada.
            var origen = evento.Interseccion == "B" && evento.Acceso is not null ? OrigenDatos.Simulado : OrigenDe(a);
            _cola.Agregar(new RegistroCoordinacion(evento.Interseccion, ahora, origen, evento.Tipo, evento.Acceso, evento.Motivo));
            _registro.LogInformation("Coordinación: {Tipo}. {Motivo}", evento.Tipo, evento.Motivo);
        }
        Volatile.Write(ref _vista, resultado.Vista);

        Enviar("A", resultado.ParaA, aceptaComando: a.Controlador?.Coordinacion is not null, ahora, detener);
        Enviar("B", resultado.ParaB, aceptaComando: b.Controlador is not null, ahora, detener);
    }

    /// <summary>
    /// Envía el comando si cambió lo pedido, si falló el último intento (a lo sumo una vez
    /// por segundo) o, mientras haya corredor o retención, para confirmarlo cada segundo.
    /// </summary>
    private void Enviar(string interseccion, PedidoCoordinacion pedido, bool aceptaComando, DateTime ahora,
        CancellationToken detener)
    {
        if (!aceptaComando || !_controladores.TryGetValue(interseccion, out var controlador))
        {
            return;
        }
        var envio = _envios[interseccion];
        lock (envio)
        {
            if (envio.Tarea is { IsCompleted: false })
            {
                return;
            }
            bool nuevo = !envio.Intentado.Igual(pedido);
            bool reintento = !envio.Aceptado.Igual(pedido) && ahora - envio.MomentoIntento >= Repeticion;
            bool confirmar = !pedido.EsNormal && ahora - envio.MomentoAceptado >= Repeticion;
            if (!nuevo && !reintento && !confirmar)
            {
                return;
            }
            envio.Intentado = pedido;
            envio.MomentoIntento = ahora;
            envio.Tarea = EnviarAsync(controlador, envio, pedido, ahora, detener);
        }
    }

    private async Task EnviarAsync(IControladorInterseccion controlador, Envio envio, PedidoCoordinacion pedido,
        DateTime ahora, CancellationToken detener)
    {
        var comando = pedido.Comando();
        try
        {
            var resultado = await controlador.EnviarAsync(comando, detener);
            if (resultado.Estado == EstadoResultado.Aceptado)
            {
                lock (envio)
                {
                    envio.Aceptado = pedido;
                    envio.MomentoAceptado = ahora;
                }
            }
            else if (resultado.Estado == EstadoResultado.Rechazado)
            {
                _registro.LogWarning("La intersección {Interseccion} rechazó {Comando}: {Motivo}",
                    controlador.Interseccion, comando.Texto, resultado.Mensaje);
            }
        }
        catch (OperationCanceledException)
        {
            // La aplicación se está deteniendo.
        }
        catch (Exception ex)
        {
            _registro.LogWarning("No se pudo enviar {Comando} a la intersección {Interseccion}: {Motivo}",
                comando.Texto, controlador.Interseccion, ex.Message);
        }
    }

    private static OrigenDatos OrigenDe(VistaInterseccion vista) =>
        Enum.TryParse<OrigenDatos>(vista.Origen, out var origen) ? origen : OrigenDatos.Real;

    /// <summary>Lo último que se intentó enviar y lo último que el controlador aceptó.</summary>
    private sealed class Envio
    {
        public PedidoCoordinacion Intentado { get; set; } = PedidoCoordinacion.Normal;
        public DateTime MomentoIntento { get; set; }
        public PedidoCoordinacion Aceptado { get; set; } = PedidoCoordinacion.Normal;
        public DateTime MomentoAceptado { get; set; }
        public Task? Tarea { get; set; }
    }
}
