using Semaforos_Inteligentes.Web.Entities;
using Semaforos_Inteligentes.Web.Services.Arduino.Protocolo;

namespace Semaforos_Inteligentes.Tests;

// Los 20 escenarios del simulador del firmware, aplicados al motor en C#, con los
// mismos tiempos esperados: así se comprueba que el motor sigue las mismas reglas
// que el Arduino (sección 6.4). El arranque termina en ms 4800, el despeje inicial
// en 5800 y los sensores se leen cada 50 ms a partir de 4800.
public class MotorInterseccionTests
{
    [Fact]
    public void P01_SinVehiculosTodoQuedaEnRojo()
    {
        var s = new SimuladorMotor();
        s.Hasta(65000);
        s.Esperar(s.Luces().Count == 0, "hubo cambios de luz sin vehículos");
        s.Esperar(s.Fases("REPOSO").SequenceEqual(new[] { (5800L, "-", "NORMAL") }), "se esperaba un solo REPOSO en 5800");
        s.Enviar("?");
        s.Hasta(65001);
        s.EsperarEstado(65001, "luces", "RRRR");
        s.EsperarEstado(65001, "fase", "REPOSO");
        s.EsperarEstado(65001, "fila", "");
        Assert.Empty(s.Fallas);
    }

    [Fact]
    public void P02_UnAccesoConDemandaRecibeVerdeYTerminaConTransicionSegura()
    {
        var s = new SimuladorMotor();
        s.Hasta(10000);
        s.Vehiculo('N', 1, true);
        s.Hasta(12000);
        s.Vehiculo('N', 1, false);
        s.Hasta(25000);
        s.EsperarVerdes((10150, "N", "NORMAL"));
        s.EsperarLuz(10150, "N", "RV");
        s.EsperarLuz(16150, "N", "VA");
        s.EsperarAmarillo(16150, "N", "NORMAL", "SIN_DEMANDA");
        s.EsperarLuz(19150, "N", "AR");
        s.Esperar(s.Fases("DESPEJE").Contains((19150L, "-", "NORMAL")), "no hubo DESPEJE en 19150");
        s.Esperar(s.Fases("REPOSO").Contains((20150L, "-", "NORMAL")), "no volvió a REPOSO en 20150");
        Assert.Empty(s.Fallas);
    }

    [Fact]
    public void ElVerdeTerminaDosSegundosDespuesDeLaUltimaDeteccion()
    {
        var s = new SimuladorMotor();
        s.Hasta(10000);
        s.Vehiculo('N', 2, true);
        s.Hasta(15000);
        s.Vehiculo('N', 2, false);
        s.Hasta(25000);
        s.EsperarLuz(10150, "N", "RV");
        s.EsperarLuz(17149, "N", "VA");
        Assert.Empty(s.Fallas);
    }

