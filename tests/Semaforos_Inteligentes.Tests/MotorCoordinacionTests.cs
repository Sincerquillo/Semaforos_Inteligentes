namespace Semaforos_Inteligentes.Tests;

// Fase 6: el comando X en el motor (corredor Este–Oeste y retención), con las reglas que
// confirmó el equipo el 2026-12-05. Como en MotorInterseccionTests, el simulador revisa en
// cada milisegundo las reglas de seguridad: solo Este y Oeste pueden estar en verde a la
// vez, y solo durante el corredor; Norte y Sur quedan en rojo; ningún verde sin vehículos;
// ningún verde normal para un acceso retenido.
public class MotorCoordinacionTests
{
    /// <summary>
    /// Envía el comando cada segundo hasta "hasta", como hace el servidor: si deja de
    /// llegar durante 3 s, el controlador vuelve solo al modo normal.
    /// </summary>
    private static void Coordinar(SimuladorMotor s, string comando, long hasta)
    {
        while (s.Ahora < hasta)
        {
            s.Enviar(comando);
            s.Hasta(Math.Min(hasta, s.Ahora + 1000));
        }
    }

    private static List<(string, bool, string)> Manuales(SimuladorMotor s) =>
        s.Respuestas().Where(r => r.Item1.StartsWith("M,")).ToList();

    // ------------------------------------------------------------------
    // Corredor Este–Oeste (PC-01 y PC-02)
    // ------------------------------------------------------------------

    [Fact]
    public void ElCorredorDaVerdeAEsteYOesteALaVez()
    {
        var s = new SimuladorMotor();
        Coordinar(s, "X,1,-", 8000);          // pedido desde 4801; nadie espera: reposo
        s.Vehiculo('E', 1, true);
        s.Vehiculo('O', 1, true);
        Coordinar(s, "X,1,-", 10000);
        s.Enviar("?");
        Coordinar(s, "X,1,-", 12000);
        s.Vehiculo('E', 1, false);
        s.Vehiculo('O', 1, false);
        Coordinar(s, "X,1,-", 19000);

        s.EsperarVerdes((8150, "-", "CORREDOR"));
        s.EsperarLuz(8150, "E", "RV");
        s.EsperarLuz(8150, "O", "RV");
        s.EsperarEstado(10001, "luces", "RRVV");
        s.EsperarEstado(10001, "turno", "CORREDOR");
        s.EsperarEstado(10001, "activo", "-");
        s.EsperarEstado(10001, "corr", "1");
        // Verde mínimo (6 s desde 8150) cumplido y 2 s sin detección: amarillo y despeje juntos.
        s.EsperarLuz(14150, "E", "VA");
        s.EsperarLuz(14150, "O", "VA");
        s.EsperarAmarillo(14150, "-", "CORREDOR", "SIN_DEMANDA");
        s.EsperarLuz(17150, "E", "AR");
        s.EsperarLuz(17150, "O", "AR");
        Assert.Empty(s.Fallas);
    }

    [Fact]
    public void ElCorredorCortaElVerdeNormalDeNorteAlCumplirElMinimo()
    {
        var s = new SimuladorMotor(sim =>
        {
            sim.Vehiculo('N', 1, true);
            sim.Vehiculo('E', 1, true);
            sim.Vehiculo('O', 1, true);
        });
        s.Hasta(6000);                         // Norte en verde desde 5800 (desempate N → S → E → O)
        Coordinar(s, "X,1,-", 16000);          // pedido en 6001

        // Sin el corredor, Norte seguiría hasta VMAX (25800) porque sigue detectando.
        s.EsperarVerdes((5800, "N", "NORMAL"), (15800, "-", "CORREDOR"));
        s.EsperarLuz(11800, "N", "VA");
        s.EsperarAmarillo(11800, "N", "NORMAL", "COORDINACION");
        s.EsperarLuz(15800, "E", "RV");
        s.EsperarLuz(15800, "O", "RV");
        Assert.Empty(s.Fallas);
    }

