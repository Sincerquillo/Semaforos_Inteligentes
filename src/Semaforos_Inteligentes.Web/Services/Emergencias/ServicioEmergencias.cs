using Microsoft.EntityFrameworkCore;
using Semaforos_Inteligentes.Web.Data;
using Semaforos_Inteligentes.Web.Entities;
using Semaforos_Inteligentes.Web.Services.Arduino;
using Semaforos_Inteligentes.Web.Services.Arduino.Protocolo;
using Semaforos_Inteligentes.Web.Services.Estado;

namespace Semaforos_Inteligentes.Web.Services.Emergencias;

/// <summary>En qué va una solicitud abierta, además de su estado en la base.</summary>
public enum EtapaEmergencia
{
    /// <summary>Espera su turno en el servidor (la intersección atiende otra) o poder enviarse.</summary>
    EnEspera,

    /// <summary>El controlador la aceptó; el verde actual pasa a amarillo y despeje.</summary>
    Enviada,

    /// <summary>Su acceso tiene el verde de emergencia.</summary>
    EnVerde,
}

public sealed record ResultadoEmergencia(bool Ok, string Mensaje, int? Id = null);

/// <summary>
/// Solicitudes de emergencia (sección 8.5 y propuestas 7B-1 a 7B-3). El permiso de cada
/// acción lo comprueba el controlador web; aquí se aplican las reglas:
/// <list type="bullet">
/// <item>una solicitud nueva se registra y se envía enseguida (E,X), sin esperar aprobación;</item>
/// <item>cada intersección atiende una a la vez: las demás esperan su turno en el servidor;</item>
/// <item>queda «Pendiente» hasta que su acceso recibe el verde de emergencia; entonces pasa a
/// «Atendida» y se anota la hora del verde. Al terminar ese verde se anota la hora de cierre;</item>
/// <item>si el controlador la pierde (por ejemplo, se reinició) o no hay conexión, se vuelve a enviar;</item>
/// <item>la rechazan el administrador y el operador mientras está pendiente; la cancelan quien
/// la creó y el administrador mientras está pendiente o en verde. Si ya se había enviado, se envía C.</item>
/// </list>
/// El controlador (Arduino o motor de B) da el verde con amarillo y despeje previos: este
/// servicio nunca cambia una luz. Si la aplicación se reinicia, las que quedaron abiertas se
/// cierran como canceladas, para no dar un verde fuera de tiempo.
/// </summary>
public sealed class ServicioEmergencias : BackgroundService
{
    public static readonly TimeSpan Intervalo = TimeSpan.FromMilliseconds(250);

    /// <summary>Espera entre dos intentos de envío (sin conexión, sin respuesta o rechazada).</summary>
    public static readonly TimeSpan EsperaReintento = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Tiempo que se espera, después de que el controlador la aceptó, antes de concluir que
    /// la perdió: el campo "emerg" del estado se actualiza cada segundo.
    /// </summary>
    public static readonly TimeSpan GraciaConfirmacion = TimeSpan.FromSeconds(3);

    public const int LargoMaximoDescripcion = 300;
    private const int LargoMaximoAccion = 200;
    private static readonly TimeSpan EsperaRevisionInicial = TimeSpan.FromSeconds(10);

    private readonly IServiceScopeFactory _ambitos;
    private readonly IReadOnlyDictionary<string, IControladorInterseccion> _controladores;
    private readonly EstadoIntersecciones _estado;
    private readonly TimeProvider _reloj;
    private readonly ILogger<ServicioEmergencias> _registro;

    // Todas las operaciones (la vuelta de 250 ms, crear, cancelar y rechazar) se hacen de a una.
    private readonly SemaphoreSlim _candado = new(1, 1);
    private readonly List<SolicitudAbierta> _abiertas = [];
    private IReadOnlyDictionary<int, EtapaEmergencia> _etapas = new Dictionary<int, EtapaEmergencia>();
    private bool _revisadasAlArrancar;
    private DateTime _ultimaRevision = DateTime.MinValue;

