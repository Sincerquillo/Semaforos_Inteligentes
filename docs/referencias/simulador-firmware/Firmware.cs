using System.Text;

// =========================================================================
// Transliteración LITERAL de Semaforos_Inteligentes.ino (Fase 6B) a C#,
// solo para probar la lógica en la computadora. Mantener 1:1 con el .ino:
// mismos nombres, mismo orden y mismas condiciones.
// unsigned long -> uint (32 bits, se desborda igual), uint8_t -> byte,
// int8_t -> sbyte. millis() y delay() usan un reloj simulado.
// =========================================================================

enum Fase : byte { FASE_REPOSO, FASE_VERDE, FASE_AMARILLO, FASE_DESPEJE }
enum Turno : byte { TURNO_NORMAL, TURNO_MANUAL, TURNO_EMERGENCIA, TURNO_CORREDOR }
enum MotivoFin : byte { FIN_NINGUNO, FIN_SIN_DEMANDA, FIN_MAXIMO, FIN_MANUAL, FIN_EMERGENCIA, FIN_COORDINACION }

class Firmware
{
    // ---------- Hardware simulado ----------
    public uint Now;
    public bool[,] Vehiculo = new bool[4, 3];      // presencia física frente a cada sensor
    public Queue<char> Entrada = new Queue<char>();
    public List<string> Salida = new List<string>();
    readonly StringBuilder linea = new StringBuilder();
    public bool[,] Led = new bool[4, 3];
    const int LOW = 0, HIGH = 1;

    uint millis() => Now;
    void delay(uint ms) { Now += ms; }
    void P(string s) => linea.Append(s);
    void P(char c) => linea.Append(c);
    void P(uint v) => linea.Append(v);
    void P(int v) => linea.Append(v);
    void P(byte v) => linea.Append(v);   // Serial.print(uint8_t) imprime el número
    int digitalRead(int acceso, int sensor) => Vehiculo[acceso, sensor] ? LOW : HIGH;   // activo en bajo

    // ---------- 1. CONFIGURACIÓN ----------
    const bool SENSOR_ACTIVO_EN_BAJO = true;
    const bool PRUEBA_DE_LUCES = true;
    const uint PRUEBA_MS_POR_LUZ = 400;
    public bool MANUAL_REQUIERE_DEMANDA = true;
    public bool EMERGENCIA_REQUIERE_DEMANDA = false;
    const uint MINIMO_ENTRE_MANUALES_MS = 5000;
    const uint CONFIRMACION_COORDINACION_MS = 3000;
    const uint INTERVALO_SENSORES_MS = 50;
    const byte LECTURAS_ANTIRREBOTE = 3;
    const uint INTERVALO_ESTADO_MS = 1000;

    public uint tiempoVerdeMinimo = 6000;
    public uint tiempoExtension = 2000;
    public uint tiempoVerdeMaximo = 20000;
    public uint tiempoAmarillo = 3000;
    public uint tiempoDespeje = 1000;
    public uint tiempoManual = 8000;
    public uint tiempoEmergencia = 10000;

    class ParametroTiempo
    {
        public string nombre;
        public Func<uint> leer;
        public Action<uint> escribir;
        public uint minimo;
        public uint maximo;
    }

    readonly ParametroTiempo[] PARAMETROS;
    byte NUM_PARAMETROS => (byte)PARAMETROS.Length;

    public Firmware()
    {
        PARAMETROS = new[]
        {
            new ParametroTiempo { nombre = "VMIN", leer = () => tiempoVerdeMinimo, escribir = v => tiempoVerdeMinimo = v, minimo = 1000, maximo = 60000 },
            new ParametroTiempo { nombre = "VMAX", leer = () => tiempoVerdeMaximo, escribir = v => tiempoVerdeMaximo = v, minimo = 1000, maximo = 120000 },
            new ParametroTiempo { nombre = "EXT",  leer = () => tiempoExtension,   escribir = v => tiempoExtension = v,   minimo = 500,  maximo = 10000 },
            new ParametroTiempo { nombre = "AMA",  leer = () => tiempoAmarillo,    escribir = v => tiempoAmarillo = v,    minimo = 2000, maximo = 10000 },
            new ParametroTiempo { nombre = "DES",  leer = () => tiempoDespeje,     escribir = v => tiempoDespeje = v,     minimo = 500,  maximo = 10000 },
            new ParametroTiempo { nombre = "MAN",  leer = () => tiempoManual,      escribir = v => tiempoManual = v,      minimo = 1000, maximo = 60000 },
            new ParametroTiempo { nombre = "EMG",  leer = () => tiempoEmergencia,  escribir = v => tiempoEmergencia = v,  minimo = 1000, maximo = 60000 },
        };
    }

