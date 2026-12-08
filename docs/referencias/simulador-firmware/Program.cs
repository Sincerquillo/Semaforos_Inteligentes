using System.Text.Json;

// Escenarios de prueba de la lógica del firmware (paso 1B y Fase 6B).
// Tiempos: la prueba de luces dura 12 x 400 ms, así que el arranque termina en
// ms = 4800, el despeje inicial termina en 5800 y los sensores se leen en
// 4850, 4900, ... (múltiplos de 50 a partir de 4800). El estado automático
// sale en 5800, 6800, 7800, ... (cada 1000 ms a partir de 4800).

var escenarios = new List<Func<Sim>>
{
    Escenarios.P01_SinVehiculos,
    Escenarios.P02_DemandaIndividual,
    Escenarios.Extension_HastaDosSegundosSinDeteccion,
    Escenarios.P03_SimultaneasDesempate,
    Escenarios.P03_CuatroAccesosDesempate,
    Escenarios.Fila_OrdenDeLlegada,
    Escenarios.P05_ExtensionHastaMaximo,
    Escenarios.FinPorFaltaDeDeteccion_ConOtroEsperando,
    Escenarios.Manual_OtroAcceso,
    Escenarios.Manual_MismoAccesoEnVerde,
    Escenarios.Manual_Rechazos,
    Escenarios.Manual_CincoSegundosYDescarteSinDemanda,
    Escenarios.Emergencia_OtroAcceso,
    Escenarios.Emergencia_CancelarEnVerde,
    Escenarios.Emergencia_CancelarPendiente,
    Escenarios.Emergencia_MismoAccesoYDuplicados,
    Escenarios.Emergencia_DescartaManualPendiente,
    Escenarios.Emergencia_CortaManualEnVerde,
    Escenarios.Tiempos_ComandoT,
    Escenarios.Comandos_Robustez,
    // Fase 6B: coordinación A–B (comando X) y motivo del fin del verde.
    Escenarios.Corredor_CortaVerdeNorteYVence,
    Escenarios.Corredor_SoloConVehiculosYFinSinDeteccion,
    Escenarios.Corredor_EmergenciaLoCorta,
    Escenarios.Corredor_VerdeDeEsteSeConvierte,
    Escenarios.Retencion_NoRecibeVerdeYConservaLugar,
    Escenarios.Coordinacion_FormatoRechazosYVencimiento,
};

int fallidos = 0;
foreach (var crear in escenarios)
{
    Sim s = crear();
    if (s.Fallas.Count == 0)
    {
        Console.WriteLine($"OK     {s.Nombre}");
    }
    else
    {
        fallidos++;
        Console.WriteLine($"FALLA  {s.Nombre}");
        foreach (string f in s.Fallas.Take(12))
        {
            Console.WriteLine($"         - {f}");
        }
    }
}
Console.WriteLine(fallidos == 0 ? $"\nLos {escenarios.Count} escenarios pasaron." : $"\n{fallidos} de {escenarios.Count} escenarios fallaron.");
return fallidos == 0 ? 0 : 1;

// =========================================================================
// Simulador: corre loop() milisegundo a milisegundo y revisa en cada paso
// las reglas de seguridad, sin importar el escenario.
// =========================================================================
class Sim
{
    public readonly Firmware F = new Firmware();
    public readonly List<string> Fallas = new List<string>();
    public readonly string Nombre;
    int procesadas = 0;
    uint ultimoRojo;                       // fin del último amarillo (o del arranque)
    readonly uint[] inicioAmarillo = new uint[4];
    string coordinacion;                   // comando X que se repite cada segundo, como hace el servidor
    static readonly string[] MotivosFin = { "SIN_DEMANDA", "MAXIMO", "MANUAL", "EMERGENCIA", "COORDINACION" };

    public Sim(string nombre, Action<Sim> antesDelArranque = null)
    {
        Nombre = nombre;
        antesDelArranque?.Invoke(this);
        F.setup();
        ultimoRojo = F.Now;
        Revisar();
    }

    public static int Idx(char letra) => "NSEO".IndexOf(letra);

    public void Hasta(uint ms)
    {
        while (F.Now < ms)
        {
            F.Now++;
            F.loop();
            Revisar();
            if (coordinacion != null && F.Now % 1000 == 0)
            {
                Enviar(coordinacion);
            }
        }
    }

    // Como el servidor en la Fase 6: envía el comando X ahora y lo repite cada
    // segundo (en los ms múltiplos de 1000). null = deja de enviarlo.
    public void Coordinar(string comandoX)
    {
        coordinacion = comandoX;
        if (comandoX != null)
        {
            Enviar(comandoX);
        }
    }

    public void Enviar(string texto)
    {
        foreach (char c in texto)
        {
            F.Entrada.Enqueue(c);
        }
        F.Entrada.Enqueue('\n');
    }

    public void Vehiculo(char acceso, int sensor, bool presente) => F.Vehiculo[Idx(acceso), sensor - 1] = presente;

    public void Falla(string texto)
    {
        if (Fallas.Count < 50)
        {
            Fallas.Add(texto);
        }
    }

    public void Esperar(bool condicion, string descripcion)
    {
        if (!condicion)
        {
            Falla(descripcion);
        }
    }

    IEnumerable<JsonElement> Mensajes(string tipo) =>
        F.Salida.Select(l => JsonDocument.Parse(l).RootElement)
                .Where(e => e.GetProperty("tipo").GetString() == tipo);

    public List<(uint, string, string)> Verdes() =>
        Mensajes("fase").Where(e => e.GetProperty("fase").GetString() == "VERDE")
                        .Select(e => (e.GetProperty("ms").GetUInt32(), e.GetProperty("activo").GetString(), e.GetProperty("turno").GetString()))
                        .ToList();

