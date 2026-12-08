using Semaforos_Inteligentes.Web.Entities;
using Semaforos_Inteligentes.Web.Services.Coordinacion;
using Semaforos_Inteligentes.Web.Services.Estado;

namespace Semaforos_Inteligentes.Tests;

// Fase 6: reglas de la coordinación A–B, tal como las confirmó el equipo el 2026-12-05.
// Se prueban con estados armados a mano y una hora que avanza de a 250 ms, como el servicio.
public class ReglasCoordinacionTests
{
    private const int Norte = (int)Orientacion.Norte;
    private const int Este = (int)Orientacion.Este;
    private const int Oeste = (int)Orientacion.Oeste;

    private static readonly DateTime T0 = new(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc);

    /// <summary>Ocupación (0 a 3) y luz de cada acceso de A y de B, y una hora que avanza de a 250 ms.</summary>
    private sealed class Prueba
    {
        public ReglasCoordinacion Reglas { get; } = new();
        public DateTime Ahora { get; private set; } = T0;
        public List<EventoDecidido> Eventos { get; } = [];
        public ResultadoCoordinacion Ultimo { get; private set; } = null!;

        public int[] A { get; } = [0, 0, 0, 0];
        public int[] B { get; } = [0, 0, 0, 0];
        public string[] LucesA { get; } = ["Rojo", "Rojo", "Rojo", "Rojo"];
        public string[] LucesB { get; } = ["Rojo", "Rojo", "Rojo", "Rojo"];
        public bool CoordinacionEnA { get; init; } = true;
        public bool ADisponible { get; set; } = true;
        public string? EmergenciaB { get; set; }

        public void Paso()
        {
            Ultimo = Reglas.Evaluar(Ahora,
                Vista("A", A, LucesA, CoordinacionEnA, null, ADisponible),
                Vista("B", B, LucesB, true, EmergenciaB, true));
            Eventos.AddRange(Ultimo.Eventos);
        }

        /// <summary>Avanza de a 250 ms hasta esos segundos desde el inicio.</summary>
        public void Hasta(double segundos)
        {
            while (Ahora < T0.AddSeconds(segundos))
            {
                Ahora = Ahora.AddMilliseconds(250);
                Paso();
            }
        }
    }

    private static VistaInterseccion Vista(string interseccion, int[] ocupacion, string[] luces, bool conCoordinacion,
        string? emergencia, bool actualizada)
    {
        string[] nombres = ["Norte", "Sur", "Este", "Oeste"];
        var accesos = Enumerable.Range(0, 4)
            .Select(i => new VistaAcceso(nombres[i], luces[i], [ocupacion[i] >= 1, ocupacion[i] >= 2, ocupacion[i] >= 3], ocupacion[i]))
            .ToArray();
        var controlador = new VistaControlador("Reposo", null, "Normal", 0, accesos, [], emergencia, null,
            conCoordinacion ? new VistaCoordinacionControlador(false, []) : null);
        return new VistaInterseccion(interseccion, interseccion == "B" ? "Simulado" : "Emulado",
            actualizada ? "Conectado" : "SinConexion", "", actualizada, T0,
            actualizada ? controlador : null, new VistaParametros("Sincronizados", null), 0);
    }

    // ------------------------------------------------------------------
    // Corredor Este–Oeste
    // ------------------------------------------------------------------

    [Fact]
    public void ElCorredorSeActivaConLosSeisSensoresDeUnSentidoLlenosCuatroSegundos()
    {
        var p = new Prueba();
        p.A[Oeste] = 3;                        // hacia el este: Oeste de A y Oeste de B
        p.B[Oeste] = 3;
        p.Paso();
        p.Hasta(3.75);
        Assert.False(p.Ultimo.ParaA.Corredor);

        p.Hasta(4);

        Assert.True(p.Ultimo.ParaA.Corredor);
        Assert.True(p.Ultimo.ParaB.Corredor);
        Assert.Equal("Corredor", p.Ultimo.Vista.Estado);
        var evento = Assert.Single(p.Eventos);
        Assert.Equal(TipoEventoCoordinacion.CorredorActivado, evento.Tipo);
        Assert.Null(evento.Acceso);
        Assert.Equal("Sentido Oeste → Este: los 6 sensores (Oeste de A y Oeste de B) llenos durante 4 s.", evento.Motivo);
    }