    // ---------- 2. ACCESOS, COLORES ----------
    const byte NUM_ACCESOS = 4;
    const byte NUM_COLORES = 3;
    const byte NUM_SENSORES = 3;
    static readonly char[] LETRA_ACCESO = { 'N', 'S', 'E', 'O' };
    public const byte ESTE = 2;
    public const byte OESTE = 3;
    public const byte ROJO = 0;
    public const byte AMARILLO = 1;
    public const byte VERDE = 2;
    static readonly char[] LETRA_COLOR = { 'R', 'A', 'V' };

    // ---------- 3. FASES Y TURNOS ----------
    static readonly string[] NOMBRE_FASE = { "REPOSO", "VERDE", "AMARILLO", "DESPEJE" };
    static readonly string[] NOMBRE_TURNO = { "NORMAL", "MANUAL", "EMERGENCIA", "CORREDOR" };
    static readonly string[] NOMBRE_FIN = { "-", "SIN_DEMANDA", "MAXIMO", "MANUAL", "EMERGENCIA", "COORDINACION" };
    const sbyte NINGUNO = -1;

    // ---------- 4. ESTADO ----------
    public byte[] colorActual = new byte[NUM_ACCESOS];
    public bool[,] sensorDetecta = new bool[NUM_ACCESOS, NUM_SENSORES];
    readonly byte[,] lecturasDistintas = new byte[NUM_ACCESOS, NUM_SENSORES];
    public byte[] fila = new byte[NUM_ACCESOS];
    public byte largoFila = 0;
    public Fase faseActual = Fase.FASE_DESPEJE;
    public Turno turnoActual = Turno.TURNO_NORMAL;
    public sbyte accesoActivo = NINGUNO;
    uint inicioFaseMs = 0;
    uint ultimaDeteccionMs = 0;
    public sbyte manualAcceso = NINGUNO;
    public sbyte emergenciaAcceso = NINGUNO;
    uint ultimaOrdenManualMs = 0;
    bool huboOrdenManual = false;
    public bool corredorPedido = false;
    public bool[] retenido = { false, false, false, false };
    uint ultimaCoordinacionMs = 0;
    uint ultimaLecturaSensoresMs = 0;
    uint ultimoEstadoMs = 0;
    const byte LARGO_MAXIMO_COMANDO = 24;
    readonly char[] comando = new char[LARGO_MAXIMO_COMANDO + 1];
    byte largoComando = 0;
    bool comandoDemasiadoLargo = false;
    string comandoTexto = "";   // contenido de "comando" hasta el '\0'

    // ---------- 5. ARRANQUE ----------
    public void setup()
    {
        for (byte a = 0; a < NUM_ACCESOS; a++)
            for (byte c = 0; c < NUM_COLORES; c++)
                Led[a, c] = false;

        if (PRUEBA_DE_LUCES)
        {
            pruebaDeLuces();
        }

        for (byte a = 0; a < NUM_ACCESOS; a++)
        {
            ponerColor(a, ROJO);
        }

        for (byte a = 0; a < NUM_ACCESOS; a++)
        {
            for (byte s = 0; s < NUM_SENSORES; s++)
            {
                sensorDetecta[a, s] = leerSensor(a, s);
                lecturasDistintas[a, s] = 0;
            }
        }

        while (Entrada.Count > 0)
        {
            Entrada.Dequeue();
        }

        uint ahora = millis();
        faseActual = Fase.FASE_DESPEJE;
        accesoActivo = NINGUNO;
        turnoActual = Turno.TURNO_NORMAL;
        inicioFaseMs = ahora;
        ultimaLecturaSensoresMs = ahora;
        ultimoEstadoMs = ahora;

        P("{\"tipo\":\"inicio\",\"msg\":\"Semaforo listo\"}");
        finDeMensaje();
        enviarEstado();
    }

    // ---------- 6. CICLO PRINCIPAL ----------
    public void loop()
    {
        atenderComandos();

        uint ahora = millis();

        if (ahora - ultimaLecturaSensoresMs >= INTERVALO_SENSORES_MS)
        {
            ultimaLecturaSensoresMs = ahora;
            actualizarSensores();
        }

        vencerCoordinacion();
        actualizarFila();
        actualizarControl();

        if (ahora - ultimoEstadoMs >= INTERVALO_ESTADO_MS)
        {
            ultimoEstadoMs = ahora;
            enviarEstado();
        }
    }

    // ---------- 7. LUCES ----------
    void pruebaDeLuces()
    {
        for (byte a = 0; a < NUM_ACCESOS; a++)
        {
            for (byte c = 0; c < NUM_COLORES; c++)
            {
                Led[a, c] = true;
                delay(PRUEBA_MS_POR_LUZ);
                Led[a, c] = false;
            }
        }
    }

