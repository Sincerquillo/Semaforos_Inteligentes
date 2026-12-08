using System.Text;
using Semaforos_Inteligentes.Web.Entities;
using Semaforos_Inteligentes.Web.Services.Arduino.Protocolo;

namespace Semaforos_Inteligentes.Web.Services.Motor;

/// <summary>
/// Motor de intersección: las mismas reglas del firmware (secciones 5.3 y 5.6 de la
/// especificación), escritas en C#. Lo usan el emulador de la intersección A y, desde
/// la Fase 6, la intersección B. Habla el mismo protocolo que el Arduino: recibe
/// comandos de texto ("M,N", "T,VMIN,6000"...) y produce los mismos mensajes.
///
/// No tiene reloj propio: quien lo usa le pasa la hora en milisegundos. Así se puede
/// probar milisegundo a milisegundo, igual que el firmware en el simulador.
/// La estructura sigue a la del .ino para que sea fácil compararlos.
///
/// Fase 6 (coordinación A–B, sección 7.2): con el comando "X" el servidor pide el
/// corredor Este–Oeste (Este y Oeste en verde a la vez) o retiene accesos (no reciben
/// verde). El firmware tiene lo mismo desde la Fase 6B, y también el campo "fin" de cada
/// amarillo (F0-10).
/// </summary>
public sealed class MotorInterseccion
{
    public const int IntervaloSensoresMs = 50;
    public const int LecturasAntirrebote = 3;
    public const int IntervaloEstadoMs = 1000;
    public const int MinimoEntreManualesMs = 5000;
    public const bool ManualRequiereDemanda = true;     // F0-4 / PC-03
    public const bool EmergenciaRequiereDemanda = false; // F0-4

    /// <summary>
    /// Si no llega otro comando X en este tiempo, el controlador vuelve solo al modo
    /// normal (sin corredor ni retenciones). El servidor lo repite cada segundo.
    /// </summary>
    public const int ConfirmacionCoordinacionMs = 3000;

    private const int LargoMaximoComando = 24;
    private const int NumAccesos = 4;
    private const int NumSensores = 3;
    private const int Ninguno = -1;
    private const int Este = 2;
    private const int Oeste = 3;
    private static readonly int[] AccesosCorredor = [Este, Oeste];

    // Índices de acceso: 0 = Norte, 1 = Sur, 2 = Este, 3 = Oeste (como en el firmware).
    private static readonly IReadOnlyList<Orientacion> Accesos = CodigosProtocolo.Accesos;

    private readonly Dictionary<ParametroTiempo, int> _tiempos = new()
    {
        [ParametroTiempo.VMIN] = 6000,
        [ParametroTiempo.VMAX] = 20000,
        [ParametroTiempo.EXT] = 2000,
        [ParametroTiempo.AMA] = 3000,
        [ParametroTiempo.DES] = 1000,
        [ParametroTiempo.MAN] = 8000,
        [ParametroTiempo.EMG] = 10000,
    };

    private int[] _ordenDesempate;   // índices de acceso en el orden de desempate
    private readonly ColorSemaforo[] _color = new ColorSemaforo[NumAccesos];
    private readonly bool[,] _presencia = new bool[NumAccesos, NumSensores];   // lo que "ve" cada sensor ahora
    private readonly bool[,] _detecta = new bool[NumAccesos, NumSensores];     // estado aceptado tras el antirrebote
    private readonly int[,] _lecturasDistintas = new int[NumAccesos, NumSensores];
    private readonly List<int> _fila = [];
    private readonly Queue<MensajeControlador> _salida = new();

    private FaseControlador _fase = FaseControlador.Despeje;
    private TurnoControlador _turno = TurnoControlador.Normal;
    private int _activo = Ninguno;
    private long _inicioFase;
    private long _ultimaDeteccion;
    private int _manual = Ninguno;
    private int _emergencia = Ninguno;
    private long _ultimaOrdenManual;
    private bool _huboOrdenManual;
    private long _ultimaLecturaSensores;
    private long _ultimoEstado;
    private long _ahora;
    private bool _iniciado;