    public List<(uint, string, string)> Fases(string fase) =>
        Mensajes("fase").Where(e => e.GetProperty("fase").GetString() == fase)
                        .Select(e => (e.GetProperty("ms").GetUInt32(), e.GetProperty("activo").GetString(), e.GetProperty("turno").GetString()))
                        .ToList();

    // Amarillos con el motivo del fin del verde: (ms, activo, turno, fin).
    public List<(uint, string, string, string)> Amarillos() =>
        Mensajes("fase").Where(e => e.GetProperty("fase").GetString() == "AMARILLO")
                        .Select(e => (e.GetProperty("ms").GetUInt32(), e.GetProperty("activo").GetString(), e.GetProperty("turno").GetString(),
                                      e.TryGetProperty("fin", out JsonElement fin) ? fin.GetString() : null))
                        .ToList();

    public void EsperarAmarillo(uint ms, string activo, string turno, string fin)
    {
        Esperar(Amarillos().Contains((ms, activo, turno, fin)),
                $"no hubo amarillo ({ms}, {activo}, {turno}, fin {fin}); hubo: {string.Join(" | ", Amarillos())}");
    }

    public List<(uint, string, string)> Luces() =>
        Mensajes("luz").Select(e => (e.GetProperty("ms").GetUInt32(), e.GetProperty("acceso").GetString(),
                                     e.GetProperty("de").GetString() + e.GetProperty("a").GetString()))
                       .ToList();

    public List<(string, bool, string)> Respuestas() =>
        Mensajes("resp").Select(e => (e.GetProperty("cmd").GetString(), e.GetProperty("ok").GetBoolean(), e.GetProperty("msg").GetString()))
                        .ToList();

    public JsonElement? EstadoEn(uint ms)
    {
        foreach (JsonElement e in Mensajes("estado"))
        {
            if (e.GetProperty("ms").GetUInt32() == ms)
            {
                return e;
            }
        }
        return null;
    }

    public void EsperarVerdes(params (uint, string, string)[] esperados)
    {
        var reales = Verdes();
        for (int i = 0; i < esperados.Length; i++)
        {
            if (i >= reales.Count)
            {
                Falla($"falta el verde #{i + 1}: se esperaba {esperados[i]}");
            }
            else if (reales[i] != esperados[i])
            {
                Falla($"verde #{i + 1}: se esperaba {esperados[i]} y fue {reales[i]}");
            }
        }
    }

    public void EsperarLuz(uint ms, string acceso, string paso)
    {
        Esperar(Luces().Contains((ms, acceso, paso)), $"no hubo luz {acceso} {paso} en ms {ms}");
    }

    public void EsperarRespuestas(params (string, bool, string)[] esperadas) => CompararRespuestas(Respuestas(), esperadas);

    // Igual, pero sin las confirmaciones aceptadas del comando X (se repiten cada segundo).
    public void EsperarRespuestasSinConfirmaciones(params (string, bool, string)[] esperadas) =>
        CompararRespuestas(Respuestas().Where(r => !(r.Item1.StartsWith("X,") && r.Item2)).ToList(), esperadas);

    void CompararRespuestas(List<(string, bool, string)> reales, (string, bool, string)[] esperadas)
    {
        Esperar(reales.Count == esperadas.Length, $"se esperaban {esperadas.Length} respuestas y hubo {reales.Count}: {string.Join(" | ", reales)}");
        for (int i = 0; i < Math.Min(reales.Count, esperadas.Length); i++)
        {
            Esperar(reales[i] == esperadas[i], $"respuesta #{i + 1}: se esperaba {esperadas[i]} y fue {reales[i]}");
        }
    }

    public void EsperarEstado(uint ms, string campo, string valor)
    {
        JsonElement? e = EstadoEn(ms);
        if (e == null)
        {
            Falla($"no hubo estado en ms {ms}");
            return;
        }
        string real = e.Value.GetProperty(campo).ToString();
        Esperar(real == valor, $"estado en ms {ms}: {campo} = '{real}', se esperaba '{valor}'");
    }