    void ponerColor(byte acceso, byte color)
    {
        for (byte c = 0; c < NUM_COLORES; c++)
        {
            if (c != color)
            {
                Led[acceso, c] = false;
            }
        }
        Led[acceso, color] = true;
        colorActual[acceso] = color;
    }

    bool cambiarColor(byte acceso, byte color)
    {
        byte anterior = colorActual[acceso];
        if (anterior == color)
        {
            return true;
        }

        if (color == VERDE)
        {
            if (!puedeDarVerde(acceso))
            {
                return false;
            }
        }
        else if (color == AMARILLO)
        {
            if (anterior != VERDE)
            {
                return false;
            }
        }
        else if (anterior == VERDE)
        {
            return false;
        }

        ponerColor(acceso, color);
        enviarLuz(acceso, anterior, color);
        return true;
    }

    bool esDelCorredor(byte acceso)
    {
        return acceso == ESTE || acceso == OESTE;
    }

    bool puedeDarVerde(byte acceso)
    {
        if (colorActual[acceso] != ROJO)
        {
            return false;
        }
        bool enCorredor = faseActual == Fase.FASE_VERDE && turnoActual == Turno.TURNO_CORREDOR && esDelCorredor(acceso);
        for (byte a = 0; a < NUM_ACCESOS; a++)
        {
            if (a == acceso || colorActual[a] == ROJO)
            {
                continue;
            }
            bool socioEnVerde = enCorredor && esDelCorredor(a) && colorActual[a] == VERDE;
            if (!socioEnVerde)
            {
                return false;
            }
        }
        return true;
    }

    // ---------- 8. SENSORES ----------
    bool leerSensor(byte acceso, byte sensor)
    {
        int nivel = digitalRead(acceso, sensor);
        if (SENSOR_ACTIVO_EN_BAJO)
        {
            return nivel == LOW;
        }
        return nivel == HIGH;
    }

    void actualizarSensores()
    {
        for (byte a = 0; a < NUM_ACCESOS; a++)
        {
            for (byte s = 0; s < NUM_SENSORES; s++)
            {
                bool lectura = leerSensor(a, s);
                if (lectura == sensorDetecta[a, s])
                {
                    lecturasDistintas[a, s] = 0;
                }
                else
                {
                    lecturasDistintas[a, s]++;
                    if (lecturasDistintas[a, s] >= LECTURAS_ANTIRREBOTE)
                    {
                        sensorDetecta[a, s] = lectura;
                        lecturasDistintas[a, s] = 0;
                        enviarCambioSensor(a, s);
                    }
                }
            }
        }
    }

    byte ocupacion(byte acceso)
    {
        byte total = 0;
        for (byte s = 0; s < NUM_SENSORES; s++)
        {
            if (sensorDetecta[acceso, s])
            {
                total++;
            }
        }
        return total;
    }

    public bool tieneDemanda(byte acceso)
    {
        return ocupacion(acceso) > 0;
    }

    // ---------- 9. FILA ----------
    bool estaEnFila(byte acceso)
    {
        for (byte i = 0; i < largoFila; i++)
        {
            if (fila[i] == acceso)
            {
                return true;
            }
        }
        return false;
    }

    void agregarAFila(byte acceso)
    {
        if (!estaEnFila(acceso) && largoFila < NUM_ACCESOS)
        {
            fila[largoFila] = acceso;
            largoFila++;
        }
    }

    void quitarDeFila(byte acceso)
    {
        for (byte i = 0; i < largoFila; i++)
        {
            if (fila[i] == acceso)
            {
                for (byte j = i; j + 1 < largoFila; j++)
                {
                    fila[j] = fila[j + 1];
                }
                largoFila--;
                return;
            }
        }
    }

    void actualizarFila()
    {
        for (byte a = 0; a < NUM_ACCESOS; a++)
        {
            bool tieneElVerde = (faseActual == Fase.FASE_VERDE &&
                                 (accesoActivo == a || (turnoActual == Turno.TURNO_CORREDOR && colorActual[a] == VERDE)));
            if (!tieneDemanda(a))
            {
                quitarDeFila(a);
            }
            else if (!tieneElVerde)
            {
                agregarAFila(a);
            }
        }
    }

