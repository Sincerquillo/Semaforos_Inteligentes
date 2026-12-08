using System.Diagnostics;
using System.Threading.Channels;
using Semaforos_Inteligentes.Web.Entities;
using Semaforos_Inteligentes.Web.Services.Arduino.Protocolo;
using Semaforos_Inteligentes.Web.Services.Motor;
using Semaforos_Inteligentes.Web.Services.Simulacion;

namespace Semaforos_Inteligentes.Web.Services.Arduino;

/// <summary>
/// Emulador de la intersección A (PC-16): reemplaza al Arduino cuando
/// UsarEmulador = true. Usa el motor de intersección, con las mismas reglas del
/// firmware, y tráfico simulado. Habla el mismo protocolo: recibe los mismos
/// comandos y devuelve las mismas líneas JSON. Sus datos se guardan como "Emulado"
/// y la interfaz muestra un aviso mientras está activo.
///
/// Fase 6: también acepta el comando de coordinación X (el firmware lo recibe en la
/// Fase 6B) y aplica el escenario de tráfico que se elija para A.
/// </summary>
public sealed class ConexionEmulada : IConexionControlador
{
    private const int MsPorVuelta = 20;

    private readonly double _llegadasPorMinuto;
    private readonly int? _semilla;
    private readonly ControlTrafico? _control;
    private readonly object _candado = new();
    private readonly Channel<string> _salida = Channel.CreateUnbounded<string>(new UnboundedChannelOptions { SingleReader = true });
    private readonly Stopwatch _reloj = new();
    private MotorInterseccion? _motor;
    private GeneradorTrafico? _trafico;
    private int _versionTrafico;
    private CancellationTokenSource? _detener;
    private Task? _bucle;

    /// <param name="control">Escenarios elegidos en la página; null = siempre el tráfico del arranque.</param>
    public ConexionEmulada(double llegadasPorMinuto, int? semilla = null, ControlTrafico? control = null)
    {
        _llegadasPorMinuto = llegadasPorMinuto;
        _semilla = semilla;
        _control = control;
    }

    public OrigenDatos Origen => OrigenDatos.Emulado;

    public string Descripcion => "Emulador de la intersección A";

    public Task AbrirAsync(CancellationToken cancelacion)
    {
        lock (_candado)
        {
            _motor = new MotorInterseccion();
            _trafico = new GeneradorTrafico(_llegadasPorMinuto, _semilla);
            _versionTrafico = 0;
            AplicarEscenario();
            _reloj.Restart();
            _motor.Iniciar(0);
            EnviarMensajes();
        }
        _detener = new CancellationTokenSource();
        _bucle = Task.Run(() => BucleAsync(_detener.Token), CancellationToken.None);
        return Task.CompletedTask;
    }

    public async Task<string> LeerLineaAsync(CancellationToken cancelacion)
    {
        try
        {
            return await _salida.Reader.ReadAsync(cancelacion);
        }
        catch (ChannelClosedException)
        {
            throw new IOException("Se cerró el emulador.");
        }
    }

    public Task EscribirLineaAsync(string linea, CancellationToken cancelacion)
    {
        lock (_candado)
        {
            var motor = _motor ?? throw new InvalidOperationException("El emulador no está abierto.");
            motor.ProcesarComando(linea, _reloj.ElapsedMilliseconds);
            EnviarMensajes();
        }
        return Task.CompletedTask;
    }

    // Cada 20 ms: mueve el tráfico, actualiza los sensores y avanza el motor.
    private async Task BucleAsync(CancellationToken detener)
    {
        using var temporizador = new PeriodicTimer(TimeSpan.FromMilliseconds(MsPorVuelta));
        try
        {
            while (await temporizador.WaitForNextTickAsync(detener))
            {
                lock (_candado)
                {
                    if (_motor is null || _trafico is null)
                    {
                        return;
                    }
                    long ahora = _reloj.ElapsedMilliseconds;
                    AplicarEscenario();
                    _trafico.Avanzar(ahora, _motor.Luces);
                    foreach (var acceso in CodigosProtocolo.Accesos)
                    {
                        for (int sensor = 1; sensor <= 3; sensor++)
                        {
                            _motor.EstablecerPresencia(acceso, sensor, _trafico.HayVehiculo(acceso, sensor));
                        }
                    }
                    _motor.Avanzar(ahora);
                    EnviarMensajes();
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Se cerró el emulador.
        }
    }

    /// <summary>Si alguien cambió el escenario de A desde la página, lo aplica (con el candado tomado).</summary>
    private void AplicarEscenario()
    {
        if (_control is null || _trafico is null)
        {
            return;
        }
        var (configuracion, version) = _control.Obtener("A");
        if (version != _versionTrafico)
        {
            EscenariosTrafico.Aplicar(_trafico, configuracion, "A");
            _versionTrafico = version;
        }
    }

    private void EnviarMensajes()
    {
        foreach (var mensaje in _motor!.TomarMensajes())
        {
            _salida.Writer.TryWrite(EscritorMensajes.AJson(mensaje));
        }
    }

    public async ValueTask DisposeAsync()
    {
        _detener?.Cancel();
        if (_bucle is not null)
        {
            await _bucle;
        }
        _detener?.Dispose();
        lock (_candado)
        {
            _motor = null;
            _trafico = null;
        }
        _salida.Writer.TryComplete();
    }
}