    // Coordinación (Fase 6): lo que pidió el servidor con el último comando X.
    private bool _corredorPedido;
    private readonly bool[] _retenido = new bool[NumAccesos];
    private long _ultimaCoordinacion;

    /// <param name="ordenDesempate">Las letras N, S, E y O en el orden de desempate (por defecto "NSEO").</param>
    public MotorInterseccion(string ordenDesempate = "NSEO")
    {
        _ordenDesempate = LeerOrden(ordenDesempate);
    }

    /// <summary>Orden de desempate vigente, por ejemplo "NSEO".</summary>
    public string OrdenDesempate => new(_ordenDesempate.Select(a => CodigosProtocolo.Letra(Accesos[a])).ToArray());

    /// <summary>
    /// Cambia el orden de desempate (Fase 7C, solo para B: el firmware no tiene ese comando,
    /// PC-14). Solo decide el orden en que entran a la fila los accesos que empiezan a pedir
    /// paso a la vez; no toca las luces, así que se puede cambiar en cualquier momento.
    /// </summary>
    public void CambiarDesempate(string ordenDesempate) => _ordenDesempate = LeerOrden(ordenDesempate);

    private static int[] LeerOrden(string ordenDesempate)
    {
        if (ordenDesempate.Length != NumAccesos || ordenDesempate.Distinct().Count() != NumAccesos
            || ordenDesempate.Any(letra => !"NSEO".Contains(letra)))
        {
            throw new ArgumentException("El orden de desempate debe tener N, S, E y O una vez cada una.", nameof(ordenDesempate));
        }
        return ordenDesempate.Select(letra => Indice(CodigosProtocolo.Acceso(letra))).ToArray();
    }

    // ------------------------------------------------------------------
    // Uso desde fuera
    // ------------------------------------------------------------------

    public FaseControlador Fase => _fase;
    public TurnoControlador Turno => _turno;
    public Orientacion? Activo => _activo == Ninguno ? null : Accesos[_activo];
    public IReadOnlyList<ColorSemaforo> Luces => _color.ToArray();
    public int Tiempo(ParametroTiempo parametro) => _tiempos[parametro];
    public bool TieneDemanda(Orientacion acceso) => TieneDemanda(Indice(acceso));
    public bool CorredorPedido => _corredorPedido;
    public bool EstaRetenido(Orientacion acceso) => _retenido[Indice(acceso)];

    /// <summary>Lo que "ve" un sensor (1 = S1, 2 = S2, 3 = S3). Pasa por el antirrebote, como en la placa.</summary>
    public void EstablecerPresencia(Orientacion acceso, int sensor, bool presente)
    {
        if (sensor is < 1 or > NumSensores)
        {
            throw new ArgumentOutOfRangeException(nameof(sensor));
        }
        _presencia[Indice(acceso), sensor - 1] = presente;
    }

    /// <summary>Equivale al final de setup() del firmware (sin la prueba de luces).</summary>
    public void Iniciar(long ahora)
    {
        _ahora = ahora;
        for (int a = 0; a < NumAccesos; a++)
        {
            _color[a] = ColorSemaforo.Rojo;
            for (int s = 0; s < NumSensores; s++)
            {
                _detecta[a, s] = _presencia[a, s];
                _lecturasDistintas[a, s] = 0;
            }
        }
        _fila.Clear();
        _salida.Clear();
        _fase = FaseControlador.Despeje;
        _turno = TurnoControlador.Normal;
        _activo = Ninguno;
        _manual = Ninguno;
        _emergencia = Ninguno;
        _huboOrdenManual = false;
        _corredorPedido = false;
        Array.Clear(_retenido);
        _inicioFase = ahora;
        _ultimaLecturaSensores = ahora;
        _ultimoEstado = ahora;
        _iniciado = true;

        Emitir(new MensajeInicio("Semaforo listo"));
        Emitir(ObtenerEstado());
    }

    /// <summary>Equivale a una vuelta de loop() del firmware, sin la lectura de comandos.</summary>
    public void Avanzar(long ahora)
    {
        RequerirIniciado();
        _ahora = ahora;

        if (ahora - _ultimaLecturaSensores >= IntervaloSensoresMs)
        {
            _ultimaLecturaSensores = ahora;
            ActualizarSensores();
        }

        VencerCoordinacion();
        ActualizarFila();
        ActualizarControl();

        if (ahora - _ultimoEstado >= IntervaloEstadoMs)
        {
            _ultimoEstado = ahora;
            Emitir(ObtenerEstado());
        }
    }