    // ---------- 10. LÓGICA DE CONTROL ----------
    void actualizarControl()
    {
        uint ahora = millis();
        uint transcurrido = ahora - inicioFaseMs;

        switch (faseActual)
        {
            case Fase.FASE_VERDE:
                if (turnoActual == Turno.TURNO_CORREDOR)
                {
                    atenderCorredor(ahora, transcurrido);
                }
                else
                {
                    atenderVerde(ahora, transcurrido);
                }
                break;
            case Fase.FASE_AMARILLO:
                if (transcurrido >= tiempoAmarillo)
                {
                    iniciarDespeje();
                }
                break;
            case Fase.FASE_DESPEJE:
                if (transcurrido >= tiempoDespeje)
                {
                    elegirSiguiente();
                }
                break;
            case Fase.FASE_REPOSO:
                elegirSiguiente();
                break;
        }
    }

    void atenderVerde(uint ahora, uint transcurrido)
    {
        if (tieneDemanda((byte)accesoActivo))
        {
            ultimaDeteccionMs = ahora;
        }

        if (emergenciaAcceso == accesoActivo && turnoActual != Turno.TURNO_EMERGENCIA)
        {
            if (turnoActual == Turno.TURNO_MANUAL)
            {
                manualAcceso = NINGUNO;
            }
            cambiarFase(Fase.FASE_VERDE, accesoActivo, Turno.TURNO_EMERGENCIA, MotivoFin.FIN_NINGUNO);
            return;
        }
        if (manualAcceso == accesoActivo && turnoActual == Turno.TURNO_NORMAL)
        {
            cambiarFase(Fase.FASE_VERDE, accesoActivo, Turno.TURNO_MANUAL, MotivoFin.FIN_NINGUNO);
            return;
        }
        if (corredorPedido && turnoActual == Turno.TURNO_NORMAL && esDelCorredor((byte)accesoActivo) &&
            emergenciaAcceso == NINGUNO)
        {
            cambiarFase(Fase.FASE_VERDE, NINGUNO, Turno.TURNO_CORREDOR, MotivoFin.FIN_NINGUNO);
            ultimaDeteccionMs = ahora;
            unirAlCorredor();
            return;
        }

        MotivoFin motivo = motivoParaTerminar(ahora, transcurrido);
        if (motivo != MotivoFin.FIN_NINGUNO)
        {
            iniciarAmarillo(motivo);
        }
    }

    MotivoFin motivoParaTerminar(uint ahora, uint transcurrido)
    {
        if (emergenciaAcceso != NINGUNO && emergenciaAcceso != accesoActivo)
        {
            return MotivoFin.FIN_EMERGENCIA;
        }

        if (turnoActual == Turno.TURNO_EMERGENCIA)
        {
            return transcurrido >= tiempoEmergencia ? MotivoFin.FIN_EMERGENCIA : MotivoFin.FIN_NINGUNO;
        }
        if (turnoActual == Turno.TURNO_MANUAL)
        {
            return transcurrido >= tiempoManual ? MotivoFin.FIN_MANUAL : MotivoFin.FIN_NINGUNO;
        }

        if (manualAcceso != NINGUNO)
        {
            return transcurrido >= tiempoVerdeMinimo ? MotivoFin.FIN_MANUAL : MotivoFin.FIN_NINGUNO;
        }
        if (corredorPedido && turnoActual == Turno.TURNO_NORMAL && (tieneDemanda(ESTE) || tieneDemanda(OESTE)))
        {
            return transcurrido >= tiempoVerdeMinimo ? MotivoFin.FIN_COORDINACION : MotivoFin.FIN_NINGUNO;
        }
        if (transcurrido >= tiempoVerdeMaximo)
        {
            return MotivoFin.FIN_MAXIMO;
        }
        if (transcurrido >= tiempoVerdeMinimo && (ahora - ultimaDeteccionMs) >= tiempoExtension)
        {
            return MotivoFin.FIN_SIN_DEMANDA;
        }
        return MotivoFin.FIN_NINGUNO;
    }

    void elegirSiguiente()
    {
        if (emergenciaAcceso != NINGUNO)
        {
            if (EMERGENCIA_REQUIERE_DEMANDA && !tieneDemanda((byte)emergenciaAcceso))
            {
                emergenciaAcceso = NINGUNO;
            }
            else
            {
                iniciarVerde((byte)emergenciaAcceso, Turno.TURNO_EMERGENCIA);
                return;
            }
        }

        if (corredorPedido && (tieneDemanda(ESTE) || tieneDemanda(OESTE)))
        {
            iniciarCorredor();
            return;
        }

        if (manualAcceso != NINGUNO)
        {
            if (MANUAL_REQUIERE_DEMANDA && !tieneDemanda((byte)manualAcceso))
            {
                manualAcceso = NINGUNO;
            }
            else
            {
                iniciarVerde((byte)manualAcceso, Turno.TURNO_MANUAL);
                return;
            }
        }

        for (byte i = 0; i < largoFila; i++)
        {
            if (!retenido[fila[i]])
            {
                iniciarVerde(fila[i], Turno.TURNO_NORMAL);
                return;
            }
        }

        if (faseActual != Fase.FASE_REPOSO)
        {
            cambiarFase(Fase.FASE_REPOSO, NINGUNO, Turno.TURNO_NORMAL, MotivoFin.FIN_NINGUNO);
        }
    }