    // Reglas que deben cumplirse SIEMPRE, en cada milisegundo.
    void Revisar()
    {
        int verdes = 0;
        for (int a = 0; a < 4; a++)
        {
            int encendidas = 0;
            for (int c = 0; c < 3; c++)
            {
                if (F.Led[a, c]) encendidas++;
            }
            if (encendidas != 1)
            {
                Falla($"ms {F.Now}: el semaforo {"NSEO"[a]} tiene {encendidas} luces encendidas");
            }
            else if (!F.Led[a, F.colorActual[a]])
            {
                Falla($"ms {F.Now}: la luz encendida de {"NSEO"[a]} no coincide con colorActual");
            }
            if (F.colorActual[a] == Firmware.VERDE) verdes++;
        }
        // Dos verdes a la vez: solo Este y Oeste, en el verde del corredor (Fase 6, PC-01).
        bool corredorEnVerde = F.faseActual == Fase.FASE_VERDE && F.turnoActual == Turno.TURNO_CORREDOR;
        bool norteYSurEnRojo = F.colorActual[0] == Firmware.ROJO && F.colorActual[1] == Firmware.ROJO;
        if (verdes > 1 && !(corredorEnVerde && norteYSurEnRojo))
        {
            Falla($"ms {F.Now}: DOS VERDES A LA VEZ");
        }
        if (verdes >= 1 && F.colorActual.Any(c => c == Firmware.AMARILLO))
        {
            Falla($"ms {F.Now}: verde y amarillo a la vez");
        }

        while (procesadas < F.Salida.Count)
        {
            string linea = F.Salida[procesadas++];
            JsonElement r;
            try
            {
                r = JsonDocument.Parse(linea).RootElement;
            }
            catch (JsonException)
            {
                Falla($"ms {F.Now}: JSON invalido: {linea}");
                continue;
            }

            string tipo = r.GetProperty("tipo").GetString();
            if (tipo == "luz")
            {
                int acc = Idx(r.GetProperty("acceso").GetString()[0]);
                string paso = r.GetProperty("de").GetString() + r.GetProperty("a").GetString();
                if (paso != "VA" && paso != "AR" && paso != "RV")
                {
                    Falla($"ms {F.Now}: transicion prohibida {"NSEO"[acc]} {paso}");
                }
                if (paso == "VA")
                {
                    inicioAmarillo[acc] = F.Now;
                }
                if (paso == "AR")
                {
                    if (F.Now - inicioAmarillo[acc] < F.tiempoAmarillo)
                    {
                        Falla($"ms {F.Now}: amarillo de {"NSEO"[acc]} mas corto que AMA");
                    }
                    ultimoRojo = F.Now;
                }
                if (paso == "RV" && F.Now - ultimoRojo < F.tiempoDespeje)
                {
                    Falla($"ms {F.Now}: verde para {"NSEO"[acc]} sin despeje completo");
                }
                // Always-Red también en el corredor: cada verde de Este u Oeste necesita vehículos.
                if (paso == "RV" && F.turnoActual == Turno.TURNO_CORREDOR && !F.tieneDemanda((byte)acc))
                {
                    Falla($"ms {F.Now}: verde del corredor para {"NSEO"[acc]} sin demanda (Always-Red)");
                }
            }
            else if (tipo == "fase")
            {
                string fase = r.GetProperty("fase").GetString();
                string turno = r.GetProperty("turno").GetString();
                string activo = r.GetProperty("activo").GetString();

                // F0-10: todo amarillo dice por qué terminó el verde; las demás fases, no.
                bool tieneFin = r.TryGetProperty("fin", out JsonElement fin);
                if (fase == "AMARILLO" && (!tieneFin || Array.IndexOf(MotivosFin, fin.GetString()) < 0))
                {
                    Falla($"ms {F.Now}: amarillo sin motivo valido en \"fin\": {linea}");
                }
                if (fase != "AMARILLO" && tieneFin)
                {
                    Falla($"ms {F.Now}: la fase {fase} no debe traer \"fin\": {linea}");
                }

                if (turno == "CORREDOR")
                {
                    if (activo != "-")
                    {
                        Falla($"ms {F.Now}: en el corredor \"activo\" debe ser \"-\": {linea}");
                    }
                }
                else if (fase == "VERDE")
                {
                    int acc = Idx(activo[0]);
                    bool demanda = F.tieneDemanda((byte)acc);
                    if (turno == "NORMAL" && !demanda)
                    {
                        Falla($"ms {F.Now}: verde NORMAL para {"NSEO"[acc]} sin demanda (Always-Red)");
                    }
                    if (turno == "MANUAL" && F.MANUAL_REQUIERE_DEMANDA && !demanda)
                    {
                        Falla($"ms {F.Now}: verde MANUAL para {"NSEO"[acc]} sin demanda");
                    }
                    if (turno == "NORMAL" && F.retenido[acc])
                    {
                        Falla($"ms {F.Now}: verde NORMAL para {"NSEO"[acc]}, que esta retenido");
                    }
                }
            }
            else if (tipo == "estado")
            {
                bool corrValido = r.TryGetProperty("corr", out JsonElement corr) && corr.ValueKind == JsonValueKind.Number
                                  && (corr.GetInt32() == 0 || corr.GetInt32() == 1);
                bool retValido = r.TryGetProperty("ret", out JsonElement ret) && ret.ValueKind == JsonValueKind.String
                                 && ret.GetString().All(c => "NSEO".Contains(c));
                if (!corrValido || !retValido)
                {
                    Falla($"ms {F.Now}: estado sin \"corr\" o \"ret\" validos: {linea}");
                }
            }
        }
    }
}

// =========================================================================
// Escenarios
// =========================================================================
static class Escenarios
{
    // P-01: sin vehículos, todo en rojo.
    public static Sim P01_SinVehiculos()
    {
        var s = new Sim("P-01 sin vehiculos: todo en rojo");
        s.Hasta(65000);
        s.Esperar(s.Luces().Count == 0, "hubo cambios de luz sin vehiculos");
        s.Esperar(s.Fases("REPOSO").SequenceEqual(new[] { (5800u, "-", "NORMAL") }), "se esperaba un solo REPOSO en 5800");
        s.Enviar("?");
        s.Hasta(65001);
        s.EsperarEstado(65001, "luces", "RRRR");
        s.EsperarEstado(65001, "fase", "REPOSO");
        s.EsperarEstado(65001, "fila", "");
        return s;
    }

    // P-02: un sensor activo da verde; termina con amarillo, despeje y reposo.
    public static Sim P02_DemandaIndividual()
    {
        var s = new Sim("P-02 demanda individual y P-04 transicion segura");
        s.Hasta(10000);
        s.Vehiculo('N', 1, true);
        s.Hasta(12000);
        s.Vehiculo('N', 1, false);
        s.Hasta(25000);
        s.EsperarVerdes((10150, "N", "NORMAL"));
        s.EsperarLuz(10150, "N", "RV");
        s.EsperarLuz(16150, "N", "VA");   // verde minimo de 6 s
        s.EsperarLuz(19150, "N", "AR");   // amarillo de 3 s
        s.EsperarAmarillo(16150, "N", "NORMAL", "SIN_DEMANDA");
        s.Esperar(s.Fases("REPOSO").Contains((20150u, "-", "NORMAL")), "no volvio a REPOSO en 20150 (despeje de 1 s)");
        s.Esperar(s.Fases("DESPEJE").Contains((19150u, "-", "NORMAL")), "no hubo DESPEJE en 19150");
        return s;
    }

