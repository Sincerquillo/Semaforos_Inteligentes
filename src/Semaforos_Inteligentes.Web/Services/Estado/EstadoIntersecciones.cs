using Semaforos_Inteligentes.Web.Entities;
using Semaforos_Inteligentes.Web.Services.Arduino.Protocolo;

namespace Semaforos_Inteligentes.Web.Services.Estado;

public enum EstadoConexion
{
    Iniciando,
    PuertoSinConfigurar,
    Conectando,
    Conectado,
    SinConexion,
}

public enum SincronizacionParametros
{
    Pendiente,
    Sincronizados,
    Diferentes,
    SinBaseDeDatos,
}

/// <summary>
/// Estado en memoria de las dos intersecciones: A (Arduino o emulador) y B (simulada).
/// El gemelo digital solo muestra lo que guarda esta clase. No se guarda en la base
/// cada segundo. Es seguro usarla desde varios hilos a la vez.
/// </summary>
public sealed class EstadoIntersecciones
{
    /// <summary>Si pasa más tiempo sin mensajes, los datos se consideran no actualizados.</summary>
    public static readonly TimeSpan VigenciaDatos = TimeSpan.FromSeconds(3);

    public EstadoIntersecciones(TimeProvider reloj)
    {
        A = new EstadoInterseccion("A", OrigenDatos.Real, "La aplicación está arrancando.", reloj);
        B = new EstadoInterseccion("B", OrigenDatos.Simulado, "El simulador de la intersección B está arrancando.", reloj);
    }

    /// <summary>Intersección A: la actualiza el ServicioArduino.</summary>
    public EstadoInterseccion A { get; }

    /// <summary>Intersección B: la actualiza el SimuladorInterseccionB.</summary>
    public EstadoInterseccion B { get; }

    public VistaInterseccion ObtenerA() => A.Obtener();

    public VistaInterseccion ObtenerB() => B.Obtener();

    // Atajos para la intersección A (los usa el ServicioArduino desde la Fase 4).

    /// <summary>true cuando el controlador de A ya envió "inicio" o un estado en esta conexión.</summary>
    public bool ControladorListo => A.ControladorListo;

    public void MarcarSinConexion(EstadoConexion conexion, string detalle) => A.MarcarSinConexion(conexion, detalle);

    public void MarcarConectando(OrigenDatos origen, string descripcion) => A.MarcarConectando(origen, descripcion);

    public void MarcarConectado(string descripcion) => A.MarcarConectado(descripcion);

    public void MarcarParametros(SincronizacionParametros estado) => A.MarcarParametros(estado);

    public void ContarLineaDescartada() => A.ContarLineaDescartada();

    /// <summary>Aplica un mensaje del controlador de A. Devuelve true si es el primero desde que se conectó.</summary>
    public bool Aplicar(MensajeControlador mensaje) => A.Aplicar(mensaje);
}

/// <summary>Estado en memoria de una intersección. Es seguro usarlo desde varios hilos.</summary>
public sealed class EstadoInterseccion
{
    /// <summary>Cuánto tiempo se guardan en memoria los cambios de luz para el diagrama de tiempos.</summary>
    public static readonly TimeSpan HistorialLuces = TimeSpan.FromMinutes(3);

    private readonly object _candado = new();
    private readonly string _codigo;
    private readonly TimeProvider _reloj;

    // Historia reciente de las luces (Fase 7, diagrama de tiempos). Color null = sin datos.
    private readonly List<(DateTime Utc, Orientacion Acceso, ColorSemaforo? Color)> _historial = [];
    private readonly ColorSemaforo?[] _colorActual = new ColorSemaforo?[4];
    private readonly ColorSemaforo?[] _colorBase = new ColorSemaforo?[4];   // colores antes del cambio más viejo guardado

    private EstadoConexion _conexion = EstadoConexion.Iniciando;
    private string _detalle;
    private OrigenDatos _origen;
    private bool _controladorListo;
    private DateTime? _ultimoMensajeUtc;
    private MensajeEstado? _estado;
    private MensajeConfiguracion? _configuracion;
    private SincronizacionParametros _parametros = SincronizacionParametros.Pendiente;
    private long _lineasDescartadas;
    private IReadOnlyList<int>? _vehiculos;

    public EstadoInterseccion(string codigo, OrigenDatos origen, string detalle, TimeProvider reloj)
    {
        _codigo = codigo;
        _origen = origen;
        _detalle = detalle;
        _reloj = reloj;
    }