    void iniciarVerde(byte acceso, Turno turno)
    {
        if (turno == Turno.TURNO_NORMAL && !tieneDemanda(acceso))
        {
            return;
        }
        if (!cambiarColor(acceso, VERDE))
        {
            return;
        }
        quitarDeFila(acceso);
        ultimaDeteccionMs = millis();
        cambiarFase(Fase.FASE_VERDE, (sbyte)acceso, turno, MotivoFin.FIN_NINGUNO);
    }

    void iniciarAmarillo(MotivoFin motivo)
    {
        if (!cambiarColor((byte)accesoActivo, AMARILLO))
        {
            return;
        }
        if (turnoActual == Turno.TURNO_MANUAL)
        {
            manualAcceso = NINGUNO;
        }
        else if (turnoActual == Turno.TURNO_EMERGENCIA)
        {
            emergenciaAcceso = NINGUNO;
        }
        cambiarFase(Fase.FASE_AMARILLO, accesoActivo, turnoActual, motivo);
    }

    void iniciarDespeje()
    {
        if (turnoActual == Turno.TURNO_CORREDOR)
        {
            for (byte a = ESTE; a <= OESTE; a++)
            {
                if (colorActual[a] == AMARILLO)
                {
                    cambiarColor(a, ROJO);
                }
            }
        }
        else if (!cambiarColor((byte)accesoActivo, ROJO))
        {
            return;
        }
        cambiarFase(Fase.FASE_DESPEJE, NINGUNO, Turno.TURNO_NORMAL, MotivoFin.FIN_NINGUNO);
    }

    void cambiarFase(Fase fase, sbyte acceso, Turno turno, MotivoFin fin)
    {
        faseActual = fase;
        accesoActivo = acceso;
        turnoActual = turno;
        inicioFaseMs = millis();
        enviarFase(fin);
    }

    // ---------- 10b. CORREDOR Y RETENCIONES (Fase 6) ----------
    void iniciarCorredor()
    {
        cambiarFase(Fase.FASE_VERDE, NINGUNO, Turno.TURNO_CORREDOR, MotivoFin.FIN_NINGUNO);
        ultimaDeteccionMs = millis();
        unirAlCorredor();
    }

    void atenderCorredor(uint ahora, uint transcurrido)
    {
        if (tieneDemanda(ESTE) || tieneDemanda(OESTE))
        {
            ultimaDeteccionMs = ahora;
        }

        if (emergenciaAcceso != NINGUNO)
        {
            iniciarAmarilloCorredor(MotivoFin.FIN_EMERGENCIA);
            return;
        }
        if (corredorPedido)
        {
            unirAlCorredor();
        }

        bool sinDeteccion = (ahora - ultimaDeteccionMs) >= tiempoExtension;
        if (transcurrido >= tiempoVerdeMinimo && (!corredorPedido || sinDeteccion))
        {
            iniciarAmarilloCorredor(!corredorPedido ? MotivoFin.FIN_COORDINACION : MotivoFin.FIN_SIN_DEMANDA);
        }
    }

    void unirAlCorredor()
    {
        for (byte a = ESTE; a <= OESTE; a++)
        {
            if (colorActual[a] == ROJO && tieneDemanda(a) && cambiarColor(a, VERDE))
            {
                quitarDeFila(a);
            }
        }
    }

    void iniciarAmarilloCorredor(MotivoFin motivo)
    {
        for (byte a = ESTE; a <= OESTE; a++)
        {
            if (colorActual[a] == VERDE)
            {
                cambiarColor(a, AMARILLO);
            }
        }
        cambiarFase(Fase.FASE_AMARILLO, NINGUNO, Turno.TURNO_CORREDOR, motivo);
    }

    void vencerCoordinacion()
    {
        bool hayRetenidos = false;
        for (byte a = 0; a < NUM_ACCESOS; a++)
        {
            if (retenido[a])
            {
                hayRetenidos = true;
            }
        }
        if ((corredorPedido || hayRetenidos) &&
            millis() - ultimaCoordinacionMs >= CONFIRMACION_COORDINACION_MS)
        {
            corredorPedido = false;
            for (byte a = 0; a < NUM_ACCESOS; a++)
            {
                retenido[a] = false;
            }
        }
    }