    // El verde se extiende mientras hay detección y termina 2 s después.
    public static Sim Extension_HastaDosSegundosSinDeteccion()
    {
        var s = new Sim("Extension: termina 2 s despues de la ultima deteccion");
        s.Hasta(10000);
        s.Vehiculo('N', 2, true);
        s.Hasta(15000);
        s.Vehiculo('N', 2, false);   // la perdida se confirma en 15150
        s.Hasta(25000);
        s.EsperarLuz(10150, "N", "RV");
        s.EsperarLuz(17149, "N", "VA");
        return s;
    }

    // P-03: varios accesos a la vez se atienden en orden N, S, E, O.
    public static Sim P03_SimultaneasDesempate()
    {
        var s = new Sim("P-03 simultaneas S, E y O: orden por desempate", sim =>
        {
            sim.Vehiculo('S', 1, true);
            sim.Vehiculo('E', 1, true);
            sim.Vehiculo('O', 1, true);
        });
        s.Hasta(6000);
        s.Enviar("?");
        s.Hasta(80000);
        s.EsperarEstado(6001, "fila", "EO");
        s.EsperarEstado(6001, "activo", "S");
        s.EsperarEstado(6001, "luces", "RVRR");
        s.EsperarVerdes((5800, "S", "NORMAL"), (29800, "E", "NORMAL"), (53800, "O", "NORMAL"), (77800, "S", "NORMAL"));
        return s;
    }

    public static Sim P03_CuatroAccesosDesempate()
    {
        var s = new Sim("P-03 simultaneas en los 4 accesos: N, S, E, O", sim =>
        {
            foreach (char a in "OESN")
            {
                sim.Vehiculo(a, 3, true);
            }
        });
        s.Hasta(80000);
        s.EsperarVerdes((5800, "N", "NORMAL"), (29800, "S", "NORMAL"), (53800, "E", "NORMAL"), (77800, "O", "NORMAL"));
        return s;
    }

    // El desempate solo vale para llegadas simultáneas; si no, manda el orden de llegada.
    public static Sim Fila_OrdenDeLlegada()
    {
        var s = new Sim("Fila: O y S llegan juntos (S primero), E llega despues", sim => sim.Vehiculo('N', 1, true));
        s.Hasta(7000);
        s.Vehiculo('O', 1, true);
        s.Vehiculo('S', 1, true);
        s.Hasta(8000);
        s.Vehiculo('E', 1, true);
        s.Hasta(9000);
        s.Enviar("?");
        s.Hasta(9001);
        s.EsperarEstado(9001, "fila", "SOE");
        return s;
    }

    // P-05: con detección continua el verde llega al máximo, y el acceso vuelve a pedir paso.
    public static Sim P05_ExtensionHastaMaximo()
    {
        var s = new Sim("P-05 extension hasta el maximo y nuevo turno");
        s.Hasta(10000);
        s.Vehiculo('N', 1, true);
        s.Hasta(36000);
        s.EsperarLuz(10150, "N", "RV");
        s.EsperarLuz(30150, "N", "VA");   // 20 s
        s.EsperarLuz(33150, "N", "AR");
        s.EsperarAmarillo(30150, "N", "NORMAL", "MAXIMO");
        s.EsperarVerdes((10150, "N", "NORMAL"), (34150, "N", "NORMAL"));
        return s;
    }

    public static Sim FinPorFaltaDeDeteccion_ConOtroEsperando()
    {
        var s = new Sim("Sin deteccion: el verde termina al minimo y pasa al que espera", sim =>
        {
            sim.Vehiculo('N', 1, true);
            sim.Vehiculo('E', 1, true);
        });
        s.Hasta(6800);
        s.Vehiculo('N', 1, false);
        s.Hasta(17000);
        s.EsperarLuz(11800, "N", "VA");
        s.EsperarVerdes((5800, "N", "NORMAL"), (15800, "E", "NORMAL"));
        return s;
    }

    // Turno manual para otro acceso: respeta el verde mínimo del actual.
    public static Sim Manual_OtroAcceso()
    {
        var s = new Sim("Manual M,E con N en verde", sim =>
        {
            sim.Vehiculo('N', 1, true);
            sim.Vehiculo('E', 1, true);
        });
        s.Hasta(7800);
        s.Enviar("M,E");
        s.Hasta(12000);
        s.Enviar("?");
        s.Hasta(24000);
        s.Enviar("?");
        s.Hasta(30000);
        s.EsperarRespuestas(("M,E", true, "Turno manual aceptado"));
        s.EsperarLuz(11800, "N", "VA");
        s.EsperarVerdes((5800, "N", "NORMAL"), (15800, "E", "MANUAL"), (27800, "N", "NORMAL"));
        s.EsperarLuz(23800, "E", "VA");   // 8 s de turno manual
        s.EsperarAmarillo(11800, "N", "NORMAL", "MANUAL");
        s.EsperarAmarillo(23800, "E", "MANUAL", "MANUAL");
        s.EsperarEstado(12001, "manual", "E");
        s.EsperarEstado(24001, "manual", "-");
        return s;
    }