    /// <summary>
    /// Procesa una línea de comando (sin el salto de línea) como lo hace el firmware al
    /// principio de loop(): ignora \r, espacios y tabuladores, acepta minúsculas, cambia
    /// los caracteres raros por '#' y rechaza los comandos de más de 24 caracteres.
    /// </summary>
    public void ProcesarComando(string linea, long ahora)
    {
        RequerirIniciado();
        _ahora = ahora;

        var comando = new StringBuilder();
        bool demasiadoLargo = false;
        foreach (char original in linea)
        {
            char c = original;
            if (c is '\r' or ' ' or '\t')
            {
                continue;
            }
            if (comando.Length < LargoMaximoComando)
            {
                if (c < 32 || c > 126)
                {
                    c = '#';
                }
                comando.Append(char.ToUpperInvariant(c));
            }
            else
            {
                demasiadoLargo = true;
            }
        }

        string texto = comando.ToString();
        if (demasiadoLargo)
        {
            Responder(texto, false, "Comando demasiado largo");
        }
        else if (texto.Length > 0)
        {
            Procesar(texto);
        }
    }

    /// <summary>Devuelve y vacía los mensajes producidos desde la última llamada.</summary>
    public IReadOnlyList<MensajeControlador> TomarMensajes()
    {
        var mensajes = _salida.ToArray();
        _salida.Clear();
        return mensajes;
    }

    public MensajeEstado ObtenerEstado()
    {
        var sensores = new IReadOnlyList<bool>[NumAccesos];
        var ocupacion = new int[NumAccesos];
        for (int a = 0; a < NumAccesos; a++)
        {
            sensores[a] = Enumerable.Range(0, NumSensores).Select(s => _detecta[a, s]).ToArray();
            ocupacion[a] = Ocupacion(a);
        }
        return new MensajeEstado(
            _ahora, _fase, Activo, _turno, _ahora - _inicioFase,
            _color.ToArray(), sensores, ocupacion,
            _fila.Select(a => Accesos[a]).ToArray(),
            _emergencia == Ninguno ? null : Accesos[_emergencia],
            _manual == Ninguno ? null : Accesos[_manual],
            new EstadoCoordinacion(
                _corredorPedido,
                Enumerable.Range(0, NumAccesos).Where(a => _retenido[a]).Select(a => Accesos[a]).ToArray()));
    }

    // ------------------------------------------------------------------
    // Luces (candado de seguridad)
    // ------------------------------------------------------------------

    /// <summary>
    /// Única forma de cambiar un color. Si el cambio es inseguro, no lo hace y devuelve
    /// false: verde solo con todo en rojo (salvo Este y Oeste en el corredor), amarillo
    /// solo después de verde y nunca de verde a rojo directo.
    /// </summary>
    private bool CambiarColor(int acceso, ColorSemaforo color)
    {
        var anterior = _color[acceso];
        if (anterior == color)
        {
            return true;
        }

        if (color == ColorSemaforo.Verde)
        {
            if (!PuedeDarVerde(acceso))
            {
                return false;
            }
        }
        else if (color == ColorSemaforo.Amarillo)
        {
            if (anterior != ColorSemaforo.Verde)
            {
                return false;
            }
        }
        else if (anterior == ColorSemaforo.Verde)
        {
            return false;
        }

        _color[acceso] = color;
        Emitir(new MensajeLuz(_ahora, Accesos[acceso], anterior, color));
        return true;
    }