    public ServicioEmergencias(
        IServiceScopeFactory ambitos,
        IEnumerable<IControladorInterseccion> controladores,
        EstadoIntersecciones estado,
        TimeProvider reloj,
        ILogger<ServicioEmergencias> registro)
    {
        _ambitos = ambitos;
        _controladores = controladores.ToDictionary(controlador => controlador.Interseccion);
        _estado = estado;
        _reloj = reloj;
        _registro = registro;
    }

    /// <summary>Etapa de cada solicitud abierta, por su número.</summary>
    public IReadOnlyDictionary<int, EtapaEmergencia> Etapas() => Volatile.Read(ref _etapas);

    // ------------------------------------------------------------------
    // Acciones de los usuarios
    // ------------------------------------------------------------------

    /// <summary>
    /// Registra la solicitud y la pone en la fila de su intersección. Si no se puede
    /// registrar en la base, no se envía (lanza la excepción de la base).
    /// </summary>
    /// <param name="interseccion">"A" o "B".</param>
    public async Task<ResultadoEmergencia> CrearAsync(int usuarioId, string interseccion, Orientacion acceso,
        TipoVehiculoEmergencia tipo, string descripcion, CancellationToken cancelacion)
    {
        descripcion = (descripcion ?? "").Trim();
        if (!_controladores.ContainsKey(interseccion))
        {
            return new(false, "Intersección no válida: elijan A o B.");
        }
        if (!Enum.IsDefined(acceso) || !Enum.IsDefined(tipo))
        {
            return new(false, "Acceso o tipo de vehículo no válido.");
        }
        if (descripcion.Length is < 3 or > LargoMaximoDescripcion)
        {
            return new(false, $"La descripción debe tener entre 3 y {LargoMaximoDescripcion} caracteres.");
        }

        await _candado.WaitAsync(cancelacion);
        try
        {
            var ahora = Ahora();
            var primera = ActivaDe(interseccion);
            string accion = primera is null
                ? $"Recibida; se envía al controlador de {interseccion}."
                : $"En espera: {interseccion} atiende primero la solicitud #{primera.Id}.";

            using var ambito = _ambitos.CreateScope();
            var bd = ambito.ServiceProvider.GetRequiredService<SemaforosContext>();
            int accesoId = await bd.Accesos
                .Where(a => a.Interseccion.Codigo == interseccion && a.Orientacion == acceso)
                .Select(a => a.Id)
                .SingleAsync(cancelacion);
            var fila = new SolicitudEmergencia
            {
                SolicitanteId = usuarioId,
                TipoVehiculo = tipo,
                Descripcion = descripcion,
                AccesoId = accesoId,
                Estado = EstadoSolicitudEmergencia.Pendiente,
                FechaRecepcionUtc = ahora,
                AccionEjecutada = accion,
                Origen = OrigenDe(interseccion),
            };
            bd.SolicitudesEmergencia.Add(fila);
            await bd.SaveChangesAsync(cancelacion);

            _abiertas.Add(new SolicitudAbierta(fila.Id, interseccion, acceso, usuarioId, ahora) { UltimaAccion = accion });
            _registro.LogInformation("Solicitud de emergencia #{Id}: {Acceso} de {Interseccion}.", fila.Id, acceso, interseccion);
            return new(true, $"Solicitud #{fila.Id} registrada para {Nombre(acceso)} de {interseccion}. {accion}", fila.Id);
        }
        finally
        {
            PublicarEtapas();
            _candado.Release();
        }
    }

    /// <summary>
    /// Cancela una solicitud pendiente o en verde (7B-3). Solo quien la creó o un administrador.
    /// </summary>
    public Task<ResultadoEmergencia> CancelarAsync(int id, int usuarioId, bool esAdministrador, CancellationToken cancelacion) =>
        CerrarAsync(id, usuarioId, cancelar: true, esAdministrador, cancelacion);

    /// <summary>Rechaza una solicitud pendiente (7B-2): todavía no recibió el verde.</summary>
    public Task<ResultadoEmergencia> RechazarAsync(int id, int usuarioId, CancellationToken cancelacion) =>
        CerrarAsync(id, usuarioId, cancelar: false, esAdministrador: false, cancelacion);