    [Fact]
    public void UnVerdeNormalDeEsteSeConvierteEnCorredorSinCortarse()
    {
        var s = new SimuladorMotor(sim => sim.Vehiculo('E', 1, true));
        s.Hasta(7000);                         // Este en verde normal desde 5800
        Coordinar(s, "X,1,-", 8000);           // 7001: ese verde pasa a ser el del corredor
        s.Vehiculo('O', 1, true);              // Oeste llega después y se suma
        Coordinar(s, "X,1,-", 9000);

        s.EsperarVerdes((5800, "E", "NORMAL"), (7001, "-", "CORREDOR"));
        s.EsperarLuz(8150, "O", "RV");
        s.Esperar(!s.Luces().Any(luz => luz.Item2 == "E" && luz.Item3 == "VA"), "el verde de Este no debía cortarse");
        Assert.Empty(s.Fallas);
    }

    [Fact]
    public void EnElCorredorUnAccesoSinVehiculosEsperaEnRojoHastaQueLlegueUno()
    {
        var s = new SimuladorMotor(sim => sim.Vehiculo('E', 1, true));
        Coordinar(s, "X,1,-", 7000);           // corredor desde 5800, solo con Este (Always-Red)
        s.Enviar("?");
        Coordinar(s, "X,1,-", 8000);
        s.Vehiculo('O', 1, true);              // llega un vehículo al Oeste: se suma al verde
        Coordinar(s, "X,1,-", 9000);
        s.Enviar("?");
        Coordinar(s, "X,1,-", 9500);

        s.EsperarEstado(7001, "luces", "RRVR");
        s.EsperarEstado(7001, "turno", "CORREDOR");
        s.EsperarLuz(8150, "O", "RV");
        s.EsperarEstado(9001, "luces", "RRVV");
        Assert.Empty(s.Fallas);
    }

    [Fact]
    public void UnaEmergenciaCortaElCorredorEnseguida()
    {
        var s = new SimuladorMotor(sim =>
        {
            sim.Vehiculo('E', 1, true);
            sim.Vehiculo('O', 1, true);
        });
        Coordinar(s, "X,1,-", 7000);           // corredor desde 5800
        s.Enviar("E,N");                       // 7001: emergencia (Norte no necesita vehículos)
        Coordinar(s, "X,1,-", 12000);

        s.EsperarLuz(7001, "E", "VA");
        s.EsperarLuz(7001, "O", "VA");
        s.EsperarAmarillo(7001, "-", "CORREDOR", "EMERGENCIA");
        s.EsperarVerdes((5800, "-", "CORREDOR"), (11001, "N", "EMERGENCIA"));
        Assert.Empty(s.Fallas);
    }

    [Fact]
    public void ConElCorredorPedidoOActivoSeRechazaElTurnoManual()
    {
        var s = new SimuladorMotor(sim =>
        {
            sim.Vehiculo('N', 1, true);
            sim.Vehiculo('E', 1, true);
            sim.Vehiculo('O', 1, true);
        });
        s.Hasta(6000);                         // Norte en verde normal
        s.Enviar("X,1,-");                     // 6001: corredor pedido (todavía no empezó)
        s.Enviar("M,E");
        Coordinar(s, "X,1,-", 17000);          // corredor desde 15800
        s.Enviar("M,N");
        Coordinar(s, "X,1,-", 17500);

        Assert.Equal(
            new[] { ("M,E", false, "Corredor Este-Oeste activo"), ("M,N", false, "Corredor Este-Oeste activo") },
            Manuales(s));
        Assert.Empty(s.Fallas);
    }

    [Fact]
    public void SiElServidorDejaDeConfirmarElCorredorTerminaSolo()
    {
        var s = new SimuladorMotor(sim =>
        {
            sim.Vehiculo('E', 1, true);
            sim.Vehiculo('O', 1, true);
        });
        s.Enviar("X,1,-");                     // una sola vez, en 4801: vale hasta 7801
        s.Hasta(9000);
        s.Enviar("?");
        s.Hasta(16000);

        s.EsperarEstado(9001, "corr", "0");
        s.EsperarLuz(11800, "E", "VA");        // termina al cumplir el verde mínimo
        s.EsperarLuz(11800, "O", "VA");
        s.EsperarAmarillo(11800, "-", "CORREDOR", "COORDINACION");
        // Después vuelve el modo normal: un acceso a la vez, según la fila.
        s.EsperarVerdes((5800, "-", "CORREDOR"), (15800, "E", "NORMAL"));
        Assert.Empty(s.Fallas);
    }