    /// <summary>
    /// Un acceso recibe verde solo si todos los demás están en rojo. Única excepción
    /// (Fase 6, PC-01): durante el verde del corredor, Este puede ponerse en verde con
    /// Oeste en verde (y al revés), siempre con Norte y Sur en rojo. Solo siguen recto.
    /// </summary>
    private bool PuedeDarVerde(int acceso)
    {
        // Verde solo desde rojo (nunca de amarillo a verde).
        if (_color[acceso] != ColorSemaforo.Rojo)
        {
            return false;
        }
        bool enCorredor = _fase == FaseControlador.Verde && _turno == TurnoControlador.Corredor && EsDelCorredor(acceso);
        for (int a = 0; a < NumAccesos; a++)
        {
            if (a == acceso || _color[a] == ColorSemaforo.Rojo)
            {
                continue;
            }
            bool socioEnVerde = enCorredor && EsDelCorredor(a) && _color[a] == ColorSemaforo.Verde;
            if (!socioEnVerde)
            {
                return false;
            }
        }
        return true;
    }

    private static bool EsDelCorredor(int acceso) => acceso is Este or Oeste;

    // ------------------------------------------------------------------
    // Sensores
    // ------------------------------------------------------------------

    private void ActualizarSensores()
    {
        for (int a = 0; a < NumAccesos; a++)
        {
            for (int s = 0; s < NumSensores; s++)
            {
                bool lectura = _presencia[a, s];
                if (lectura == _detecta[a, s])
                {
                    _lecturasDistintas[a, s] = 0;
                }
                else
                {
                    _lecturasDistintas[a, s]++;
                    if (_lecturasDistintas[a, s] >= LecturasAntirrebote)
                    {
                        _detecta[a, s] = lectura;
                        _lecturasDistintas[a, s] = 0;
                        Emitir(new MensajeSensor(_ahora, Accesos[a], s + 1, lectura));
                    }
                }
            }
        }
    }

    private int Ocupacion(int acceso)
    {
        int total = 0;
        for (int s = 0; s < NumSensores; s++)
        {
            if (_detecta[acceso, s])
            {
                total++;
            }
        }
        return total;
    }

    private bool TieneDemanda(int acceso) => Ocupacion(acceso) > 0;

    // ------------------------------------------------------------------
    // Fila de espera
    // ------------------------------------------------------------------

    private void ActualizarFila()
    {
        foreach (int a in _ordenDesempate)
        {
            bool tieneElVerde = _fase == FaseControlador.Verde
                && (_activo == a || (_turno == TurnoControlador.Corredor && _color[a] == ColorSemaforo.Verde));
            if (!TieneDemanda(a))
            {
                _fila.Remove(a);
            }
            else if (!tieneElVerde && !_fila.Contains(a))
            {
                _fila.Add(a);
            }
        }
    }

    // ------------------------------------------------------------------
    // Lógica de control
    // ------------------------------------------------------------------

    private void ActualizarControl()
    {
        long transcurrido = _ahora - _inicioFase;
        switch (_fase)
        {
            case FaseControlador.Verde:
                if (_turno == TurnoControlador.Corredor)
                {
                    AtenderCorredor(transcurrido);
                }
                else
                {
                    AtenderVerde(transcurrido);
                }
                break;
            case FaseControlador.Amarillo:
                if (transcurrido >= _tiempos[ParametroTiempo.AMA])
                {
                    IniciarDespeje();
                }
                break;
            case FaseControlador.Despeje:
                if (transcurrido >= _tiempos[ParametroTiempo.DES])
                {
                    ElegirSiguiente();
                }
                break;
            case FaseControlador.Reposo:
                ElegirSiguiente();
                break;
        }
    }

    private void AtenderVerde(long transcurrido)
    {
        if (TieneDemanda(_activo))
        {
            _ultimaDeteccion = _ahora;
        }

        if (_emergencia == _activo && _turno != TurnoControlador.Emergencia)
        {
            if (_turno == TurnoControlador.Manual)
            {
                _manual = Ninguno;
            }
            CambiarFase(FaseControlador.Verde, _activo, TurnoControlador.Emergencia);
            return;
        }
        if (_manual == _activo && _turno == TurnoControlador.Normal)
        {
            CambiarFase(FaseControlador.Verde, _activo, TurnoControlador.Manual);
            return;
        }
        // Fase 6: si se pide el corredor con Este u Oeste en verde normal, ese verde pasa
        // a ser el del corredor sin cortarse, y el otro acceso se suma si tiene vehículos.
        if (_corredorPedido && _turno == TurnoControlador.Normal && EsDelCorredor(_activo) && _emergencia == Ninguno)
        {
            CambiarFase(FaseControlador.Verde, Ninguno, TurnoControlador.Corredor);
            _ultimaDeteccion = _ahora;
            UnirAlCorredor();
            return;
        }

        if (MotivoParaTerminar(transcurrido) is { } motivo)
        {
            IniciarAmarillo(motivo);
        }
    }

