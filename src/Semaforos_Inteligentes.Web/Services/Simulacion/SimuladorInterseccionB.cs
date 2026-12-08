using System.Diagnostics;
using Semaforos_Inteligentes.Web.Entities;
using Semaforos_Inteligentes.Web.Services.Arduino;
using Semaforos_Inteligentes.Web.Services.Arduino.Protocolo;
using Semaforos_Inteligentes.Web.Services.Estado;
using Semaforos_Inteligentes.Web.Services.Motor;
using Semaforos_Inteligentes.Web.Services.Registro;

namespace Semaforos_Inteligentes.Web.Services.Simulacion;

/// <summary>
/// Intersección B virtual (sección 7.1): el mismo motor de reglas que A, con los
/// mismos tiempos y tráfico simulado, corriendo dentro del servidor. Es independiente
/// de A; las dos se coordinan solo a través del ServicioCoordinacion.
/// <list type="bullet">
/// <item>Sus datos se rotulan siempre como "Simulado", en la interfaz y en la base.</item>
/// <item>Los turnos manuales y la coordinación le llegan con los mismos comandos del
/// protocolo que al Arduino ("M,N", "X,1,-"...), pero sin puerto serie.</item>
/// <item>Al arrancar usa los tiempos y el orden de desempate guardados en la base; si la
/// base no responde, los valores por defecto.</item>
/// </list>
/// </summary>
public sealed class SimuladorInterseccionB : BackgroundService, IControladorInterseccion
{
    public const string Codigo = "B";
    public const string Descripcion = "Simulador de la intersección B";
    private const int MsPorVuelta = 20;

    private readonly EstadoIntersecciones _estado;
    private readonly ColaEventos _cola;
    private readonly IProveedorParametros _parametros;
    private readonly ControlTrafico _trafico;
    private readonly TimeProvider _reloj;
    private readonly ILogger<SimuladorInterseccionB> _registro;

    private readonly object _candado = new();
    private readonly Stopwatch _cronometro = new();
    private MotorInterseccion? _motor;
    private GeneradorTrafico? _generador;
    private int _versionTrafico = -1;

    public SimuladorInterseccionB(
        EstadoIntersecciones estado,
        ColaEventos cola,
        IProveedorParametros parametros,
        ControlTrafico trafico,
        TimeProvider reloj,
        ILogger<SimuladorInterseccionB> registro)
    {
        _estado = estado;
        _cola = cola;
        _parametros = parametros;
        _trafico = trafico;
        _reloj = reloj;
        _registro = registro;
    }

    public string Interseccion => Codigo;

    /// <summary>Orden de desempate vigente en B; null si B todavía no arrancó.</summary>
    public string? OrdenDesempate
    {
        get { lock (_candado) { return _motor?.OrdenDesempate; } }
    }

    /// <summary>
    /// Cambia el orden de desempate de B sin reiniciarla (Fase 7C, PC-14: en A no, porque el
    /// firmware no tiene ese comando). Devuelve false si B todavía no arrancó; igual queda
    /// guardado y se usa la próxima vez que B arranque.
    /// </summary>
    public bool CambiarDesempate(string orden)
    {
        lock (_candado)
        {
            if (_motor is null)
            {
                return false;
            }
            _motor.CambiarDesempate(orden);
            _registro.LogInformation("Intersección B: nuevo orden de desempate {Orden}.", orden);
            return true;
        }
    }

    /// <summary>Envía un comando al motor de B y devuelve su respuesta enseguida.</summary>
    public Task<ResultadoComando> EnviarAsync(ComandoControlador comando, CancellationToken cancelacion)
    {
        lock (_candado)
        {
            if (_motor is null)
            {
                return Task.FromResult(new ResultadoComando(EstadoResultado.SinConexion, "La intersección B todavía no arrancó."));
            }
            _motor.ProcesarComando(comando.Texto, _cronometro.ElapsedMilliseconds);
            var mensajes = _motor.TomarMensajes();
            Despachar(mensajes);

            var respuesta = mensajes.FirstOrDefault(comando.EsRespuesta);
            var resultado = respuesta switch
            {
                MensajeRespuesta resp => new ResultadoComando(
                    resp.Ok ? EstadoResultado.Aceptado : EstadoResultado.Rechazado, resp.Texto, resp),
                null => new ResultadoComando(EstadoResultado.SinRespuesta, "El simulador no respondió."),
                _ => new ResultadoComando(EstadoResultado.Aceptado, "", respuesta),
            };
            return Task.FromResult(resultado);
        }
    }

    protected override async Task ExecuteAsync(CancellationToken detener)
    {
        string desempate = await LeerDesempateAsync(detener);
        Arrancar(desempate);
        var sincronizacion = SincronizarParametrosAsync(detener);

        using var temporizador = new PeriodicTimer(TimeSpan.FromMilliseconds(MsPorVuelta));
        string motivoFin = "La aplicación se está deteniendo.";
        try
        {
            while (await temporizador.WaitForNextTickAsync(detener))
            {
                Avanzar();
            }
        }
        catch (OperationCanceledException)
        {
            // La aplicación se está deteniendo.
        }
        catch (Exception ex)
        {
            // Un error del simulador detiene solo a B: la aplicación y la intersección A siguen.
            _registro.LogError(ex, "El simulador de la intersección B se detuvo por un error.");
            motivoFin = "El simulador de B se detuvo por un error interno; el detalle está en el registro de la aplicación.";
        }
        finally
        {
            lock (_candado)
            {
                _motor = null;
            }
            _estado.B.MarcarSinConexion(EstadoConexion.SinConexion, motivoFin);
        }
        await sincronizacion;
    }