    [Fact]
    public void SiUnoDeLosSeisSensoresSeLiberaElTiempoEmpiezaDeNuevo()
    {
        var p = new Prueba();
        p.B[Este] = 3;                         // hacia el oeste: Este de B y Este de A
        p.A[Este] = 3;
        p.Paso();
        p.Hasta(3);
        p.A[Este] = 2;                         // el S3 del Este de A se libera
        p.Hasta(3.25);
        p.A[Este] = 3;                         // se vuelve a llenar en 3,5 s
        p.Hasta(7.25);
        Assert.False(p.Ultimo.ParaA.Corredor);

        p.Hasta(7.5);

        Assert.True(p.Ultimo.ParaB.Corredor);
        Assert.Contains("Sentido Este → Oeste", p.Eventos.Single().Motivo);
    }

    [Fact]
    public void ConCincoDeLosSeisSensoresNoHayCorredor()
    {
        var p = new Prueba();
        p.A[Oeste] = 3;
        p.B[Oeste] = 2;
        p.Paso();
        p.Hasta(30);

        Assert.True(p.Ultimo.ParaA.EsNormal);
        Assert.Equal(5, p.Ultimo.Vista.Sentidos[0].SensoresActivos);
        Assert.Empty(p.Eventos);
    }

    [Fact]
    public void ElCorredorTerminaCuandoEsteYOesteQuedanSinVehiculos()
    {
        var p = new Prueba();
        p.A[Oeste] = 3;
        p.B[Oeste] = 3;
        p.Paso();
        p.Hasta(4);                            // activo desde 4 s
        p.A[Oeste] = 0;                        // ya pasaron todos
        p.B[Oeste] = 0;
        p.Hasta(9.75);
        Assert.True(p.Ultimo.ParaA.Corredor);  // dura al menos el verde mínimo (6 s)

        p.Hasta(10);

        Assert.False(p.Ultimo.ParaA.Corredor);
        Assert.False(p.Ultimo.ParaB.Corredor);
        Assert.Equal(TipoEventoCoordinacion.CorredorDesactivado, p.Eventos.Last().Tipo);
        Assert.Equal("Este y Oeste quedaron sin vehículos en A y en B.", p.Eventos.Last().Motivo);
    }

    [Fact]
    public void ALos35SegundosConVehiculosEnNorteOSurTerminaYNoVuelveHastaAtenderlos()
    {
        var p = new Prueba();
        p.A[Oeste] = 3;
        p.B[Oeste] = 3;
        p.Paso();
        p.Hasta(4);                            // activo desde 4 s
        p.A[Norte] = 1;                        // llega un vehículo al Norte de A
        p.Hasta(38.75);
        Assert.True(p.Ultimo.ParaA.Corredor);

        p.Hasta(39);                           // 35 s desde la activación

        Assert.False(p.Ultimo.ParaA.Corredor);
        Assert.Equal("Llegó al máximo de 35 s con vehículos esperando en Norte de A.", p.Eventos.Last().Motivo);

        p.Hasta(60);                           // los 6 sensores siguen llenos, pero el Norte de A no tuvo su verde
        Assert.False(p.Ultimo.ParaA.Corredor);
        Assert.Equal(new[] { "Norte de A" }, p.Ultimo.Vista.EsperandoNorteSur);

        p.LucesA[Norte] = "Verde";             // A atiende al Norte
        p.Hasta(60.25);
        Assert.True(p.Ultimo.ParaA.Corredor);  // vuelve enseguida: los 6 sensores llevan más de 4 s llenos
        Assert.Empty(p.Ultimo.Vista.EsperandoNorteSur);
    }

    [Fact]
    public void SinVehiculosEnNorteNiSurElCorredorSigueDespuesDe35Segundos()
    {
        var p = new Prueba();
        p.A[Este] = 3;
        p.B[Este] = 3;
        p.Paso();
        p.Hasta(60);

        Assert.True(p.Ultimo.ParaA.Corredor);
        Assert.Single(p.Eventos);
    }

    [Fact]
    public void UnaEmergenciaCortaElCorredorYNoLoDejaVolverMientrasDure()
    {
        var p = new Prueba();
        p.A[Oeste] = 3;
        p.B[Oeste] = 3;
        p.Paso();
        p.Hasta(5);
        p.EmergenciaB = "Norte";

        p.Hasta(5.25);
        Assert.False(p.Ultimo.ParaB.Corredor);
        Assert.Equal("Hay una emergencia en curso: el corredor se corta para atenderla.", p.Eventos.Last().Motivo);

        p.Hasta(20);
        Assert.False(p.Ultimo.ParaA.Corredor);
        p.EmergenciaB = null;
        p.Hasta(20.25);
        Assert.True(p.Ultimo.ParaA.Corredor);
    }