    /// <summary>
    /// Si el verde del acceso activo debe terminar ahora, devuelve por qué (F0-10); si
    /// no, null. El motivo viaja en el mensaje "fase" del amarillo (campo "fin").
    /// </summary>
    private MotivoFinVerde? MotivoParaTerminar(long transcurrido)
    {
        long vmin = _tiempos[ParametroTiempo.VMIN];
        if (_emergencia != Ninguno && _emergencia != _activo)
        {
            return MotivoFinVerde.Emergencia;
        }
        if (_turno == TurnoControlador.Emergencia)
        {
            return transcurrido >= _tiempos[ParametroTiempo.EMG] ? MotivoFinVerde.Emergencia : null;
        }
        if (_turno == TurnoControlador.Manual)
        {
            return transcurrido >= _tiempos[ParametroTiempo.MAN] ? MotivoFinVerde.Manual : null;
        }
        if (_manual != Ninguno)
        {
            return transcurrido >= vmin ? MotivoFinVerde.Manual : null;
        }
        // Fase 6: el corredor tiene prioridad sobre el verde normal de Norte o Sur, que
        // termina al cumplir el mínimo (si Este u Oeste tienen vehículos que lo esperan).
        if (_corredorPedido && _turno == TurnoControlador.Normal && (TieneDemanda(Este) || TieneDemanda(Oeste)))
        {
            return transcurrido >= vmin ? MotivoFinVerde.Coordinacion : null;
        }
        if (transcurrido >= _tiempos[ParametroTiempo.VMAX])
        {
            return MotivoFinVerde.Maximo;
        }
        return transcurrido >= vmin && _ahora - _ultimaDeteccion >= _tiempos[ParametroTiempo.EXT]
            ? MotivoFinVerde.SinDemanda
            : null;
    }

    private void ElegirSiguiente()
    {
        if (_emergencia != Ninguno)
        {
            if (EmergenciaRequiereDemanda && !TieneDemanda(_emergencia))
            {
                _emergencia = Ninguno;
            }
            else
            {
                IniciarVerde(_emergencia, TurnoControlador.Emergencia);
                return;
            }
        }

        // Fase 6: el corredor va antes que los turnos manuales y que la fila.
        if (_corredorPedido && (TieneDemanda(Este) || TieneDemanda(Oeste)))
        {
            IniciarCorredor();
            return;
        }

        if (_manual != Ninguno)
        {
            if (ManualRequiereDemanda && !TieneDemanda(_manual))
            {
                _manual = Ninguno;
            }
            else
            {
                IniciarVerde(_manual, TurnoControlador.Manual);
                return;
            }
        }

        // Primer acceso de la fila que no esté retenido (Fase 6). El retenido conserva su
        // lugar: cuando se libera, es el siguiente si nadie esperaba desde antes.
        int siguiente = _fila.FindIndex(a => !_retenido[a]);
        if (siguiente >= 0)
        {
            IniciarVerde(_fila[siguiente], TurnoControlador.Normal);
            return;
        }

        if (_fase != FaseControlador.Reposo)
        {
            CambiarFase(FaseControlador.Reposo, Ninguno, TurnoControlador.Normal);
        }
    }

    private void IniciarVerde(int acceso, TurnoControlador turno)
    {
        if (turno == TurnoControlador.Normal && !TieneDemanda(acceso))
        {
            return;
        }
        if (!CambiarColor(acceso, ColorSemaforo.Verde))
        {
            return;
        }
        _fila.Remove(acceso);
        _ultimaDeteccion = _ahora;
        CambiarFase(FaseControlador.Verde, acceso, turno);
    }