    // Turno manual para el acceso que ya está en verde: se convierte sin pasar por rojo.
    public static Sim Manual_MismoAccesoEnVerde()
    {
        var s = new Sim("Manual M,N con N en verde: el verde se convierte", sim => sim.Vehiculo('N', 1, true));
        s.Hasta(8800);
        s.Enviar("M,N");
        s.Hasta(20000);
        s.EsperarVerdes((5800, "N", "NORMAL"), (8801, "N", "MANUAL"));
        s.EsperarLuz(16801, "N", "VA");
        return s;
    }

    public static Sim Manual_Rechazos()
    {
        var s = new Sim("Manual: formato, sin vehiculos y uno a la vez", sim => sim.Vehiculo('N', 1, true));
        s.Hasta(7000);
        s.Enviar("M,S");
        s.Enviar("M,X");
        s.Enviar("M,NN");
        s.Enviar("M,");
        s.Hasta(7100);
        s.Enviar("M,N");
        s.Hasta(7200);
        s.Enviar("M,N");
        s.Hasta(8000);
        s.EsperarRespuestas(
            ("M,S", false, "Sin vehiculos detectados en S"),
            ("M,X", false, "Formato: M,<N|S|E|O>"),
            ("M,NN", false, "Formato: M,<N|S|E|O>"),
            ("M,", false, "Formato: M,<N|S|E|O>"),
            ("M,N", true, "Turno manual aceptado"),
            ("M,N", false, "Ya hay un turno manual en curso"));
        return s;
    }

    // Un turno manual pendiente se descarta si el acceso se queda sin vehículos,
    // y se exigen 5 s entre órdenes manuales aceptadas.
    public static Sim Manual_CincoSegundosYDescarteSinDemanda()
    {
        var s = new Sim("Manual: descarte sin demanda y 5 s entre ordenes", sim =>
        {
            sim.Vehiculo('N', 1, true);
            sim.Vehiculo('E', 1, true);
        });
        s.Hasta(11300);
        s.Enviar("M,E");          // aceptado en 11301
        s.Hasta(11400);
        s.Vehiculo('E', 1, false); // E sale de la fila en 11550
        s.Hasta(14000);
        s.Vehiculo('S', 1, true);
        s.Hasta(16000);
        s.Enviar("M,S");          // 16001 - 11301 = 4,7 s
        s.Hasta(16400);
        s.Enviar("M,S");          // 16401 - 11301 = 5,1 s
        s.Hasta(30000);
        s.EsperarRespuestas(
            ("M,E", true, "Turno manual aceptado"),
            ("M,S", false, "Espere 5 s entre ordenes manuales"),
            ("M,S", true, "Turno manual aceptado"));
        s.EsperarVerdes((5800, "N", "NORMAL"), (15800, "N", "NORMAL"), (25800, "S", "MANUAL"));
        s.EsperarLuz(21800, "N", "VA");   // el turno manual de S espera el verde minimo de N
        return s;
    }

    // Emergencia: el verde actual termina enseguida, con amarillo y despeje.
    public static Sim Emergencia_OtroAcceso()
    {
        var s = new Sim("Emergencia E,O (sin vehiculos en O) con N en verde", sim => sim.Vehiculo('N', 1, true));
        s.Hasta(6800);
        s.Enviar("E,O");
        s.Hasta(8000);
        s.Enviar("?");
        s.Hasta(21000);
        s.Enviar("?");
        s.Hasta(26000);
        s.EsperarRespuestas(("E,O", true, "Emergencia aceptada"));
        s.EsperarLuz(6801, "N", "VA");
        s.EsperarLuz(9801, "N", "AR");
        s.EsperarVerdes((5800, "N", "NORMAL"), (10801, "O", "EMERGENCIA"), (24801, "N", "NORMAL"));
        s.EsperarLuz(20801, "O", "VA");   // 10 s de emergencia
        s.EsperarAmarillo(6801, "N", "NORMAL", "EMERGENCIA");
        s.EsperarAmarillo(20801, "O", "EMERGENCIA", "EMERGENCIA");
        s.EsperarEstado(8001, "emerg", "O");
        s.EsperarEstado(21001, "emerg", "-");
        return s;
    }

    public static Sim Emergencia_CancelarEnVerde()
    {
        var s = new Sim("Emergencia cancelada con C durante su verde", sim => sim.Vehiculo('N', 1, true));
        s.Hasta(6800);
        s.Enviar("E,O");
        s.Hasta(12801);
        s.Enviar("C");
        s.Hasta(13000);
        s.Enviar("C");
        s.Hasta(18000);
        s.EsperarRespuestas(
            ("E,O", true, "Emergencia aceptada"),
            ("C", true, "Emergencia cancelada"),
            ("C", false, "No hay emergencia en curso"));
        s.EsperarLuz(12802, "O", "VA");
        s.EsperarAmarillo(12802, "O", "EMERGENCIA", "EMERGENCIA");
        s.EsperarVerdes((5800, "N", "NORMAL"), (10801, "O", "EMERGENCIA"), (16802, "N", "NORMAL"));
        return s;
    }

    public static Sim Emergencia_CancelarPendiente()
    {
        var s = new Sim("Emergencia cancelada antes de recibir verde", sim => sim.Vehiculo('N', 1, true));
        s.Hasta(6800);
        s.Enviar("E,O");
        s.Hasta(7000);
        s.Enviar("C");
        s.Hasta(14000);
        s.EsperarRespuestas(("E,O", true, "Emergencia aceptada"), ("C", true, "Emergencia cancelada"));
        s.EsperarVerdes((5800, "N", "NORMAL"), (10801, "N", "NORMAL"));
        return s;
    }