    [Fact]
    public void SinDatosActualizadosDeANoHayCoordinacion()
    {
        var p = new Prueba();
        p.A[Oeste] = 3;
        p.B[Oeste] = 3;
        p.Paso();
        p.Hasta(5);                            // corredor activo
        p.ADisponible = false;

        p.Hasta(5.25);

        Assert.True(p.Ultimo.ParaA.EsNormal);
        Assert.True(p.Ultimo.ParaB.EsNormal);
        Assert.Equal("SinDatos", p.Ultimo.Vista.Estado);
        Assert.Equal("No hay datos actualizados de A. El corredor se desactiva.", p.Eventos.Last().Motivo);
    }

    [Fact]
    public void SiANoAceptaElComandoElCorredorSeAplicaSoloEnB()
    {
        var p = new Prueba { CoordinacionEnA = false };
        p.A[Oeste] = 3;
        p.B[Oeste] = 3;
        p.Paso();
        p.Hasta(4);

        Assert.True(p.Ultimo.ParaB.Corredor);
        Assert.False(p.Ultimo.Vista.CoordinacionEnA);
        Assert.EndsWith("Solo se aplica en B: A no acepta el comando de coordinación (firmware anterior a la Fase 6B).", p.Eventos.Single().Motivo);
    }

    // ------------------------------------------------------------------
    // Retención hacia la vía receptora
    // ------------------------------------------------------------------

    [Fact]
    public void ConElOesteDeBLlenoTresSegundosSeRetieneElOesteDeAHastaQueMejore()
    {
        var p = new Prueba();
        p.B[Oeste] = 3;                        // la vía receptora de lo que sale de A hacia el este
        p.Paso();
        p.Hasta(2.75);
        Assert.True(p.Ultimo.ParaA.EsNormal);

        p.Hasta(3);

        Assert.Equal(new[] { Orientacion.Oeste }, p.Ultimo.ParaA.Retenidos);
        Assert.True(p.Ultimo.ParaB.EsNormal);
        Assert.Equal("Retencion", p.Ultimo.Vista.Estado);
        var inicio = Assert.Single(p.Eventos);
        Assert.Equal((TipoEventoCoordinacion.RetencionIniciada, "A", (Orientacion?)Orientacion.Oeste),
            (inicio.Tipo, inicio.Interseccion, inicio.Acceso));
        Assert.Equal("La vía receptora (Oeste de B) está llena: sus 3 sensores activos durante 3 s.", inicio.Motivo);

        p.B[Oeste] = 2;                        // la vía receptora mejora
        p.Hasta(3.25);

        Assert.True(p.Ultimo.ParaA.EsNormal);
        Assert.Equal(TipoEventoCoordinacion.RetencionFinalizada, p.Eventos.Last().Tipo);
        Assert.Equal("La vía receptora (Oeste de B) ya no está llena.", p.Eventos.Last().Motivo);
    }

    [Fact]
    public void ConElEsteDeALlenoSeRetieneElEsteDeBAunqueANoAcepteElComando()
    {
        var p = new Prueba { CoordinacionEnA = false };
        p.A[Este] = 3;                         // retiene al Este de B (se aplica en B)
        p.B[Oeste] = 3;                        // retendría al Oeste de A, pero A no acepta el comando
        p.Paso();
        p.Hasta(10);

        Assert.Equal(new[] { Orientacion.Este }, p.Ultimo.ParaB.Retenidos);
        Assert.True(p.Ultimo.ParaA.EsNormal);
        var evento = Assert.Single(p.Eventos);
        Assert.Equal(("B", (Orientacion?)Orientacion.Este), (evento.Interseccion, evento.Acceso));
    }

