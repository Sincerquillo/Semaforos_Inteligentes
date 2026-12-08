using Microsoft.Extensions.Options;
using Semaforos_Inteligentes.Web.Entities;
using Semaforos_Inteligentes.Web.Services.Arduino.Protocolo;
using Semaforos_Inteligentes.Web.Services.Estado;
using Semaforos_Inteligentes.Web.Services.Registro;

namespace Semaforos_Inteligentes.Web.Services.Arduino;

public enum EstadoResultado
{
    /// <summary>El controlador aceptó el comando ("ok":true).</summary>
    Aceptado,
    /// <summary>El controlador lo rechazó ("ok":false); el motivo está en el mensaje.</summary>
    Rechazado,
    /// <summary>El controlador no respondió a tiempo.</summary>
    SinRespuesta,
    /// <summary>No había conexión: el comando no se envió.</summary>
    SinConexion,
}

public sealed record ResultadoComando(EstadoResultado Estado, string Mensaje, MensajeControlador? Respuesta = null);

/// <summary>
/// Único dueño de la conexión con la intersección A (sección 6.3, punto 1): el Arduino
/// por USB o, si UsarEmulador = true, el emulador. Corre en segundo plano mientras la
/// aplicación está encendida:
/// <list type="bullet">
/// <item>lee los mensajes, actualiza el estado en memoria y pone los cambios en la cola de eventos;</item>
/// <item>envía los comandos de a uno y espera su respuesta con un tiempo límite;</item>
/// <item>si se pierde la conexión (o el controlador deja de hablar), la marca y vuelve a conectar;</item>
/// <item>cuando el controlador se reinicia, le reenvía los tiempos guardados y los comprueba con "K" (PC-15).</item>
/// </list>
/// Los controladores nunca abren el puerto: siempre piden los comandos a este servicio.
/// </summary>
public sealed class ServicioArduino : BackgroundService, IControladorInterseccion
{
    private const string CodigoInterseccion = "A";

    private readonly IFabricaConexiones _fabrica;
    private readonly IOptionsMonitor<OpcionesArduino> _opciones;
    private readonly EstadoIntersecciones _estado;
    private readonly ColaEventos _cola;
    private readonly IProveedorParametros _parametros;
    private readonly TimeProvider _reloj;
    private readonly ILogger<ServicioArduino> _registro;

    private readonly SemaphoreSlim _escritura = new(1, 1);   // un comando a la vez
    private readonly object _candado = new();
    private IConexionControlador? _conexion;
    private Pedido? _pendiente;
    private CancellationToken _detener;

    public ServicioArduino(
        IFabricaConexiones fabrica,
        IOptionsMonitor<OpcionesArduino> opciones,
        EstadoIntersecciones estado,
        ColaEventos cola,
        IProveedorParametros parametros,
        TimeProvider reloj,
        ILogger<ServicioArduino> registro)
    {
        _fabrica = fabrica;
        _opciones = opciones;
        _estado = estado;
        _cola = cola;
        _parametros = parametros;
        _reloj = reloj;
        _registro = registro;
    }

    public string Interseccion => CodigoInterseccion;

    /// <summary>
    /// Envía un comando y espera su respuesta. Si no hay conexión, no lo envía y devuelve
    /// SinConexion. Los comandos se envían de a uno, aunque los pidan varios usuarios a la vez.
    /// </summary>
    public async Task<ResultadoComando> EnviarAsync(ComandoControlador comando, CancellationToken cancelacion)
    {
        IConexionControlador? conexion;
        lock (_candado)
        {
            conexion = _conexion;
        }
        if (conexion is null || !_estado.ControladorListo)
        {
            return new ResultadoComando(EstadoResultado.SinConexion, "No hay conexión con el controlador.");
        }

        await _escritura.WaitAsync(cancelacion);
        try
        {
            var pedido = new Pedido(comando);
            lock (_candado)
            {
                _pendiente = pedido;
            }
            try
            {
                await conexion.EscribirLineaAsync(comando.Texto, cancelacion);
                var espera = TimeSpan.FromMilliseconds(_opciones.CurrentValue.EsperaRespuestaMs);
                var respuesta = await pedido.Respuesta.Task.WaitAsync(espera, cancelacion);
                return respuesta is MensajeRespuesta resp
                    ? new ResultadoComando(resp.Ok ? EstadoResultado.Aceptado : EstadoResultado.Rechazado, resp.Texto, resp)
                    : new ResultadoComando(EstadoResultado.Aceptado, "", respuesta);
            }
            catch (TimeoutException)
            {
                return new ResultadoComando(EstadoResultado.SinRespuesta, "El controlador no respondió a tiempo.");
            }
            catch (Exception ex) when (ex is IOException or InvalidOperationException or ObjectDisposedException)
            {
                return new ResultadoComando(EstadoResultado.SinConexion, "Se perdió la conexión con el controlador.");
            }
            finally
            {
                lock (_candado)
                {
                    if (_pendiente == pedido)
                    {
                        _pendiente = null;
                    }
                }
            }
        }
        finally
        {
            _escritura.Release();
        }
    }