    private void IniciarAmarillo(MotivoFinVerde motivo)
    {
        if (!CambiarColor(_activo, ColorSemaforo.Amarillo))
        {
            return;
        }
        if (_turno == TurnoControlador.Manual)
        {
            _manual = Ninguno;
        }
        else if (_turno == TurnoControlador.Emergencia)
        {
            _emergencia = Ninguno;
        }
        CambiarFase(FaseControlador.Amarillo, _activo, _turno, motivo);
    }

    private void IniciarDespeje()
    {
        if (_turno == TurnoControlador.Corredor)
        {
            foreach (int a in AccesosCorredor)
            {
                if (_color[a] == ColorSemaforo.Amarillo)
                {
                    CambiarColor(a, ColorSemaforo.Rojo);
                }
            }
        }
        else if (!CambiarColor(_activo, ColorSemaforo.Rojo))
        {
            return;
        }
        CambiarFase(FaseControlador.Despeje, Ninguno, TurnoControlador.Normal);
    }

    // ------------------------------------------------------------------
    // Corredor Este–Oeste (Fase 6, PC-01 y PC-02)
    // ------------------------------------------------------------------

    /// <summary>Desde todo en rojo (fin del despeje o reposo): empieza el verde del corredor.</summary>
    private void IniciarCorredor()
    {
        CambiarFase(FaseControlador.Verde, Ninguno, TurnoControlador.Corredor);
        _ultimaDeteccion = _ahora;
        UnirAlCorredor();
    }

    /// <summary>
    /// Verde del corredor: Este y Oeste a la vez, pero solo los que tienen vehículos
    /// (Always-Red). Un acceso del corredor que está en rojo recibe verde apenas detecta
    /// un vehículo. Termina con amarillo y despeje:
    /// <list type="bullet">
    /// <item>enseguida, si llega una emergencia;</item>
    /// <item>después del verde mínimo, si el servidor ya no pide el corredor o si Este y
    /// Oeste pasan EXT sin detección.</item>
    /// </list>
    /// El máximo de 35 s (PC-02) lo decide el servidor, que deja de pedirlo.
    /// </summary>
    private void AtenderCorredor(long transcurrido)
    {
        if (TieneDemanda(Este) || TieneDemanda(Oeste))
        {
            _ultimaDeteccion = _ahora;
        }

        if (_emergencia != Ninguno)
        {
            IniciarAmarilloCorredor(MotivoFinVerde.Emergencia);
            return;
        }
        if (_corredorPedido)
        {
            UnirAlCorredor();
        }

        bool sinDeteccion = _ahora - _ultimaDeteccion >= _tiempos[ParametroTiempo.EXT];
        if (transcurrido >= _tiempos[ParametroTiempo.VMIN] && (!_corredorPedido || sinDeteccion))
        {
            IniciarAmarilloCorredor(!_corredorPedido ? MotivoFinVerde.Coordinacion : MotivoFinVerde.SinDemanda);
        }
    }

    /// <summary>Este u Oeste en rojo y con vehículos se suman al verde del corredor.</summary>
    private void UnirAlCorredor()
    {
        foreach (int a in AccesosCorredor)
        {
            if (_color[a] == ColorSemaforo.Rojo && TieneDemanda(a) && CambiarColor(a, ColorSemaforo.Verde))
            {
                _fila.Remove(a);
            }
        }
    }

    private void IniciarAmarilloCorredor(MotivoFinVerde motivo)
    {
        foreach (int a in AccesosCorredor)
        {
            if (_color[a] == ColorSemaforo.Verde)
            {
                CambiarColor(a, ColorSemaforo.Amarillo);
            }
        }
        CambiarFase(FaseControlador.Amarillo, Ninguno, TurnoControlador.Corredor, motivo);
    }

    /// <summary>Si el servidor dejó de confirmar la coordinación, vuelve el modo normal.</summary>
    private void VencerCoordinacion()
    {
        if ((_corredorPedido || _retenido.Any(retenido => retenido))
            && _ahora - _ultimaCoordinacion >= ConfirmacionCoordinacionMs)
        {
            _corredorPedido = false;
            Array.Clear(_retenido);
        }
    }