    // ---------- 11. COMANDOS ----------
    void atenderComandos()
    {
        while (Entrada.Count > 0)
        {
            char c = Entrada.Dequeue();

            if (c == '\n')
            {
                comando[largoComando] = '\0';
                comandoTexto = new string(comando, 0, largoComando);
                if (comandoDemasiadoLargo)
                {
                    enviarRespuesta(comandoTexto, false, "Comando demasiado largo");
                }
                else if (largoComando > 0)
                {
                    procesarComando();
                }
                largoComando = 0;
                comandoDemasiadoLargo = false;
            }
            else if (c == '\r' || c == ' ' || c == '\t')
            {
            }
            else if (largoComando < LARGO_MAXIMO_COMANDO)
            {
                if (c < 32 || c > 126)
                {
                    c = '#';
                }
                comando[largoComando++] = char.ToUpperInvariant(c);
            }
            else
            {
                comandoDemasiadoLargo = true;
            }
        }
    }

    char Car(int i) => i < comandoTexto.Length ? comandoTexto[i] : '\0';

    void procesarComando()
    {
        if (comandoTexto == "?")
        {
            enviarEstado();
        }
        else if (comandoTexto == "K")
        {
            enviarConfiguracion();
        }
        else if (comandoTexto == "C")
        {
            comandoCancelar();
        }
        else if (Car(0) == 'M' && Car(1) == ',')
        {
            comandoManual();
        }
        else if (Car(0) == 'E' && Car(1) == ',')
        {
            comandoEmergencia();
        }
        else if (Car(0) == 'T' && Car(1) == ',')
        {
            comandoTiempo();
        }
        else if (Car(0) == 'X' && Car(1) == ',')
        {
            comandoCoordinacion();
        }
        else
        {
            enviarRespuesta(comandoTexto, false, "Comando desconocido");
        }
    }

    sbyte accesoDelComando()
    {
        if (comandoTexto.Length != 3)
        {
            return NINGUNO;
        }
        for (byte a = 0; a < NUM_ACCESOS; a++)
        {
            if (comandoTexto[2] == LETRA_ACCESO[a])
            {
                return (sbyte)a;
            }
        }
        return NINGUNO;
    }

    void comandoManual()
    {
        sbyte acceso = accesoDelComando();
        uint ahora = millis();

        if (acceso == NINGUNO)
        {
            enviarRespuesta(comandoTexto, false, "Formato: M,<N|S|E|O>");
        }
        else if (emergenciaAcceso != NINGUNO)
        {
            enviarRespuesta(comandoTexto, false, "Hay una emergencia en curso");
        }
        else if (corredorPedido || turnoActual == Turno.TURNO_CORREDOR)
        {
            enviarRespuesta(comandoTexto, false, "Corredor Este-Oeste activo");
        }
        else if (manualAcceso != NINGUNO)
        {
            enviarRespuesta(comandoTexto, false, "Ya hay un turno manual en curso");
        }
        else if (huboOrdenManual && ahora - ultimaOrdenManualMs < MINIMO_ENTRE_MANUALES_MS)
        {
            enviarRespuesta(comandoTexto, false, $"Espere {MINIMO_ENTRE_MANUALES_MS / 1000} s entre ordenes manuales");
        }
        else if (retenido[acceso])
        {
            enviarRespuesta(comandoTexto, false, $"Acceso {LETRA_ACCESO[acceso]} retenido por coordinacion");
        }
        else if (MANUAL_REQUIERE_DEMANDA && !tieneDemanda((byte)acceso))
        {
            enviarRespuesta(comandoTexto, false, $"Sin vehiculos detectados en {LETRA_ACCESO[acceso]}");
        }
        else
        {
            manualAcceso = acceso;
            ultimaOrdenManualMs = ahora;
            huboOrdenManual = true;
            enviarRespuesta(comandoTexto, true, "Turno manual aceptado");
        }
    }

    void comandoEmergencia()
    {
        sbyte acceso = accesoDelComando();

        if (acceso == NINGUNO)
        {
            enviarRespuesta(comandoTexto, false, "Formato: E,<N|S|E|O>");
        }
        else if (emergenciaAcceso == acceso)
        {
            enviarRespuesta(comandoTexto, true, "La emergencia ya estaba en curso");
        }
        else if (emergenciaAcceso != NINGUNO)
        {
            enviarRespuesta(comandoTexto, false, $"Ya hay una emergencia en curso en {LETRA_ACCESO[emergenciaAcceso]}");
        }
        else if (EMERGENCIA_REQUIERE_DEMANDA && !tieneDemanda((byte)acceso))
        {
            enviarRespuesta(comandoTexto, false, $"Sin vehiculos detectados en {LETRA_ACCESO[acceso]}");
        }
        else
        {
            emergenciaAcceso = acceso;
            bool manualEnVerde = (faseActual == Fase.FASE_VERDE && turnoActual == Turno.TURNO_MANUAL);
            if (!manualEnVerde)
            {
                manualAcceso = NINGUNO;
            }
            enviarRespuesta(comandoTexto, true, "Emergencia aceptada");
        }
    }