    private async Task<ResultadoEmergencia> CerrarAsync(int id, int usuarioId, bool cancelar, bool esAdministrador,
        CancellationToken cancelacion)
    {
        await _candado.WaitAsync(cancelacion);
        try
        {
            var solicitud = _abiertas.FirstOrDefault(s => s.Id == id);
            if (solicitud is null)
            {
                return new(false, await MotivoNoAbiertaAsync(id, cancelacion));
            }
            if (cancelar && !esAdministrador && solicitud.SolicitanteId != usuarioId)
            {
                return new(false, $"Solo quien creó la solicitud #{id} o un administrador pueden cancelarla.");
            }
            if (!cancelar && (solicitud.Etapa == EtapaEmergencia.EnVerde || EstaEnVerde(solicitud)))
            {
                return new(false, $"La solicitud #{id} ya recibió el verde: no se puede rechazar. "
                    + "Quien la creó o un administrador pueden cancelarla.");
            }

            // Primero se registra el cierre; si la base no responde, no se hace nada más.
            var ahora = Ahora();
            bool enVerde = solicitud.Etapa == EtapaEmergencia.EnVerde;
            bool enviar = solicitud.SeEnvio;
            string causa = cancelar
                ? enVerde ? "Cancelada durante su verde." : "Cancelada antes de recibir el verde."
                : "Rechazada antes de recibir el verde.";
            string accion = causa + (enviar ? " Se envía C al controlador." : " No se había enviado al controlador.");
            await GuardarAsync(id, fila =>
            {
                fila.Estado = cancelar ? EstadoSolicitudEmergencia.Cancelada : EstadoSolicitudEmergencia.Rechazada;
                fila.FechaCierreUtc = ahora;
                fila.CerradaPorId = usuarioId;
                fila.AccionEjecutada = accion;
            }, cancelacion);
            _abiertas.Remove(solicitud);

            if (enviar)
            {
                // C hace que el controlador descarte la emergencia o, si estaba en verde, pase a amarillo.
                string resultado = await RetirarDelControladorAsync(solicitud.Interseccion, cancelacion);
                accion = Recortar($"{causa} {resultado}");
                await IntentarGuardarAsync(id, fila => fila.AccionEjecutada = accion);
            }
            _registro.LogInformation("Solicitud de emergencia #{Id} {Estado}.", id, cancelar ? "cancelada" : "rechazada");
            return new(true, $"Solicitud #{id} {(cancelar ? "cancelada" : "rechazada")}. {accion}");
        }
        finally
        {
            PublicarEtapas();
            _candado.Release();
        }
    }