    [Fact]
    public void LaRetencionDuraComoMaximo20SegundosDeEsperaYDespuesElAccesoPasa()
    {
        var p = new Prueba();
        p.B[Oeste] = 3;                        // la vía receptora sigue llena todo el tiempo
        p.Paso();
        p.Hasta(30);                           // Oeste de A retenido, pero sin vehículos: no cuenta
        Assert.Equal(new[] { Orientacion.Oeste }, p.Ultimo.ParaA.Retenidos);

        p.A[Oeste] = 1;                        // llega un vehículo y espera en rojo desde 30,25 s
        p.Hasta(50);
        Assert.Equal(new[] { Orientacion.Oeste }, p.Ultimo.ParaA.Retenidos);

        p.Hasta(50.25);                        // 20 s de espera
        Assert.True(p.Ultimo.ParaA.EsNormal);
        Assert.Equal("Llegó al máximo de 20 s de espera: el acceso se libera aunque la vía receptora siga llena.",
            p.Eventos.Last().Motivo);

        p.Hasta(60);                           // no se vuelve a retener mientras espera su verde
        Assert.True(p.Ultimo.ParaA.EsNormal);

        p.LucesA[Oeste] = "Verde";             // recibe su verde
        p.Hasta(60.25);
        Assert.Equal(new[] { Orientacion.Oeste }, p.Ultimo.ParaA.Retenidos);   // la vía sigue llena: otra vez retenido
    }

    [Fact]
    public void SiElAccesoRetenidoTambienSeLlenaNoSeRetieneYSeEsperaElCorredor()
    {
        // Decisión del 2026-12-06: con los 6 sensores del sentido llenos, lo resuelve el corredor.
        var p = new Prueba();
        p.B[Oeste] = 3;
        p.A[Oeste] = 1;
        p.Paso();
        p.Hasta(3);                            // Oeste de A retenido
        Assert.Equal(new[] { Orientacion.Oeste }, p.Ultimo.ParaA.Retenidos);

        p.A[Oeste] = 3;                        // el Oeste de A también se llena (desde 3,25 s)
        p.Hasta(3.25);
        Assert.True(p.Ultimo.ParaA.EsNormal);
        Assert.Equal("Oeste de A también está lleno: es tránsito denso y se espera el corredor Este–Oeste.",
            p.Eventos.Last().Motivo);

        p.Hasta(7);
        Assert.False(p.Ultimo.ParaA.Corredor);
        p.Hasta(7.25);                         // 4 s con los 6 sensores llenos
        Assert.True(p.Ultimo.ParaA.Corredor);
        Assert.Equal(new[] { TipoEventoCoordinacion.RetencionIniciada, TipoEventoCoordinacion.RetencionFinalizada,
            TipoEventoCoordinacion.CorredorActivado }, p.Eventos.Select(e => e.Tipo));
    }

    [Fact]
    public void ConElCorredorActivoNoHayRetenciones()
    {
        var p = new Prueba();
        p.B[Oeste] = 3;                        // retiene al Oeste de A (con un vehículo esperando)
        p.A[Oeste] = 1;
        p.Paso();
        p.Hasta(3);
        Assert.Equal(new[] { Orientacion.Oeste }, p.Ultimo.ParaA.Retenidos);

        p.A[Este] = 3;                         // desde 3,25 s, el sentido Este → Oeste está congestionado
        p.B[Este] = 3;
        p.Hasta(7.25);

        Assert.True(p.Ultimo.ParaA.Corredor);
        Assert.Empty(p.Ultimo.ParaA.Retenidos);
        Assert.Empty(p.Ultimo.Vista.Retenciones);
        Assert.Equal(TipoEventoCoordinacion.RetencionFinalizada, p.Eventos.Last().Tipo);
        Assert.Equal("Se activó el corredor Este–Oeste: no hay retenciones mientras dure.", p.Eventos.Last().Motivo);

        p.Hasta(20);                           // la vía receptora sigue llena, pero el corredor sigue activo
        Assert.Empty(p.Ultimo.ParaA.Retenidos);
    }

    [Fact]
    public void LosParametrosGuardadosCambianLosTiempos()
    {
        var p = new Prueba();
        p.Reglas.Parametros = ParametrosCoordinacion.Desde(new Dictionary<string, string> { ["CORACT"] = "1000", ["CORMAX"] = "abc" });
        p.A[Oeste] = 3;
        p.B[Oeste] = 3;
        p.Paso();
        p.Hasta(1);

        Assert.True(p.Ultimo.ParaA.Corredor);
        Assert.Equal(35000, p.Reglas.Parametros.MaximoCorredorMs);   // un valor que no es un número queda por defecto
    }
}