    /// <summary>true cuando el controlador ya envió "inicio" o un estado en esta conexión.</summary>
    public bool ControladorListo
    {
        get { lock (_candado) { return _conexion == EstadoConexion.Conectado && _controladorListo; } }
    }

    public VistaInterseccion Obtener()
    {
        lock (_candado)
        {
            bool actualizados = _conexion == EstadoConexion.Conectado
                && _controladorListo
                && _estado is not null
                && _ultimoMensajeUtc is not null
                && Ahora() - _ultimoMensajeUtc.Value <= EstadoIntersecciones.VigenciaDatos;

            string detalle = _conexion == EstadoConexion.Conectado && _controladorListo && !actualizados
                ? "Datos no actualizados: el controlador no envía mensajes desde hace más de 3 segundos."
                : _detalle;

            return new VistaInterseccion(
                _codigo,
                _origen.ToString(),
                _conexion.ToString(),
                detalle,
                actualizados,
                _ultimoMensajeUtc,
                actualizados ? Vista(_estado!) : null,
                new VistaParametros(_parametros.ToString(), _configuracion?.Tiempos),
                _lineasDescartadas,
                // Vehículos simulados: solo los de B (sección 3: en A no se dibujan vehículos inventados).
                actualizados ? _vehiculos : null);
        }
    }

    /// <summary>
    /// Cambios de luz de los últimos segundos (como máximo 3 minutos), para el diagrama de
    /// tiempos. Solo tiene lo que informó el controlador; sin conexión, la luz es null.
    /// </summary>
    public VistaLuces ObtenerLuces(TimeSpan ventana)
    {
        if (ventana > HistorialLuces)
        {
            ventana = HistorialLuces;
        }
        lock (_candado)
        {
            var ahora = Ahora();
            Podar(ahora);
            var desde = ahora - ventana;
            var iniciales = _colorBase.ToArray();
            var cambios = new List<VistaCambioLuz>();
            foreach (var (utc, acceso, color) in _historial)
            {
                if (utc <= desde)
                {
                    iniciales[(int)acceso] = color;
                }
                else
                {
                    cambios.Add(new VistaCambioLuz(utc, acceso.ToString(), color?.ToString()));
                }
            }
            bool actualizados = _conexion == EstadoConexion.Conectado && _controladorListo && _estado is not null
                && _ultimoMensajeUtc is not null && ahora - _ultimoMensajeUtc.Value <= EstadoIntersecciones.VigenciaDatos;
            return new VistaLuces(_codigo, desde, ahora, actualizados, _ultimoMensajeUtc,
                iniciales.Select(color => color?.ToString()).ToArray(), cambios);
        }
    }

    // ------------------------------------------------------------------
    // Cambios de conexión
    // ------------------------------------------------------------------

    public void MarcarSinConexion(EstadoConexion conexion, string detalle)
    {
        lock (_candado)
        {
            _conexion = conexion;
            _detalle = detalle;
            _controladorListo = false;
            _estado = null;
            _parametros = SincronizacionParametros.Pendiente;
            RegistrarSinDatos();
        }
    }

    public void MarcarConectando(OrigenDatos origen, string descripcion)
    {
        lock (_candado)
        {
            _conexion = EstadoConexion.Conectando;
            _origen = origen;
            _detalle = $"Conectando con {descripcion}…";
            _controladorListo = false;
            _estado = null;
            RegistrarSinDatos();
        }
    }

    public void MarcarConectado(string descripcion)
    {
        lock (_candado)
        {
            _conexion = EstadoConexion.Conectado;
            _detalle = $"Conectado con {descripcion}. Esperando el primer mensaje del controlador.";
            _controladorListo = false;
            _estado = null;
            _parametros = SincronizacionParametros.Pendiente;
            RegistrarSinDatos();
        }
    }

    public void MarcarParametros(SincronizacionParametros estado)
    {
        lock (_candado) { _parametros = estado; }
    }

    public void ContarLineaDescartada()
    {
        lock (_candado) { _lineasDescartadas++; }
    }

    /// <summary>Vehículos simulados que esperan en cada acceso (N, S, E, O). Solo para B.</summary>
    public void ActualizarVehiculos(IReadOnlyList<int> vehiculos)
    {
        lock (_candado) { _vehiculos = vehiculos; }
    }