    private async Task<string> MotivoNoAbiertaAsync(int id, CancellationToken cancelacion)
    {
        using var ambito = _ambitos.CreateScope();
        var bd = ambito.ServiceProvider.GetRequiredService<SemaforosContext>();
        var fila = await bd.SolicitudesEmergencia.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id, cancelacion);
        return fila switch
        {
            null => $"No existe la solicitud #{id}.",
            { FechaCierreUtc: null } => $"La solicitud #{id} quedó abierta antes de reiniciar la aplicación; el sistema la cierra en unos segundos.",
            _ => $"La solicitud #{id} ya terminó ({NombreEstado(fila.Estado).ToLowerInvariant()}).",
        };
    }

    /// <summary>Envía C. Responde "No hay emergencia en curso" si el controlador ya no la tenía.</summary>
    private async Task<string> RetirarDelControladorAsync(string interseccion, CancellationToken cancelacion)
    {
        var resultado = await EnviarAsync(interseccion, ComandoControlador.CancelarEmergencia(), cancelacion);
        return resultado.Estado switch
        {
            EstadoResultado.Aceptado or EstadoResultado.Rechazado => $"Se envió C a {interseccion}: {resultado.Mensaje}.",
            EstadoResultado.SinRespuesta => $"Se envió C a {interseccion}, pero no respondió a tiempo.",
            _ => $"No se pudo enviar C: sin conexión con {interseccion}.",
        };
    }

    // ------------------------------------------------------------------
    // Vuelta de cada 250 ms
    // ------------------------------------------------------------------

    protected override async Task ExecuteAsync(CancellationToken detener)
    {
        using var temporizador = new PeriodicTimer(Intervalo);
        try
        {
            while (await temporizador.WaitForNextTickAsync(detener))
            {
                try
                {
                    await PasoAsync(detener);
                }
                catch (Exception ex) when (ex is not OperationCanceledException || !detener.IsCancellationRequested)
                {
                    // Un error en una vuelta no detiene el servicio: se registra y se sigue.
                    _registro.LogError(ex, "Error al atender las solicitudes de emergencia.");
                }
            }
        }
        catch (OperationCanceledException) when (detener.IsCancellationRequested)
        {
            // La aplicación se está deteniendo.
        }
    }

    /// <summary>Una vuelta: atiende la primera solicitud abierta de cada intersección.</summary>
    public async Task PasoAsync(CancellationToken cancelacion)
    {
        await _candado.WaitAsync(cancelacion);
        try
        {
            if (!_revisadasAlArrancar && Ahora() - _ultimaRevision >= EsperaRevisionInicial)
            {
                await CerrarLasDelArranqueAnteriorAsync(cancelacion);
            }
            foreach (string interseccion in _controladores.Keys.Order())
            {
                if (ActivaDe(interseccion) is { } activa)
                {
                    await AtenderAsync(activa, cancelacion);
                }
            }
        }
        finally
        {
            PublicarEtapas();
            _candado.Release();
        }
    }

    private async Task AtenderAsync(SolicitudAbierta solicitud, CancellationToken cancelacion)
    {
        var ahora = Ahora();
        var controlador = Vista(solicitud.Interseccion).Controlador;   // null = sin datos actualizados
        bool enVerde = EstaEnVerde(solicitud);

        switch (solicitud.Etapa)
        {
            case EtapaEmergencia.EnVerde:
                if (controlador is not null && !enVerde)
                {
                    // Terminó el verde de emergencia (o se cortó): queda atendida y cerrada.
                    _abiertas.Remove(solicitud);
                    double segundos = (ahora - solicitud.VerdeUtc!.Value).TotalSeconds;
                    await IntentarGuardarAsync(solicitud.Id, fila =>
                    {
                        fila.FechaCierreUtc = ahora;
                        fila.AccionEjecutada = Recortar(
                            $"Verde de emergencia de {segundos:0} s: de {HoraLocal.Hora(solicitud.VerdeUtc.Value)} a {HoraLocal.Hora(ahora)}.");
                    });
                }
                return;

            case EtapaEmergencia.Enviada when enVerde:
            case EtapaEmergencia.EnEspera when enVerde:
                solicitud.Etapa = EtapaEmergencia.EnVerde;
                solicitud.VerdeUtc = ahora;
                double espera = (ahora - solicitud.RecepcionUtc).TotalSeconds;
                await IntentarGuardarAsync(solicitud.Id, fila =>
                {
                    fila.Estado = EstadoSolicitudEmergencia.Atendida;
                    fila.FechaVerdeUtc = ahora;
                    fila.AccionEjecutada = Recortar(
                        $"Verde de emergencia desde las {HoraLocal.Hora(ahora)}, {espera:0} s después de recibirla.");
                });
                return;

            case EtapaEmergencia.Enviada:
                if (controlador is not null && controlador.Emergencia != solicitud.Acceso.ToString()
                    && ahora - solicitud.EnviadaUtc!.Value >= GraciaConfirmacion)
                {
                    // El controlador ya no la tiene (por ejemplo, se reinició): se vuelve a enviar.
                    solicitud.Etapa = EtapaEmergencia.EnEspera;
                    solicitud.UltimoIntentoUtc = null;
                    await AnotarAsync(solicitud, $"El controlador de {solicitud.Interseccion} ya no la tenía (¿se reinició?); se vuelve a enviar.");
                }
                return;

            case EtapaEmergencia.EnEspera:
                if (solicitud.UltimoIntentoUtc is { } intento && ahora - intento < EsperaReintento)
                {
                    return;
                }
                solicitud.UltimoIntentoUtc = ahora;
                var comando = ComandoControlador.Emergencia(solicitud.Acceso);
                var resultado = await EnviarAsync(solicitud.Interseccion, comando, cancelacion);
                // Sin conexión, el comando no salió; en los demás casos pudo llegar al controlador.
                solicitud.SeEnvio |= resultado.Estado != EstadoResultado.SinConexion;
                string nombre = solicitud.Interseccion;
                switch (resultado.Estado)
                {
                    case EstadoResultado.Aceptado:
                        solicitud.Etapa = EtapaEmergencia.Enviada;
                        solicitud.EnviadaUtc = Ahora();
                        await AnotarAsync(solicitud, $"Se envió {comando.Texto} a {nombre}: {resultado.Mensaje}.");
                        break;
                    case EstadoResultado.Rechazado:
                        await AnotarAsync(solicitud, $"{nombre} respondió «{resultado.Mensaje}»; se vuelve a intentar.");
                        break;
                    case EstadoResultado.SinRespuesta:
                        await AnotarAsync(solicitud, $"{nombre} no respondió a tiempo; se vuelve a intentar.");
                        break;
                    default:
                        await AnotarAsync(solicitud, $"Sin conexión con {nombre}: se enviará cuando vuelva.");
                        break;
                }
                return;
        }
    }

    /// <summary>
    /// Las solicitudes que quedaron abiertas de una ejecución anterior se cierran como
    /// canceladas: el vehículo ya no está esperando y el controlador se reinició.
    /// </summary>
    private async Task CerrarLasDelArranqueAnteriorAsync(CancellationToken cancelacion)
    {
        _ultimaRevision = Ahora();
        try
        {
            using var ambito = _ambitos.CreateScope();
            var bd = ambito.ServiceProvider.GetRequiredService<SemaforosContext>();
            var abiertas = _abiertas.Select(s => s.Id).ToList();
            var viejas = await bd.SolicitudesEmergencia
                .Where(s => s.FechaCierreUtc == null
                    && (s.Estado == EstadoSolicitudEmergencia.Pendiente || s.Estado == EstadoSolicitudEmergencia.Atendida)
                    && !abiertas.Contains(s.Id))
                .ToListAsync(cancelacion);
            var ahora = Ahora();
            foreach (var vieja in viejas)
            {
                vieja.Estado = vieja.Estado == EstadoSolicitudEmergencia.Atendida
                    ? EstadoSolicitudEmergencia.Atendida
                    : EstadoSolicitudEmergencia.Cancelada;
                vieja.FechaCierreUtc = ahora > vieja.FechaRecepcionUtc ? ahora : vieja.FechaRecepcionUtc;
                vieja.AccionEjecutada = vieja.Estado == EstadoSolicitudEmergencia.Atendida
                    ? "Se cerró al reiniciarse la aplicación: la hora real del fin del verde no se conoce."
                    : "Cancelada por el sistema: la aplicación se reinició antes de atenderla y no se reenvía fuera de tiempo.";
            }
            await bd.SaveChangesAsync(cancelacion);
            _revisadasAlArrancar = true;
            if (viejas.Count > 0)
            {
                _registro.LogWarning("Se cerraron {Cantidad} solicitudes de emergencia que quedaron abiertas antes del reinicio.", viejas.Count);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _registro.LogWarning("No se pudieron revisar las solicitudes de emergencia anteriores: {Motivo}. Se reintenta en 10 s.", ex.Message);
        }
    }

    // ------------------------------------------------------------------
    // Ayudas
    // ------------------------------------------------------------------

    private SolicitudAbierta? ActivaDe(string interseccion) => _abiertas
        .Where(s => s.Interseccion == interseccion)
        .OrderBy(s => s.RecepcionUtc)
        .ThenBy(s => s.Id)
        .FirstOrDefault();

    private bool EstaEnVerde(SolicitudAbierta solicitud) =>
        Vista(solicitud.Interseccion).Controlador is { Fase: nameof(FaseControlador.Verde), Turno: nameof(TurnoControlador.Emergencia) } c
        && c.Activo == solicitud.Acceso.ToString();

    private VistaInterseccion Vista(string interseccion) => interseccion == "B" ? _estado.ObtenerB() : _estado.ObtenerA();

    private OrigenDatos OrigenDe(string interseccion) => interseccion == "B"
        ? OrigenDatos.Simulado
        : Vista(interseccion).Origen == nameof(OrigenDatos.Emulado) ? OrigenDatos.Emulado : OrigenDatos.Real;

    private async Task<ResultadoComando> EnviarAsync(string interseccion, ComandoControlador comando, CancellationToken cancelacion)
    {
        try
        {
            return await _controladores[interseccion].EnviarAsync(comando, cancelacion);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _registro.LogWarning("No se pudo enviar {Comando} a {Interseccion}: {Motivo}", comando.Texto, interseccion, ex.Message);
            return new ResultadoComando(EstadoResultado.SinConexion, ex.Message);
        }
    }

    /// <summary>Guarda la acción ejecutada solo si cambió (así no se escribe cada 2 s lo mismo).</summary>
    private async Task AnotarAsync(SolicitudAbierta solicitud, string accion)
    {
        accion = Recortar(accion);
        if (accion == solicitud.UltimaAccion)
        {
            return;
        }
        solicitud.UltimaAccion = accion;
        await IntentarGuardarAsync(solicitud.Id, fila => fila.AccionEjecutada = accion);
    }

    private async Task GuardarAsync(int id, Action<SolicitudEmergencia> cambiar, CancellationToken cancelacion)
    {
        using var ambito = _ambitos.CreateScope();
        var bd = ambito.ServiceProvider.GetRequiredService<SemaforosContext>();
        var fila = await bd.SolicitudesEmergencia.SingleAsync(s => s.Id == id, cancelacion);
        cambiar(fila);
        await bd.SaveChangesAsync(cancelacion);
    }

    /// <summary>
    /// Para los cambios que hace el servidor solo: si la base no responde, se anota en el
    /// registro y se sigue (la solicitud continúa en memoria).
    /// </summary>
    private async Task IntentarGuardarAsync(int id, Action<SolicitudEmergencia> cambiar)
    {
        try
        {
            // Se guarda aunque la aplicación se esté deteniendo: es el historial de la solicitud.
            await GuardarAsync(id, cambiar, CancellationToken.None);
        }
        catch (Exception ex)
        {
            _registro.LogWarning("No se pudo guardar el avance de la solicitud de emergencia #{Id}: {Motivo}", id, ex.Message);
        }
    }

    private void PublicarEtapas() =>
        Volatile.Write(ref _etapas, _abiertas.ToDictionary(s => s.Id, s => s.Etapa));

    private DateTime Ahora() => _reloj.GetUtcNow().UtcDateTime;

    private static string Recortar(string texto) => texto.Length <= LargoMaximoAccion ? texto : texto[..LargoMaximoAccion];

    public static string Nombre(Orientacion acceso) => acceso switch
    {
        Orientacion.Norte => "Norte",
        Orientacion.Sur => "Sur",
        Orientacion.Este => "Este",
        _ => "Oeste",
    };

    public static string NombreVehiculo(TipoVehiculoEmergencia tipo) => tipo switch
    {
        TipoVehiculoEmergencia.Ambulancia => "Ambulancia",
        TipoVehiculoEmergencia.Bomberos => "Bomberos",
        TipoVehiculoEmergencia.Policia => "Policía",
        _ => tipo.ToString(),
    };

    public static string NombreEstado(EstadoSolicitudEmergencia estado) => estado switch
    {
        EstadoSolicitudEmergencia.Pendiente => "Pendiente",
        EstadoSolicitudEmergencia.Atendida => "Atendida",
        EstadoSolicitudEmergencia.Rechazada => "Rechazada",
        EstadoSolicitudEmergencia.Cancelada => "Cancelada",
        _ => estado.ToString(),
    };

    /// <summary>Una solicitud abierta (pendiente o en verde) en memoria.</summary>
    private sealed class SolicitudAbierta(int id, string interseccion, Orientacion acceso, int solicitanteId, DateTime recepcionUtc)
    {
        public int Id { get; } = id;
        public string Interseccion { get; } = interseccion;
        public Orientacion Acceso { get; } = acceso;
        public int SolicitanteId { get; } = solicitanteId;
        public DateTime RecepcionUtc { get; } = recepcionUtc;
        public EtapaEmergencia Etapa { get; set; } = EtapaEmergencia.EnEspera;

        /// <summary>true si E pudo llegar al controlador: al cancelarla o rechazarla hay que enviar C.</summary>
        public bool SeEnvio { get; set; }

        public DateTime? UltimoIntentoUtc { get; set; }
        public DateTime? EnviadaUtc { get; set; }
        public DateTime? VerdeUtc { get; set; }
        public string? UltimaAccion { get; set; }
    }
}