    void comandoCancelar()
    {
        if (emergenciaAcceso == NINGUNO)
        {
            enviarRespuesta(comandoTexto, false, "No hay emergencia en curso");
            return;
        }
        enviarRespuesta(comandoTexto, true, "Emergencia cancelada");
        if (faseActual == Fase.FASE_VERDE && turnoActual == Turno.TURNO_EMERGENCIA)
        {
            iniciarAmarillo(MotivoFin.FIN_EMERGENCIA);
        }
        else
        {
            emergenciaAcceso = NINGUNO;
        }
    }

    void comandoTiempo()
    {
        string nombre = comandoTexto.Substring(2);
        int coma = nombre.IndexOf(',');
        if (coma < 0 || coma == 0 || coma == nombre.Length - 1 || nombre.Length - coma - 1 > 6)
        {
            enviarRespuesta(comandoTexto, false, "Formato: T,<PARAM>,<ms>");
            return;
        }
        string textoValor = nombre.Substring(coma + 1);
        foreach (char ch in textoValor)
        {
            if (!(ch >= '0' && ch <= '9'))
            {
                enviarRespuesta(comandoTexto, false, "Formato: T,<PARAM>,<ms>");
                return;
            }
        }
        uint valor = uint.Parse(textoValor);
        int largoNombre = coma;

        for (byte i = 0; i < NUM_PARAMETROS; i++)
        {
            ParametroTiempo parametro = PARAMETROS[i];
            if (parametro.nombre.Length != largoNombre ||
                string.CompareOrdinal(nombre, 0, parametro.nombre, 0, largoNombre) != 0)
            {
                continue;
            }

            if (valor < parametro.minimo || valor > parametro.maximo)
            {
                enviarRespuesta(comandoTexto, false, $"Fuera de rango: {parametro.minimo} a {parametro.maximo} ms");
            }
            else if (parametro.nombre == "VMIN" && valor > tiempoVerdeMaximo)
            {
                enviarRespuesta(comandoTexto, false, "VMIN no puede ser mayor que VMAX");
            }
            else if (parametro.nombre == "VMAX" && valor < tiempoVerdeMinimo)
            {
                enviarRespuesta(comandoTexto, false, "VMAX no puede ser menor que VMIN");
            }
            else
            {
                parametro.escribir(valor);
                enviarRespuesta(comandoTexto, true, $"{parametro.nombre} = {valor} ms");
            }
            return;
        }

        enviarRespuesta(comandoTexto, false, "Parametro desconocido");
    }

    void comandoCoordinacion()
    {
        string formato = "Formato: X,<0|1>,<-|accesos>";
        if (comandoTexto.Length < 5 || (Car(2) != '0' && Car(2) != '1') || Car(3) != ',')
        {
            enviarRespuesta(comandoTexto, false, formato);
            return;
        }

        bool[] retenidos = { false, false, false, false };
        string accesos = comandoTexto.Substring(4);
        if (accesos != "-")
        {
            foreach (char p in accesos)
            {
                sbyte indice = NINGUNO;
                for (byte a = 0; a < NUM_ACCESOS; a++)
                {
                    if (p == LETRA_ACCESO[a])
                    {
                        indice = (sbyte)a;
                    }
                }
                if (indice == NINGUNO || retenidos[indice])
                {
                    enviarRespuesta(comandoTexto, false, formato);
                    return;
                }
                retenidos[indice] = true;
            }
        }

        bool corredor = Car(2) == '1';
        bool hayRetenidos = false;
        for (byte a = 0; a < NUM_ACCESOS; a++)
        {
            if (retenidos[a])
            {
                hayRetenidos = true;
            }
        }
        if (corredor && hayRetenidos)
        {
            enviarRespuesta(comandoTexto, false, "El corredor no se combina con retenciones");
            return;
        }

        corredorPedido = corredor;
        for (byte a = 0; a < NUM_ACCESOS; a++)
        {
            retenido[a] = retenidos[a];
        }
        ultimaCoordinacionMs = millis();
        enviarRespuesta(comandoTexto, true, "Coordinacion aplicada");
    }

    // ---------- 12. MENSAJES ----------
    void finDeMensaje()
    {
        Salida.Add(linea.ToString());
        linea.Clear();
    }