    public static Sim Emergencia_MismoAccesoYDuplicados()
    {
        var s = new Sim("Emergencia para el acceso en verde, duplicados y manual bloqueado", sim => sim.Vehiculo('N', 1, true));
        s.Hasta(7800);
        s.Enviar("E,N");
        s.Hasta(8000);
        s.Enviar("E,N");
        s.Hasta(8100);
        s.Enviar("E,S");
        s.Hasta(8200);
        s.Enviar("M,N");
        s.Hasta(19000);
        s.EsperarRespuestas(
            ("E,N", true, "Emergencia aceptada"),
            ("E,N", true, "La emergencia ya estaba en curso"),
            ("E,S", false, "Ya hay una emergencia en curso en N"),
            ("M,N", false, "Hay una emergencia en curso"));
        s.EsperarVerdes((5800, "N", "NORMAL"), (7801, "N", "EMERGENCIA"));
        s.EsperarLuz(17801, "N", "VA");
        return s;
    }

    public static Sim Emergencia_DescartaManualPendiente()
    {
        var s = new Sim("Emergencia descarta un turno manual pendiente", sim =>
        {
            sim.Vehiculo('N', 1, true);
            sim.Vehiculo('E', 1, true);
        });
        s.Hasta(6800);
        s.Enviar("M,E");
        s.Hasta(7000);
        s.Enviar("E,S");
        s.Hasta(7500);
        s.Enviar("?");
        s.Hasta(26000);
        s.EsperarLuz(7001, "N", "VA");
        s.EsperarVerdes((5800, "N", "NORMAL"), (11001, "S", "EMERGENCIA"), (25001, "E", "NORMAL"));
        s.EsperarEstado(7501, "manual", "-");
        return s;
    }

    public static Sim Emergencia_CortaManualEnVerde()
    {
        var s = new Sim("Emergencia corta un turno manual en verde", sim =>
        {
            sim.Vehiculo('N', 1, true);
            sim.Vehiculo('E', 1, true);
        });
        s.Hasta(6000);
        s.Enviar("M,E");
        s.Hasta(17800);
        s.Enviar("E,O");
        s.Hasta(18000);
        s.Enviar("?");
        s.Hasta(23000);
        s.EsperarVerdes((5800, "N", "NORMAL"), (15800, "E", "MANUAL"), (21801, "O", "EMERGENCIA"));
        s.EsperarLuz(17801, "E", "VA");
        s.EsperarEstado(18001, "manual", "-");
        s.EsperarEstado(18001, "emerg", "O");
        return s;
    }

    public static Sim Tiempos_ComandoT()
    {
        var s = new Sim("Comando T: limites, validaciones y efecto");
        s.Hasta(6000);
        foreach (string c in new[] { "T,AMA,1000", "T,AMA,2000", "T,VMIN,30000", "T,VMAX,5000", "T,VMAX,10000",
                                     "T,XYZ,100", "T,VMIN", "T,VMIN,abc", "T,,100", "T,VMIN,1234567", "t,des,500", "K" })
        {
            s.Enviar(c);
        }
        s.Hasta(8000);
        s.Vehiculo('N', 1, true);
        s.Hasta(22000);
        s.EsperarRespuestas(
            ("T,AMA,1000", false, "Fuera de rango: 2000 a 10000 ms"),
            ("T,AMA,2000", true, "AMA = 2000 ms"),
            ("T,VMIN,30000", false, "VMIN no puede ser mayor que VMAX"),
            ("T,VMAX,5000", false, "VMAX no puede ser menor que VMIN"),
            ("T,VMAX,10000", true, "VMAX = 10000 ms"),
            ("T,XYZ,100", false, "Parametro desconocido"),
            ("T,VMIN", false, "Formato: T,<PARAM>,<ms>"),
            ("T,VMIN,ABC", false, "Formato: T,<PARAM>,<ms>"),
            ("T,,100", false, "Formato: T,<PARAM>,<ms>"),
            ("T,VMIN,1234567", false, "Formato: T,<PARAM>,<ms>"),
            ("T,DES,500", true, "DES = 500 ms"));
        string config = s.F.Salida.FirstOrDefault(l => l.Contains("\"config\""));
        s.Esperar(config == "{\"tipo\":\"config\",\"VMIN\":6000,\"VMAX\":10000,\"EXT\":2000,\"AMA\":2000,\"DES\":500,\"MAN\":8000,\"EMG\":10000}",
                  $"config inesperada: {config}");
        s.EsperarLuz(8150, "N", "RV");
        s.EsperarLuz(18150, "N", "VA");   // VMAX = 10 s
        s.EsperarLuz(20150, "N", "AR");   // AMA = 2 s
        s.EsperarVerdes((8150, "N", "NORMAL"), (20650, "N", "NORMAL"));   // DES = 0,5 s
        return s;
    }

    public static Sim Comandos_Robustez()
    {
        var s = new Sim("Comandos: antes de inicio, minusculas, largos y raros", sim =>
        {
            sim.Vehiculo('N', 1, true);
            sim.Enviar("M,N");   // llega durante el arranque: se descarta
        });
        s.Hasta(6000);
        s.Enviar("m , n");
        s.Enviar(new string('A', 30));
        s.Enviar("X");
        s.Enviar("");
        s.Enviar("M\"");
        s.Enviar("\u0001");
        s.Enviar("?");
        s.Hasta(7000);
        s.EsperarRespuestas(
            ("M,N", true, "Turno manual aceptado"),
            (new string('A', 24), false, "Comando demasiado largo"),
            ("X", false, "Comando desconocido"),
            ("M#", false, "Comando desconocido"),
            ("#", false, "Comando desconocido"));
        s.Esperar(s.EstadoEn(6001) != null, "el comando ? no respondio con estado");
        return s;
    }