    protected override async Task ExecuteAsync(CancellationToken detener)
    {
        _detener = detener;
        while (!detener.IsCancellationRequested)
        {
            var opciones = _opciones.CurrentValue;
            var conexion = _fabrica.Crear(opciones, out string motivo);
            if (conexion is null)
            {
                _estado.MarcarSinConexion(EstadoConexion.PuertoSinConfigurar, motivo);
            }
            else
            {
                await UsarConexionAsync(conexion, opciones, detener);
            }

            try
            {
                await Task.Delay(TimeSpan.FromMilliseconds(opciones.IntervaloReconexionMs), detener);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task UsarConexionAsync(IConexionControlador conexion, OpcionesArduino opciones, CancellationToken detener)
    {
        _estado.MarcarConectando(conexion.Origen, conexion.Descripcion);
        try
        {
            await conexion.AbrirAsync(detener);
            lock (_candado)
            {
                _conexion = conexion;
            }
            _estado.MarcarConectado(conexion.Descripcion);
            _registro.LogInformation("Conectado con {Conexion}.", conexion.Descripcion);

            var silencioMaximo = TimeSpan.FromMilliseconds(opciones.SilencioMaximoMs);
            while (true)
            {
                string linea;
                try
                {
                    linea = await conexion.LeerLineaAsync(detener).WaitAsync(silencioMaximo, detener);
                }
                catch (TimeoutException)
                {
                    throw new IOException($"El controlador no envió datos durante {silencioMaximo.TotalSeconds:0} segundos.");
                }
                Procesar(linea, conexion.Origen);
            }
        }
        catch (OperationCanceledException) when (detener.IsCancellationRequested)
        {
            _estado.MarcarSinConexion(EstadoConexion.SinConexion, "La aplicación se está deteniendo.");
        }
        catch (Exception ex)
        {
            string motivo = ex switch
            {
                UnauthorizedAccessException => "el puerto está ocupado por otro programa (por ejemplo, el Monitor Serie del Arduino IDE).",
                FileNotFoundException => "ese puerto no existe. Revisen que el Arduino esté conectado y que el número de puerto sea el correcto.",
                _ => ex.Message,
            };
            _registro.LogWarning("Sin conexión con {Conexion}: {Motivo}", conexion.Descripcion, ex.Message);
            _estado.MarcarSinConexion(EstadoConexion.SinConexion,
                $"Sin conexión con {conexion.Descripcion}: {motivo} Se vuelve a intentar en unos segundos.");
        }
        finally
        {
            lock (_candado)
            {
                _conexion = null;
                _pendiente?.Respuesta.TrySetException(new IOException("Se perdió la conexión."));
            }
            await conexion.DisposeAsync();
        }
    }

    private void Procesar(string linea, OrigenDatos origen)
    {
        var mensaje = LectorMensajes.Interpretar(linea, out string? error);
        if (mensaje is null)
        {
            // Línea incompleta o que no es JSON (por ejemplo, ruido al reiniciarse la placa).
            _estado.ContarLineaDescartada();
            _registro.LogDebug("Línea descartada del controlador: {Linea} ({Motivo})", linea, error);
            return;
        }

        bool primerMensaje = _estado.Aplicar(mensaje);

        var ahoraUtc = _reloj.GetUtcNow().UtcDateTime;
        switch (mensaje)
        {
            case MensajeLuz luz:
                _cola.Agregar(new RegistroLuz(CodigoInterseccion, ahoraUtc, origen, luz.Acceso, luz.De, luz.A));
                break;
            case MensajeSensor sensor:
                _cola.Agregar(new RegistroSensor(CodigoInterseccion, ahoraUtc, origen, sensor.Acceso, sensor.Sensor, sensor.Detecta));
                break;
            case MensajeFase fase:
                _cola.Agregar(new RegistroFase(CodigoInterseccion, ahoraUtc, origen, fase.Fase, fase.Activo, fase.Turno, fase.Fin));
                break;
        }

        lock (_candado)
        {
            if (_pendiente is not null && _pendiente.Comando.EsRespuesta(mensaje))
            {
                _pendiente.Respuesta.TrySetResult(mensaje);
            }
        }

        // PC-15: cuando la placa se reinicia ("inicio") o al conectarse con una placa que
        // ya estaba funcionando (primer mensaje), se le reenvían los tiempos guardados.
        // Se hace aparte para no frenar la lectura, que es la que recibe las respuestas.
        if (mensaje is MensajeInicio || primerMensaje)
        {
            _ = Task.Run(() => SincronizarParametrosAsync(_detener));
        }
    }

    private async Task SincronizarParametrosAsync(CancellationToken detener)
    {
        try
        {
            var guardados = await _parametros.ObtenerTiemposAsync(detener);
            if (guardados is null)
            {
                _estado.MarcarParametros(SincronizacionParametros.SinBaseDeDatos);
                await EnviarAsync(ComandoControlador.PedirConfiguracion(), detener);
                return;
            }

            // Dos pasadas: VMIN y VMAX se comprueban entre sí, así que uno rechazado en la
            // primera pasada puede aceptarse después de cambiar el otro.
            var pendientes = guardados.ToList();
            for (int pasada = 0; pasada < 2 && pendientes.Count > 0; pasada++)
            {
                var rechazados = new List<KeyValuePair<ParametroTiempo, int>>();
                foreach (var (parametro, valor) in pendientes)
                {
                    if (!ComandoControlador.Limites.TryGetValue(parametro, out var limite)
                        || valor < limite.Minimo || valor > limite.Maximo)
                    {
                        _registro.LogWarning("El valor guardado de {Parametro} ({Valor} ms) está fuera de los límites; no se envía.",
                            parametro, valor);
                        continue;
                    }
                    var resultado = await EnviarAsync(ComandoControlador.CambiarTiempo(parametro, valor), detener);
                    if (resultado.Estado == EstadoResultado.SinConexion)
                    {
                        return;
                    }
                    if (resultado.Estado != EstadoResultado.Aceptado)
                    {
                        rechazados.Add(new(parametro, valor));
                    }
                }
                pendientes = rechazados;
            }

            var configuracion = (await EnviarAsync(ComandoControlador.PedirConfiguracion(), detener)).Respuesta as MensajeConfiguracion;
            bool iguales = configuracion is not null && guardados.All(par =>
                configuracion.Tiempos.TryGetValue(par.Key.ToString(), out int vigente) && vigente == par.Value);
            _estado.MarcarParametros(iguales ? SincronizacionParametros.Sincronizados : SincronizacionParametros.Diferentes);
            if (!iguales)
            {
                _registro.LogWarning("Los tiempos del controlador no coinciden con los guardados en la base de datos.");
            }
        }
        catch (OperationCanceledException)
        {
            // La aplicación se está deteniendo.
        }
        catch (Exception ex)
        {
            _registro.LogError(ex, "Falló el reenvío de los tiempos al controlador.");
        }
    }

    /// <summary>Un comando enviado que espera su respuesta.</summary>
    private sealed class Pedido(ComandoControlador comando)
    {
        public ComandoControlador Comando { get; } = comando;

        public TaskCompletionSource<MensajeControlador> Respuesta { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