    /// <param name="fin">Solo al pasar a amarillo: por qué terminó el verde (F0-10).</param>
    private void CambiarFase(FaseControlador fase, int acceso, TurnoControlador turno, MotivoFinVerde? fin = null)
    {
        _fase = fase;
        _activo = acceso;
        _turno = turno;
        _inicioFase = _ahora;
        Emitir(new MensajeFase(_ahora, _fase, Activo, _turno, fin));
    }

    // ------------------------------------------------------------------
    // Comandos
    // ------------------------------------------------------------------

    private void Procesar(string comando)
    {
        char Car(int i) => i < comando.Length ? comando[i] : '\0';

        if (comando == "?")
        {
            Emitir(ObtenerEstado());
        }
        else if (comando == "K")
        {
            Emitir(new MensajeConfiguracion(_tiempos.ToDictionary(par => par.Key.ToString(), par => par.Value)));
        }
        else if (comando == "C")
        {
            ComandoCancelar(comando);
        }
        else if (Car(0) == 'M' && Car(1) == ',')
        {
            ComandoManual(comando);
        }
        else if (Car(0) == 'E' && Car(1) == ',')
        {
            ComandoEmergencia(comando);
        }
        else if (Car(0) == 'T' && Car(1) == ',')
        {
            ComandoTiempo(comando);
        }
        else if (Car(0) == 'X' && Car(1) == ',')
        {
            ComandoCoordinacion(comando);
        }
        else
        {
            Responder(comando, false, "Comando desconocido");
        }
    }

    /// <summary>Para "M,X" y "E,X": el índice del acceso, o Ninguno si el formato no es exacto.</summary>
    private static int AccesoDelComando(string comando)
    {
        if (comando.Length != 3)
        {
            return Ninguno;
        }
        int indice = "NSEO".IndexOf(comando[2]);
        return indice >= 0 ? indice : Ninguno;
    }

    private void ComandoManual(string comando)
    {
        int acceso = AccesoDelComando(comando);
        if (acceso == Ninguno)
        {
            Responder(comando, false, "Formato: M,<N|S|E|O>");
        }
        else if (_emergencia != Ninguno)
        {
            Responder(comando, false, "Hay una emergencia en curso");
        }
        else if (_corredorPedido || _turno == TurnoControlador.Corredor)
        {
            Responder(comando, false, "Corredor Este-Oeste activo");
        }
        else if (_manual != Ninguno)
        {
            Responder(comando, false, "Ya hay un turno manual en curso");
        }
        else if (_huboOrdenManual && _ahora - _ultimaOrdenManual < MinimoEntreManualesMs)
        {
            Responder(comando, false, $"Espere {MinimoEntreManualesMs / 1000} s entre ordenes manuales");
        }
        else if (_retenido[acceso])
        {
            Responder(comando, false, $"Acceso {CodigosProtocolo.Letra(Accesos[acceso])} retenido por coordinacion");
        }
        else if (ManualRequiereDemanda && !TieneDemanda(acceso))
        {
            Responder(comando, false, $"Sin vehiculos detectados en {CodigosProtocolo.Letra(Accesos[acceso])}");
        }
        else
        {
            _manual = acceso;
            _ultimaOrdenManual = _ahora;
            _huboOrdenManual = true;
            Responder(comando, true, "Turno manual aceptado");
        }
    }

    private void ComandoEmergencia(string comando)
    {
        int acceso = AccesoDelComando(comando);
        if (acceso == Ninguno)
        {
            Responder(comando, false, "Formato: E,<N|S|E|O>");
        }
        else if (_emergencia == acceso)
        {
            Responder(comando, true, "La emergencia ya estaba en curso");
        }
        else if (_emergencia != Ninguno)
        {
            Responder(comando, false, $"Ya hay una emergencia en curso en {CodigosProtocolo.Letra(Accesos[_emergencia])}");
        }
        else if (EmergenciaRequiereDemanda && !TieneDemanda(acceso))
        {
            Responder(comando, false, $"Sin vehiculos detectados en {CodigosProtocolo.Letra(Accesos[acceso])}");
        }
        else
        {
            _emergencia = acceso;
            bool manualEnVerde = _fase == FaseControlador.Verde && _turno == TurnoControlador.Manual;
            if (!manualEnVerde)
            {
                _manual = Ninguno;
            }
            Responder(comando, true, "Emergencia aceptada");
        }
    }