    // ---------------------------------------------------------------------
    // Fase 6B: coordinación A–B. La computadora decide; el firmware aplica.
    // ---------------------------------------------------------------------

    // El corredor tiene prioridad sobre el verde normal de N, que termina al
    // cumplir el mínimo; Este y Oeste reciben verde juntos y, si la computadora
    // deja de confirmar el corredor, termina solo a los 3 s.
    public static Sim Corredor_CortaVerdeNorteYVence()
    {
        var s = new Sim("Corredor: corta el verde de N al minimo, E y O juntos, vence sin confirmacion", sim => sim.Vehiculo('N', 1, true));
        s.Hasta(6000);
        s.Vehiculo('E', 1, true);
        s.Vehiculo('O', 1, true);   // se confirman en 6150
        s.Coordinar("X,1,-");       // se procesa en 6001 y se repite cada segundo
        s.Hasta(20000);
        s.Coordinar(null);          // el ultimo X se proceso en 20001: vence en 23001
        s.Hasta(30000);
        s.EsperarVerdes((5800, "N", "NORMAL"), (15800, "-", "CORREDOR"), (27001, "N", "NORMAL"));
        s.EsperarAmarillo(11800, "N", "NORMAL", "COORDINACION");
        s.EsperarLuz(15800, "E", "RV");
        s.EsperarLuz(15800, "O", "RV");
        s.EsperarEstado(16800, "luces", "RRVV");
        s.EsperarEstado(16800, "activo", "-");
        s.EsperarEstado(16800, "turno", "CORREDOR");
        s.EsperarEstado(16800, "fila", "N");
        s.EsperarEstado(16800, "corr", "1");
        s.EsperarAmarillo(23001, "-", "CORREDOR", "COORDINACION");
        s.EsperarLuz(23001, "E", "VA");
        s.EsperarLuz(23001, "O", "VA");
        s.EsperarLuz(26001, "E", "AR");
        s.EsperarLuz(26001, "O", "AR");
        s.EsperarEstado(23800, "corr", "0");
        s.EsperarRespuestasSinConfirmaciones();
        return s;
    }

    // Always-Red también en el corredor: recibe verde solo el que tiene
    // vehículos y el otro se suma al llegar uno. Si Este y Oeste pasan EXT sin
    // detección (después del mínimo), termina aunque la computadora lo pida.
    public static Sim Corredor_SoloConVehiculosYFinSinDeteccion()
    {
        var s = new Sim("Corredor: solo E con vehiculos, O se suma despues y termina sin deteccion", sim => sim.Vehiculo('E', 1, true));
        s.Hasta(5000);
        s.Coordinar("X,1,-");       // se procesa en 5001
        s.Hasta(8000);
        s.Vehiculo('O', 1, true);   // se confirma en 8150
        s.Hasta(12000);
        s.Vehiculo('E', 1, false);
        s.Vehiculo('O', 1, false);  // la perdida se confirma en 12150: ultima deteccion en 12149
        s.Hasta(20000);
        s.EsperarVerdes((5800, "-", "CORREDOR"));
        s.EsperarLuz(5800, "E", "RV");
        s.EsperarEstado(6800, "luces", "RRVR");
        s.EsperarLuz(8150, "O", "RV");
        s.EsperarEstado(8800, "luces", "RRVV");
        s.EsperarAmarillo(14149, "-", "CORREDOR", "SIN_DEMANDA");
        s.EsperarLuz(14149, "E", "VA");
        s.EsperarLuz(14149, "O", "VA");
        s.EsperarLuz(17149, "E", "AR");
        s.EsperarLuz(17149, "O", "AR");
        s.Esperar(s.Fases("REPOSO").Contains((18149u, "-", "NORMAL")), "no volvio a REPOSO en 18149 (corredor pedido pero sin vehiculos)");
        return s;
    }

    // Una emergencia corta el corredor enseguida, sin esperar el mínimo. Si la
    // computadora lo sigue pidiendo, el corredor vuelve después de la emergencia.
    // Mientras hay corredor o emergencia no se aceptan turnos manuales.
    public static Sim Corredor_EmergenciaLoCorta()
    {
        var s = new Sim("Corredor: la emergencia lo corta sin esperar el minimo y despues vuelve", sim =>
        {
            sim.Vehiculo('E', 1, true);
            sim.Vehiculo('O', 1, true);
        });
        s.Hasta(5000);
        s.Coordinar("X,1,-");
        s.Hasta(6500);
        s.Enviar("M,E");
        s.Hasta(7000);
        s.Enviar("E,N");   // se procesa en 7001
        s.Hasta(8000);
        s.Enviar("M,O");
        s.Hasta(27000);
        s.EsperarRespuestasSinConfirmaciones(
            ("M,E", false, "Corredor Este-Oeste activo"),
            ("E,N", true, "Emergencia aceptada"),
            ("M,O", false, "Hay una emergencia en curso"));
        s.EsperarVerdes((5800, "-", "CORREDOR"), (11001, "N", "EMERGENCIA"), (25001, "-", "CORREDOR"));
        s.EsperarAmarillo(7001, "-", "CORREDOR", "EMERGENCIA");
        s.EsperarLuz(7001, "E", "VA");
        s.EsperarLuz(7001, "O", "VA");
        s.EsperarAmarillo(21001, "N", "EMERGENCIA", "EMERGENCIA");
        s.EsperarLuz(25001, "E", "RV");
        s.EsperarLuz(25001, "O", "RV");
        return s;
    }