    private void Arrancar(string desempate)
    {
        lock (_candado)
        {
            _motor = new MotorInterseccion(desempate);
            _generador = new GeneradorTrafico(0);
            _versionTrafico = -1;
            _estado.B.MarcarConectando(OrigenDatos.Simulado, Descripcion);
            _estado.B.MarcarConectado(Descripcion);
            _cronometro.Restart();
            _motor.Iniciar(0);
            AplicarEscenario();
            Despachar(_motor.TomarMensajes());
        }
        _registro.LogInformation("Intersección B simulada en marcha (desempate {Desempate}).", desempate);
    }

    // Cada 20 ms: aplica el escenario si cambió, mueve el tráfico y avanza el motor.
    private void Avanzar()
    {
        lock (_candado)
        {
            if (_motor is null || _generador is null)
            {
                return;
            }
            long ahora = _cronometro.ElapsedMilliseconds;
            AplicarEscenario();
            _generador.Avanzar(ahora, _motor.Luces);
            foreach (var acceso in CodigosProtocolo.Accesos)
            {
                for (int sensor = 1; sensor <= 3; sensor++)
                {
                    _motor.EstablecerPresencia(acceso, sensor, _generador.HayVehiculo(acceso, sensor));
                }
            }
            _motor.Avanzar(ahora);
            Despachar(_motor.TomarMensajes());
            _estado.B.ActualizarVehiculos(_generador.Vehiculos);
        }
    }

    private void AplicarEscenario()
    {
        var (configuracion, version) = _trafico.Obtener(Codigo);
        if (version != _versionTrafico)
        {
            EscenariosTrafico.Aplicar(_generador!, configuracion, Codigo);
            _versionTrafico = version;
        }
    }

    /// <summary>Actualiza el estado en memoria y pone los cambios en la cola de eventos (con el candado tomado).</summary>
    private void Despachar(IReadOnlyList<MensajeControlador> mensajes)
    {
        if (mensajes.Count == 0)
        {
            return;
        }
        var ahoraUtc = _reloj.GetUtcNow().UtcDateTime;
        foreach (var mensaje in mensajes)
        {
            _estado.B.Aplicar(mensaje);
            switch (mensaje)
            {
                case MensajeLuz luz:
                    _cola.Agregar(new RegistroLuz(Codigo, ahoraUtc, OrigenDatos.Simulado, luz.Acceso, luz.De, luz.A));
                    break;
                case MensajeSensor sensor:
                    _cola.Agregar(new RegistroSensor(Codigo, ahoraUtc, OrigenDatos.Simulado, sensor.Acceso, sensor.Sensor, sensor.Detecta));
                    break;
                case MensajeFase fase:
                    _cola.Agregar(new RegistroFase(Codigo, ahoraUtc, OrigenDatos.Simulado, fase.Fase, fase.Activo, fase.Turno, fase.Fin));
                    break;
            }
        }
    }

    /// <summary>Orden de desempate guardado (DESEMPATE); "NSEO" si falta, no es válido o la base no responde.</summary>
    private async Task<string> LeerDesempateAsync(CancellationToken detener)
    {
        var valores = await _parametros.ObtenerValoresAsync(["DESEMPATE"], detener);
        string? orden = valores?.GetValueOrDefault("DESEMPATE")?.Trim().ToUpperInvariant();
        if (orden is { Length: 4 } && orden.All("NSEO".Contains) && orden.Distinct().Count() == 4)
        {
            return orden;
        }
        if (orden is not null)
        {
            _registro.LogWarning("El orden de desempate guardado no es válido ({Valor}); B usa NSEO.", orden);
        }
        return "NSEO";
    }

    /// <summary>Usa en B los mismos tiempos guardados que se reenvían a A (sección 7.1: mismas reglas y tiempos).</summary>
    private async Task SincronizarParametrosAsync(CancellationToken detener)
    {
        try
        {
            var guardados = await _parametros.ObtenerTiemposAsync(detener);
            lock (_candado)
            {
                if (_motor is null)
                {
                    return;
                }
                long ahora = _cronometro.ElapsedMilliseconds;
                if (guardados is null)
                {
                    _estado.B.MarcarParametros(SincronizacionParametros.SinBaseDeDatos);
                }
                else
                {
                    // Dos pasadas, como en A: VMIN y VMAX se comprueban entre sí.
                    var pendientes = guardados.ToList();
                    for (int pasada = 0; pasada < 2 && pendientes.Count > 0; pasada++)
                    {
                        var rechazados = new List<KeyValuePair<ParametroTiempo, int>>();
                        foreach (var (parametro, valor) in pendientes)
                        {
                            if (!ComandoControlador.Limites.TryGetValue(parametro, out var limite)
                                || valor < limite.Minimo || valor > limite.Maximo)
                            {
                                _registro.LogWarning("El valor guardado de {Parametro} ({Valor} ms) está fuera de los límites; B no lo usa.",
                                    parametro, valor);
                                continue;
                            }
                            _motor.ProcesarComando(ComandoControlador.CambiarTiempo(parametro, valor).Texto, ahora);
                            if (_motor.Tiempo(parametro) != valor)
                            {
                                rechazados.Add(new(parametro, valor));
                            }
                        }
                        pendientes = rechazados;
                    }
                    bool iguales = guardados.All(par => _motor.Tiempo(par.Key) == par.Value);
                    _estado.B.MarcarParametros(iguales ? SincronizacionParametros.Sincronizados : SincronizacionParametros.Diferentes);
                }
                _motor.ProcesarComando(ComandoControlador.PedirConfiguracion().Texto, ahora);
                Despachar(_motor.TomarMensajes());
            }
        }
        catch (OperationCanceledException)
        {
            // La aplicación se está deteniendo.
        }
        catch (Exception ex)
        {
            _registro.LogError(ex, "No se pudieron aplicar los tiempos guardados a la intersección B.");
        }
    }
}