    [Fact]
    public void P03_SolicitudesSimultaneasSeOrdenanPorDesempate()
    {
        var s = new SimuladorMotor(sim =>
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
        Assert.Empty(s.Fallas);
    }

    [Fact]
    public void P03_LosCuatroAccesosALaVezSeAtiendenNorteSurEsteOeste()
    {
        var s = new SimuladorMotor(sim =>
        {
            foreach (char acceso in "OESN")
            {
                sim.Vehiculo(acceso, 3, true);
            }
        });
        s.Hasta(80000);
        s.EsperarVerdes((5800, "N", "NORMAL"), (29800, "S", "NORMAL"), (53800, "E", "NORMAL"), (77800, "O", "NORMAL"));
        Assert.Empty(s.Fallas);
    }

    [Fact]
    public void LaFilaRespetaElOrdenDeLlegada()
    {
        var s = new SimuladorMotor(sim => sim.Vehiculo('N', 1, true));
        s.Hasta(7000);
        s.Vehiculo('O', 1, true);
        s.Vehiculo('S', 1, true);
        s.Hasta(8000);
        s.Vehiculo('E', 1, true);
        s.Hasta(9000);
        s.Enviar("?");
        s.Hasta(9001);
        s.EsperarEstado(9001, "fila", "SOE");
        Assert.Empty(s.Fallas);
    }

    [Fact]
    public void P05_ConDeteccionContinuaElVerdeLlegaAlMaximoYElAccesoVuelveAPedirPaso()
    {
        var s = new SimuladorMotor();
        s.Hasta(10000);
        s.Vehiculo('N', 1, true);
        s.Hasta(36000);
        s.EsperarLuz(10150, "N", "RV");
        s.EsperarLuz(30150, "N", "VA");
        s.EsperarAmarillo(30150, "N", "NORMAL", "MAXIMO");
        s.EsperarLuz(33150, "N", "AR");
        s.EsperarVerdes((10150, "N", "NORMAL"), (34150, "N", "NORMAL"));
        Assert.Empty(s.Fallas);
    }

    [Fact]
    public void SinDeteccionElVerdeTerminaAlMinimoYPasaAlQueEspera()
    {
        var s = new SimuladorMotor(sim =>
        {
            sim.Vehiculo('N', 1, true);
            sim.Vehiculo('E', 1, true);
        });
        s.Hasta(6800);
        s.Vehiculo('N', 1, false);
        s.Hasta(17000);
        s.EsperarLuz(11800, "N", "VA");
        s.EsperarAmarillo(11800, "N", "NORMAL", "SIN_DEMANDA");
        s.EsperarVerdes((5800, "N", "NORMAL"), (15800, "E", "NORMAL"));
        Assert.Empty(s.Fallas);
    }

    [Fact]
    public void TurnoManualParaOtroAccesoRespetaElVerdeMinimo()
    {
        var s = new SimuladorMotor(sim =>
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
        s.EsperarLuz(23800, "E", "VA");
        s.EsperarAmarillo(11800, "N", "NORMAL", "MANUAL");
        s.EsperarAmarillo(23800, "E", "MANUAL", "MANUAL");
        s.EsperarEstado(12001, "manual", "E");
        s.EsperarEstado(24001, "manual", "-");
        Assert.Empty(s.Fallas);
    }

    [Fact]
    public void TurnoManualParaElAccesoEnVerdeLoConvierteSinPasarPorRojo()
    {
        var s = new SimuladorMotor(sim => sim.Vehiculo('N', 1, true));
        s.Hasta(8800);
        s.Enviar("M,N");
        s.Hasta(20000);
        s.EsperarVerdes((5800, "N", "NORMAL"), (8801, "N", "MANUAL"));
        s.EsperarLuz(16801, "N", "VA");
        Assert.Empty(s.Fallas);
    }

    [Fact]
    public void TurnoManualRechazaFormatoInvalidoAccesoSinVehiculosYOtroEnCurso()
    {
        var s = new SimuladorMotor(sim => sim.Vehiculo('N', 1, true));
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
        Assert.Empty(s.Fallas);
    }

    [Fact]
    public void TurnoManualSeDescartaSinDemandaYExigeCincoSegundosEntreOrdenes()
    {
        var s = new SimuladorMotor(sim =>
        {
            sim.Vehiculo('N', 1, true);
            sim.Vehiculo('E', 1, true);
        });
        s.Hasta(11300);
        s.Enviar("M,E");
        s.Hasta(11400);
        s.Vehiculo('E', 1, false);
        s.Hasta(14000);
        s.Vehiculo('S', 1, true);
        s.Hasta(16000);
        s.Enviar("M,S");
        s.Hasta(16400);
        s.Enviar("M,S");
        s.Hasta(30000);
        s.EsperarRespuestas(
            ("M,E", true, "Turno manual aceptado"),
            ("M,S", false, "Espere 5 s entre ordenes manuales"),
            ("M,S", true, "Turno manual aceptado"));
        s.EsperarVerdes((5800, "N", "NORMAL"), (15800, "N", "NORMAL"), (25800, "S", "MANUAL"));
        s.EsperarLuz(21800, "N", "VA");
        Assert.Empty(s.Fallas);
    }

    [Fact]
    public void EmergenciaCortaElVerdeActualConAmarilloYDespeje()
    {
        var s = new SimuladorMotor(sim => sim.Vehiculo('N', 1, true));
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
        s.EsperarLuz(20801, "O", "VA");
        s.EsperarAmarillo(6801, "N", "NORMAL", "EMERGENCIA");
        s.EsperarAmarillo(20801, "O", "EMERGENCIA", "EMERGENCIA");
        s.EsperarEstado(8001, "emerg", "O");
        s.EsperarEstado(21001, "emerg", "-");
        Assert.Empty(s.Fallas);
    }

    [Fact]
    public void CancelarDuranteElVerdeDeEmergenciaPasaAAmarillo()
    {
        var s = new SimuladorMotor(sim => sim.Vehiculo('N', 1, true));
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
        Assert.Empty(s.Fallas);
    }

    [Fact]
    public void CancelarAntesDelVerdeDescartaLaEmergencia()
    {
        var s = new SimuladorMotor(sim => sim.Vehiculo('N', 1, true));
        s.Hasta(6800);
        s.Enviar("E,O");
        s.Hasta(7000);
        s.Enviar("C");
        s.Hasta(14000);
        s.EsperarRespuestas(("E,O", true, "Emergencia aceptada"), ("C", true, "Emergencia cancelada"));
        s.EsperarVerdes((5800, "N", "NORMAL"), (10801, "N", "NORMAL"));
        Assert.Empty(s.Fallas);
    }

    [Fact]
    public void EmergenciaParaElAccesoEnVerdeDuplicadosYManualBloqueado()
    {
        var s = new SimuladorMotor(sim => sim.Vehiculo('N', 1, true));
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
        Assert.Empty(s.Fallas);
    }

    [Fact]
    public void EmergenciaDescartaUnTurnoManualPendiente()
    {
        var s = new SimuladorMotor(sim =>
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
        Assert.Empty(s.Fallas);
    }

    [Fact]
    public void EmergenciaCortaUnTurnoManualEnVerde()
    {
        var s = new SimuladorMotor(sim =>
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
        Assert.Empty(s.Fallas);
    }

    [Fact]
    public void ElComandoTValidaLimitesYCambiaLosTiempos()
    {
        var s = new SimuladorMotor();
        s.Hasta(6000);
        foreach (string comando in new[] { "T,AMA,1000", "T,AMA,2000", "T,VMIN,30000", "T,VMAX,5000", "T,VMAX,10000",
                                           "T,XYZ,100", "T,VMIN", "T,VMIN,abc", "T,,100", "T,VMIN,1234567", "t,des,500", "K" })
        {
            s.Enviar(comando);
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
        var configuracion = s.Mensajes.Select(m => m.Mensaje).OfType<MensajeConfiguracion>().Single();
        s.Esperar(EscritorMensajes.AJson(configuracion) ==
                  "{\"tipo\":\"config\",\"VMIN\":6000,\"VMAX\":10000,\"EXT\":2000,\"AMA\":2000,\"DES\":500,\"MAN\":8000,\"EMG\":10000}",
                  "config inesperada");
        s.EsperarLuz(8150, "N", "RV");
        s.EsperarLuz(18150, "N", "VA");
        s.EsperarLuz(20150, "N", "AR");
        s.EsperarVerdes((8150, "N", "NORMAL"), (20650, "N", "NORMAL"));
        Assert.Empty(s.Fallas);
    }

    [Fact]
    public void LosComandosAceptanMinusculasYRechazanLosLargosYDesconocidos()
    {
        var s = new SimuladorMotor(sim => sim.Vehiculo('N', 1, true));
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
        s.Esperar(s.CampoEstado(6001, "tipo") == "estado", "el comando ? no respondió con estado");
        Assert.Empty(s.Fallas);
    }

    [Fact]
    public void ElOrdenDeDesempateSePuedeCambiar()
    {
        // Para la intersección B (Fase 6): el orden de desempate es configurable.
        var motor = new Semaforos_Inteligentes.Web.Services.Motor.MotorInterseccion("OESN");
        foreach (var acceso in new[] { Orientacion.Norte, Orientacion.Oeste })
        {
            motor.EstablecerPresencia(acceso, 1, true);
        }
        motor.Iniciar(0);
        motor.Avanzar(1000);   // termina el despeje inicial
        Assert.Equal(Orientacion.Oeste, motor.Activo);
    }

    [Fact]
    public void ElOrdenDeDesempateSeCambiaEnMarchaSinTocarLasLuces()
    {
        // Fase 7C: el administrador cambia DESEMPATE y B lo usa sin reiniciarse.
        var s = new SimuladorMotor();
        s.Hasta(6000);                          // reposo: nadie pide paso
        s.Motor.CambiarDesempate("SNEO");
        s.Vehiculo('N', 1, true);
        s.Vehiculo('S', 1, true);               // llegan juntos: los separa el desempate
        s.Hasta(9000);

        Assert.Equal("SNEO", s.Motor.OrdenDesempate);
        s.EsperarVerdes((6150, "S", "NORMAL"));
        Assert.Throws<ArgumentException>(() => s.Motor.CambiarDesempate("NNSE"));
        Assert.Throws<ArgumentException>(() => s.Motor.CambiarDesempate("NSEX"));
        Assert.Equal("SNEO", s.Motor.OrdenDesempate);   // un orden inválido no cambia nada
        Assert.Empty(s.Fallas);
    }
}