    // Con Este en verde normal, al pedirse el corredor ese verde sigue (sin
    // amarillo) y pasa a ser el del corredor; Oeste se suma al detectar un vehículo.
    public static Sim Corredor_VerdeDeEsteSeConvierte()
    {
        var s = new Sim("Corredor: el verde normal de E se convierte sin cortarse y O se suma", sim => sim.Vehiculo('E', 1, true));
        s.Hasta(7000);
        s.Vehiculo('O', 1, true);   // se confirma en 7150
        s.Coordinar("X,1,-");       // se procesa en 7001
        s.Hasta(10000);
        s.Coordinar(null);          // el ultimo X se proceso en 10001: vence en 13001
        s.Hasta(18000);
        s.EsperarVerdes((5800, "E", "NORMAL"), (7001, "-", "CORREDOR"), (17001, "E", "NORMAL"));
        s.EsperarLuz(7150, "O", "RV");
        var amarillosDeE = s.Luces().Where(l => l.Item2 == "E" && l.Item3 == "VA").Select(l => l.Item1).ToList();
        s.Esperar(amarillosDeE.FirstOrDefault() == 13001,
                  $"el verde de E debia seguir hasta 13001; amarillos de E en: {string.Join(", ", amarillosDeE)}");
        s.EsperarAmarillo(13001, "-", "CORREDOR", "COORDINACION");
        s.EsperarLuz(13001, "O", "VA");
        s.EsperarLuz(16001, "E", "AR");
        s.EsperarLuz(16001, "O", "AR");
        return s;
    }

    // Un acceso retenido no recibe verde aunque tenga vehículos, pero conserva
    // su lugar en la fila: al liberarse es el siguiente. Tampoco acepta turno manual.
    public static Sim Retencion_NoRecibeVerdeYConservaLugar()
    {
        var s = new Sim("Retencion: O retenido no recibe verde, conserva su lugar y no acepta manual", sim => sim.Vehiculo('O', 1, true));
        s.Hasta(5000);
        s.Coordinar("X,0,O");       // se procesa en 5001
        s.Hasta(6000);
        s.Enviar("M,O");
        s.Hasta(8000);
        s.Vehiculo('N', 1, true);   // se confirma en 8150
        s.Hasta(9000);
        s.Vehiculo('N', 1, false);  // la perdida se confirma en 9150
        s.Hasta(20000);
        s.Coordinar("X,0,-");       // se procesa en 20001: O queda libre
        s.Hasta(22000);
        s.EsperarRespuestasSinConfirmaciones(("M,O", false, "Acceso O retenido por coordinacion"));
        s.Esperar(s.Fases("REPOSO").Contains((5800u, "-", "NORMAL")), "no quedo en REPOSO en 5800 con O retenido");
        s.EsperarEstado(6800, "fila", "O");
        s.EsperarEstado(6800, "ret", "O");
        s.EsperarEstado(6800, "luces", "RRRR");
        s.EsperarVerdes((8150, "N", "NORMAL"), (20001, "O", "NORMAL"));
        s.EsperarAmarillo(14150, "N", "NORMAL", "SIN_DEMANDA");
        s.Esperar(s.Fases("REPOSO").Contains((18150u, "-", "NORMAL")), "no quedo en REPOSO en 18150 con O retenido");
        s.EsperarEstado(20800, "ret", "");
        return s;
    }

    // Formato del comando X, rechazos, turno manual bloqueado y vencimiento:
    // sin otro X en 3 s, el controlador vuelve solo al modo normal.
    public static Sim Coordinacion_FormatoRechazosYVencimiento()
    {
        var s = new Sim("Comando X: formato, rechazos, manual bloqueado y vencimiento a los 3 s", sim => sim.Vehiculo('N', 1, true));
        s.Hasta(6000);
        foreach (string c in new[] { "X,2,-", "X,1", "X,0,", "X,0,OO", "X,0,Z", "X,0,-N", "X,1,O", "X10-", "X,0,NS", "?" })
        {
            s.Enviar(c);
        }
        s.Hasta(6500);
        s.Enviar("M,N");
        s.Hasta(7000);
        s.Enviar("x,1,-");
        s.Enviar("?");
        s.Hasta(7500);
        s.Enviar("M,N");
        s.Hasta(11000);
        const string formato = "Formato: X,<0|1>,<-|accesos>";
        s.EsperarRespuestas(
            ("X,2,-", false, formato),
            ("X,1", false, formato),
            ("X,0,", false, formato),
            ("X,0,OO", false, formato),
            ("X,0,Z", false, formato),
            ("X,0,-N", false, formato),
            ("X,1,O", false, "El corredor no se combina con retenciones"),
            ("X10-", false, "Comando desconocido"),
            ("X,0,NS", true, "Coordinacion aplicada"),
            ("M,N", false, "Acceso N retenido por coordinacion"),
            ("X,1,-", true, "Coordinacion aplicada"),
            ("M,N", false, "Corredor Este-Oeste activo"));
        s.EsperarEstado(6001, "ret", "NS");
        s.EsperarEstado(6001, "corr", "0");
        s.EsperarEstado(7001, "ret", "");
        s.EsperarEstado(7001, "corr", "1");
        s.EsperarEstado(9800, "corr", "1");    // vale hasta 7001 + 3000 = 10001
        s.EsperarEstado(10800, "corr", "0");   // vencio sin confirmacion
        s.EsperarVerdes((5800, "N", "NORMAL"));   // la retencion no corta el verde que ya tenia N
        return s;
    }
}