    // ------------------------------------------------------------------
    // Retención hacia la vía receptora (PC-05)
    // ------------------------------------------------------------------

    [Fact]
    public void UnAccesoRetenidoNoRecibeVerdeYConservaSuLugarEnLaFila()
    {
        var s = new SimuladorMotor(sim => sim.Vehiculo('O', 1, true));
        Coordinar(s, "X,0,O", 7000);           // Oeste retenido: espera en rojo (reposo en 5800)
        s.Vehiculo('S', 1, true);              // Sur llega después y pasa primero
        Coordinar(s, "X,0,O", 8000);
        s.Vehiculo('S', 1, false);
        s.Enviar("M,O");                       // turno manual para el retenido: se rechaza
        s.Enviar("?");
        Coordinar(s, "X,0,O", 9000);
        s.Enviar("X,0,-");                     // 9001: se libera
        s.Hasta(18000);

        s.EsperarEstado(8001, "fila", "O");
        s.EsperarEstado(8001, "ret", "O");
        s.EsperarEstado(8001, "luces", "RVRR");
        // Al liberarse, el Oeste es el siguiente: esperaba desde antes que nadie.
        s.EsperarVerdes((7150, "S", "NORMAL"), (17150, "O", "NORMAL"));
        Assert.Equal(new[] { ("M,O", false, "Acceso O retenido por coordinacion") }, Manuales(s));
        Assert.Empty(s.Fallas);
    }

    [Fact]
    public void SiElServidorDejaDeConfirmarLaRetencionSeLiberaSola()
    {
        var s = new SimuladorMotor(sim => sim.Vehiculo('O', 1, true));
        s.Enviar("X,0,O");                     // una sola vez, en 4801: vale hasta 7801
        s.Hasta(9000);

        s.EsperarVerdes((7801, "O", "NORMAL"));
        Assert.Empty(s.Fallas);
    }

    [Fact]
    public void UnaEmergenciaSeAtiendeAunqueElAccesoEsteRetenido()
    {
        var s = new SimuladorMotor();
        Coordinar(s, "X,0,N", 6000);
        s.Enviar("E,N");
        Coordinar(s, "X,0,N", 7000);

        s.EsperarVerdes((6001, "N", "EMERGENCIA"));
        Assert.Empty(s.Fallas);
    }

    // ------------------------------------------------------------------
    // Formato del comando X
    // ------------------------------------------------------------------

    [Theory]
    [InlineData("X,1,-", true, "Coordinacion aplicada")]
    [InlineData("X,0,O", true, "Coordinacion aplicada")]
    [InlineData("x , 0 , e o", true, "Coordinacion aplicada")]   // minúsculas y espacios, como los demás comandos
    [InlineData("X,1,O", false, "El corredor no se combina con retenciones")]
    [InlineData("X,2,-", false, "Formato: X,<0|1>,<-|accesos>")]
    [InlineData("X,0,OO", false, "Formato: X,<0|1>,<-|accesos>")]
    [InlineData("X,0,Z", false, "Formato: X,<0|1>,<-|accesos>")]
    [InlineData("X,0,", false, "Formato: X,<0|1>,<-|accesos>")]
    public void ElComandoXValidaSuFormato(string comando, bool ok, string texto)
    {
        var s = new SimuladorMotor();
        s.Enviar(comando);
        s.Enviar("?");
        s.Hasta(4801);

        var respuesta = Assert.Single(s.Respuestas());
        Assert.Equal((ok, texto), (respuesta.Item2, respuesta.Item3));
        if (comando.StartsWith('x'))
        {
            s.EsperarEstado(4801, "ret", "EO");
        }
        Assert.Empty(s.Fallas);
    }
}