    // ------------------------------------------------------------------
    // Mensajes del controlador
    // ------------------------------------------------------------------

    /// <summary>Aplica un mensaje. Devuelve true si es el primero desde que se conectó.</summary>
    public bool Aplicar(MensajeControlador mensaje)
    {
        lock (_candado)
        {
            bool primero = !_controladorListo;
            _ultimoMensajeUtc = Ahora();
            _controladorListo = true;
            _detalle = mensaje is MensajeInicio ? "El controlador se reinició y está listo." : "Recibiendo datos del controlador.";

            switch (mensaje)
            {
                case MensajeInicio:
                    _estado = null;   // después de un reinicio no se supone nada del estado anterior
                    RegistrarSinDatos();
                    break;
                case MensajeEstado estado:
                    _estado = estado;
                    foreach (var acceso in CodigosProtocolo.Accesos)
                    {
                        RegistrarColor(acceso, estado.Luces[(int)acceso]);
                    }
                    break;
                case MensajeFase fase when _estado is not null:
                    _estado = _estado with { Fase = fase.Fase, Activo = fase.Activo, Turno = fase.Turno, T = 0 };
                    break;
                case MensajeLuz luz when _estado is not null:
                    var luces = _estado.Luces.ToArray();
                    luces[(int)luz.Acceso] = luz.A;
                    _estado = _estado with { Luces = luces };
                    RegistrarColor(luz.Acceso, luz.A);
                    break;
                case MensajeSensor sensor when _estado is not null:
                    var sensores = _estado.Sensores.Select(acceso => (IReadOnlyList<bool>)acceso.ToArray()).ToArray();
                    var bits = (bool[])sensores[(int)sensor.Acceso];
                    bits[sensor.Sensor - 1] = sensor.Detecta;
                    var ocupacion = _estado.Ocupacion.ToArray();
                    ocupacion[(int)sensor.Acceso] = bits.Count(bit => bit);
                    _estado = _estado with { Sensores = sensores, Ocupacion = ocupacion };
                    break;
                case MensajeConfiguracion configuracion:
                    _configuracion = configuracion;
                    break;
            }
            return primero;
        }
    }

    private DateTime Ahora() => _reloj.GetUtcNow().UtcDateTime;

    // ------------------------------------------------------------------
    // Historia reciente de las luces (con el candado tomado)
    // ------------------------------------------------------------------

    private void RegistrarColor(Orientacion acceso, ColorSemaforo? color)
    {
        int i = (int)acceso;
        if (_colorActual[i] == color)
        {
            return;
        }
        _colorActual[i] = color;
        var ahora = Ahora();
        _historial.Add((ahora, acceso, color));
        Podar(ahora);
    }

    /// <summary>Sin conexión o después de un reinicio no se sabe qué luces hay.</summary>
    private void RegistrarSinDatos()
    {
        foreach (var acceso in CodigosProtocolo.Accesos)
        {
            RegistrarColor(acceso, null);
        }
    }

    /// <summary>Olvida lo que tiene más de 3 minutos, guardando cómo quedó cada luz.</summary>
    private void Podar(DateTime ahora)
    {
        var limite = ahora - HistorialLuces;
        int viejos = 0;
        while (viejos < _historial.Count && _historial[viejos].Utc < limite)
        {
            var (_, acceso, color) = _historial[viejos];
            _colorBase[(int)acceso] = color;
            viejos++;
        }
        if (viejos > 0)
        {
            _historial.RemoveRange(0, viejos);
        }
    }

    private static VistaControlador Vista(MensajeEstado estado) => new(
        estado.Fase.ToString(),
        estado.Activo?.ToString(),
        estado.Turno.ToString(),
        estado.T,
        CodigosProtocolo.Accesos
            .Select(acceso => new VistaAcceso(
                acceso.ToString(),
                estado.Luces[(int)acceso].ToString(),
                estado.Sensores[(int)acceso],
                estado.Ocupacion[(int)acceso]))
            .ToArray(),
        estado.Fila.Select(acceso => acceso.ToString()).ToArray(),
        estado.Emergencia?.ToString(),
        estado.Manual?.ToString(),
        estado.Coordinacion is { } coordinacion
            ? new VistaCoordinacionControlador(coordinacion.Corredor, coordinacion.Retenidos.Select(acceso => acceso.ToString()).ToArray())
            : null);
}