    private void ComandoCancelar(string comando)
    {
        if (_emergencia == Ninguno)
        {
            Responder(comando, false, "No hay emergencia en curso");
            return;
        }
        Responder(comando, true, "Emergencia cancelada");
        if (_fase == FaseControlador.Verde && _turno == TurnoControlador.Emergencia)
        {
            IniciarAmarillo(MotivoFinVerde.Emergencia);
        }
        else
        {
            _emergencia = Ninguno;
        }
    }

    private void ComandoTiempo(string comando)
    {
        const string Formato = "Formato: T,<PARAM>,<ms>";
        string resto = comando[2..];
        int coma = resto.IndexOf(',');
        if (coma <= 0 || coma == resto.Length - 1 || resto.Length - coma - 1 > 6)
        {
            Responder(comando, false, Formato);
            return;
        }
        string textoValor = resto[(coma + 1)..];
        if (!textoValor.All(char.IsAsciiDigit))
        {
            Responder(comando, false, Formato);
            return;
        }
        int valor = int.Parse(textoValor);
        string nombre = resto[..coma];

        foreach (var (parametro, limite) in ComandoControlador.Limites)
        {
            if (parametro.ToString() != nombre)
            {
                continue;
            }
            if (valor < limite.Minimo || valor > limite.Maximo)
            {
                Responder(comando, false, $"Fuera de rango: {limite.Minimo} a {limite.Maximo} ms");
            }
            else if (parametro == ParametroTiempo.VMIN && valor > _tiempos[ParametroTiempo.VMAX])
            {
                Responder(comando, false, "VMIN no puede ser mayor que VMAX");
            }
            else if (parametro == ParametroTiempo.VMAX && valor < _tiempos[ParametroTiempo.VMIN])
            {
                Responder(comando, false, "VMAX no puede ser menor que VMIN");
            }
            else
            {
                _tiempos[parametro] = valor;
                Responder(comando, true, $"{parametro} = {valor} ms");
            }
            return;
        }

        Responder(comando, false, "Parametro desconocido");
    }

    /// <summary>
    /// "X,c,r" (Fase 6): c = 1 pide el corredor Este–Oeste y c = 0 no; r son los accesos
    /// retenidos ("-" = ninguno). Cada X vale por ConfirmacionCoordinacionMs: si el
    /// servidor deja de enviarlo, el controlador vuelve solo al modo normal.
    /// </summary>
    private void ComandoCoordinacion(string comando)
    {
        const string Formato = "Formato: X,<0|1>,<-|accesos>";
        if (comando.Length < 5 || comando[2] is not ('0' or '1') || comando[3] != ',')
        {
            Responder(comando, false, Formato);
            return;
        }

        var retenidos = new bool[NumAccesos];
        string accesos = comando[4..];
        if (accesos != "-")
        {
            foreach (char letra in accesos)
            {
                int indice = "NSEO".IndexOf(letra);
                if (indice < 0 || retenidos[indice])
                {
                    Responder(comando, false, Formato);
                    return;
                }
                retenidos[indice] = true;
            }
        }

        bool corredor = comando[2] == '1';
        if (corredor && retenidos.Any(retenido => retenido))
        {
            Responder(comando, false, "El corredor no se combina con retenciones");
            return;
        }

        _corredorPedido = corredor;
        Array.Copy(retenidos, _retenido, NumAccesos);
        _ultimaCoordinacion = _ahora;
        Responder(comando, true, "Coordinacion aplicada");
    }

    /// <summary>Como el firmware, cambia comillas y barras invertidas del comando por '#'.</summary>
    private void Responder(string comando, bool ok, string texto) =>
        Emitir(new MensajeRespuesta(comando.Replace('"', '#').Replace('\\', '#'), ok, texto));

    // ------------------------------------------------------------------

    private void Emitir(MensajeControlador mensaje) => _salida.Enqueue(mensaje);

    private static int Indice(Orientacion acceso) => (int)acceso;

    private void RequerirIniciado()
    {
        if (!_iniciado)
        {
            throw new InvalidOperationException("Primero hay que llamar a Iniciar.");
        }
    }
}