    void escribirAcceso(sbyte acceso)
    {
        if (acceso == NINGUNO)
        {
            P('-');
        }
        else
        {
            P(LETRA_ACCESO[acceso]);
        }
    }

    void enviarEstado()
    {
        uint ahora = millis();
        P("{\"tipo\":\"estado\",\"ms\":");
        P(ahora);
        P(",\"fase\":\"");
        P(NOMBRE_FASE[(int)faseActual]);
        P("\",\"activo\":\"");
        escribirAcceso(accesoActivo);
        P("\",\"turno\":\"");
        P(NOMBRE_TURNO[(int)turnoActual]);
        P("\",\"t\":");
        P(ahora - inicioFaseMs);

        P(",\"luces\":\"");
        for (byte a = 0; a < NUM_ACCESOS; a++)
        {
            P(LETRA_COLOR[colorActual[a]]);
        }

        P("\",\"sensores\":[");
        for (byte a = 0; a < NUM_ACCESOS; a++)
        {
            if (a > 0)
            {
                P(',');
            }
            P('"');
            for (byte s = 0; s < NUM_SENSORES; s++)
            {
                P(sensorDetecta[a, s] ? '1' : '0');
            }
            P('"');
        }

        P("],\"ocup\":[");
        for (byte a = 0; a < NUM_ACCESOS; a++)
        {
            if (a > 0)
            {
                P(',');
            }
            P(ocupacion(a));
        }

        P("],\"fila\":\"");
        for (byte i = 0; i < largoFila; i++)
        {
            P(LETRA_ACCESO[fila[i]]);
        }
        P("\",\"emerg\":\"");
        escribirAcceso(emergenciaAcceso);
        P("\",\"manual\":\"");
        escribirAcceso(manualAcceso);
        P("\",\"corr\":");
        P(corredorPedido ? 1 : 0);
        P(",\"ret\":\"");
        for (byte a = 0; a < NUM_ACCESOS; a++)
        {
            if (retenido[a])
            {
                P(LETRA_ACCESO[a]);
            }
        }
        P("\"}");
        finDeMensaje();
    }

    void enviarFase(MotivoFin fin)
    {
        P("{\"tipo\":\"fase\",\"ms\":");
        P(millis());
        P(",\"fase\":\"");
        P(NOMBRE_FASE[(int)faseActual]);
        P("\",\"activo\":\"");
        escribirAcceso(accesoActivo);
        P("\",\"turno\":\"");
        P(NOMBRE_TURNO[(int)turnoActual]);
        P('"');
        if (fin != MotivoFin.FIN_NINGUNO)
        {
            P(",\"fin\":\"");
            P(NOMBRE_FIN[(int)fin]);
            P('"');
        }
        P('}');
        finDeMensaje();
    }

    void enviarLuz(byte acceso, byte colorAnterior, byte colorNuevo)
    {
        P("{\"tipo\":\"luz\",\"ms\":");
        P(millis());
        P(",\"acceso\":\"");
        P(LETRA_ACCESO[acceso]);
        P("\",\"de\":\"");
        P(LETRA_COLOR[colorAnterior]);
        P("\",\"a\":\"");
        P(LETRA_COLOR[colorNuevo]);
        P("\"}");
        finDeMensaje();
    }

    void enviarCambioSensor(byte acceso, byte sensor)
    {
        P("{\"tipo\":\"sensor\",\"ms\":");
        P(millis());
        P(",\"acceso\":\"");
        P(LETRA_ACCESO[acceso]);
        P("\",\"sensor\":");
        P(sensor + 1);
        P(",\"valor\":");
        P(sensorDetecta[acceso, sensor] ? 1 : 0);
        P('}');
        finDeMensaje();
    }

    void enviarConfiguracion()
    {
        P("{\"tipo\":\"config\"");
        for (byte i = 0; i < NUM_PARAMETROS; i++)
        {
            P(",\"");
            P(PARAMETROS[i].nombre);
            P("\":");
            P(PARAMETROS[i].leer());
        }
        P('}');
        finDeMensaje();
    }

    void enviarRespuesta(string cmd, bool ok, string mensaje)
    {
        P("{\"tipo\":\"resp\",\"cmd\":\"");
        foreach (char ch in cmd)
        {
            char c = ch;
            if (c == '"' || c == '\\')
            {
                c = '#';
            }
            P(c);
        }
        P("\",\"ok\":");
        if (ok)
        {
            P("true");
        }
        else
        {
            P("false");
        }
        P(",\"msg\":\"");
        P(mensaje);
        P("\"}");
        finDeMensaje();
    }
}
