using Semaforos_Inteligentes.Web.Entities;
using Semaforos_Inteligentes.Web.Services.Arduino;
using Semaforos_Inteligentes.Web.Services.Arduino.Protocolo;
using Semaforos_Inteligentes.Web.Services.Estado;
using Semaforos_Inteligentes.Web.Services.Simulacion;

namespace Semaforos_Inteligentes.Tests;

// Fase 6: escenarios del tráfico simulado (sección 7.1) y estado en memoria de B.
public class EscenariosTraficoTests
{
    private static readonly Orientacion[] Todos = Enum.GetValues<Orientacion>();

    private static int[] Vehiculos(GeneradorTrafico generador) => Todos.Select(generador.VehiculosEnFila).ToArray();

    [Fact]
    public void SinVehiculosSacaTodosYNoLlegaNinguno()
    {
        var generador = new GeneradorTrafico(30, semilla: 1);
        foreach (var acceso in Todos)
        {
            generador.Llenar(acceso, 3);
        }

        EscenariosTrafico.Aplicar(generador, new ConfiguracionTrafico(EscenarioTrafico.SinVehiculos, 15), "B");
        var rojo = Enumerable.Repeat(ColorSemaforo.Rojo, 4).ToArray();
        for (long ms = 0; ms <= 120_000; ms += 20)
        {
            generador.Avanzar(ms, rojo);
        }

        Assert.Equal(new[] { 0, 0, 0, 0 }, Vehiculos(generador));
    }

    [Fact]
    public void SolicitudesSimultaneasPoneDosVehiculosEnCadaAcceso()
    {
        var generador = new GeneradorTrafico(0);
        generador.Llenar(Orientacion.Norte, 5);

        EscenariosTrafico.Aplicar(generador, new ConfiguracionTrafico(EscenarioTrafico.SolicitudesSimultaneas, 2), "B");

        Assert.Equal(new[] { 2, 2, 2, 2 }, Vehiculos(generador));
    }

    [Fact]
    public void CongestionEsteOesteLlenaEsteYOeste()
    {
        var generador = new GeneradorTrafico(0);

        EscenariosTrafico.Aplicar(generador, new ConfiguracionTrafico(EscenarioTrafico.CongestionEsteOeste, 2), "A");

        Assert.Equal(new[] { 0, 0, 4, 4 }, Vehiculos(generador));
        Assert.True(generador.HayVehiculo(Orientacion.Este, 3));   // los 3 sensores ocupados
    }

    [Theory]
    [InlineData("B", Orientacion.Oeste)]   // recibe lo que sale de A hacia el este
    [InlineData("A", Orientacion.Este)]    // recibe lo que sale de B hacia el oeste
    public void ViaReceptoraLlenaLlenaElAccesoQueRecibeDeLaOtraInterseccion(string interseccion, Orientacion receptor)
    {
        var generador = new GeneradorTrafico(0);

        EscenariosTrafico.Aplicar(generador, new ConfiguracionTrafico(EscenarioTrafico.ViaReceptoraLlena, 2), interseccion);

        Assert.Equal(receptor, EscenariosTrafico.AccesoReceptor(interseccion));
        Assert.Equal(GeneradorTrafico.MaximoEnFila, generador.VehiculosEnFila(receptor));
        Assert.Equal(GeneradorTrafico.MaximoEnFila, Vehiculos(generador).Sum());
    }

    [Fact]
    public void ElControlDeTraficoEmpiezaConLaConfiguracionYCuentaLosCambios()
    {
        var control = new ControlTrafico(
            new MonitorOpciones<OpcionesArduino>(new OpcionesArduino { EmuladorLlegadasPorMinuto = 3 }),
            new MonitorOpciones<OpcionesSimulacion>(new OpcionesSimulacion { LlegadasPorMinutoB = 8 }));

        Assert.Equal((new ConfiguracionTrafico(EscenarioTrafico.Normal, 8), 0), control.Obtener("B"));
        Assert.Equal((new ConfiguracionTrafico(EscenarioTrafico.Normal, 3), 0), control.Obtener("A"));

        var anterior = control.Cambiar("B", new ConfiguracionTrafico(EscenarioTrafico.CongestionEsteOeste, 4));

        Assert.Equal(new ConfiguracionTrafico(EscenarioTrafico.Normal, 8), anterior);
        Assert.Equal((new ConfiguracionTrafico(EscenarioTrafico.CongestionEsteOeste, 4), 1), control.Obtener("B"));
        Assert.Equal(0, control.Obtener("A").Version);   // A no cambió
    }

    [Fact]
    public async Task ElEmuladorAplicaElEscenarioQueSeEligeParaA()
    {
        var cancelacion = TestContext.Current.CancellationToken;
        var control = new ControlTrafico(
            new MonitorOpciones<OpcionesArduino>(new OpcionesArduino { EmuladorLlegadasPorMinuto = 0 }),
            new MonitorOpciones<OpcionesSimulacion>(new OpcionesSimulacion()));
        control.Cambiar("A", new ConfiguracionTrafico(EscenarioTrafico.CongestionEsteOeste, 2));
        var fabrica = new FabricaConexiones(control);
        await using var conexion = Assert.IsType<ConexionEmulada>(
            fabrica.Crear(new OpcionesArduino { UsarEmulador = true, EmuladorLlegadasPorMinuto = 0 }, out _));

        await conexion.AbrirAsync(cancelacion);
        bool esteLleno = false;
        var limite = DateTime.UtcNow.AddSeconds(5);
        while (!esteLleno && DateTime.UtcNow < limite)
        {
            string linea = await conexion.LeerLineaAsync(cancelacion).WaitAsync(TimeSpan.FromSeconds(5), cancelacion);
            esteLleno = LectorMensajes.Interpretar(linea, out _) is MensajeSensor { Acceso: Orientacion.Este, Sensor: 3, Detecta: true };
        }

        Assert.True(esteLleno, "El emulador no aplicó «Congestión Este–Oeste»: el S3 del Este no se activó.");
    }

    [Fact]
    public void LaInterseccionBTieneSuPropioEstadoYSusVehiculosSoloSeVenConDatosActualizados()
    {
        var reloj = new RelojFalso();
        var estado = new EstadoIntersecciones(reloj);

        var inicial = estado.ObtenerB();
        Assert.Equal(("B", "Simulado", "Iniciando"), (inicial.Interseccion, inicial.Origen, inicial.Conexion));
        Assert.Null(inicial.Vehiculos);

        estado.B.MarcarConectando(OrigenDatos.Simulado, SimuladorInterseccionB.Descripcion);
        estado.B.MarcarConectado(SimuladorInterseccionB.Descripcion);
        estado.B.Aplicar((MensajeEstado)LectorMensajes.Interpretar(LineasFirmware.EstadoReposo, out _)!);
        estado.B.ActualizarVehiculos([1, 0, 2, 0]);

        Assert.Equal(new[] { 1, 0, 2, 0 }, estado.ObtenerB().Vehiculos);
        Assert.Equal("Iniciando", estado.ObtenerA().Conexion);   // A no se entera de B

        reloj.Avanzar(TimeSpan.FromSeconds(4));
        Assert.Null(estado.ObtenerB().Vehiculos);
        Assert.Null(estado.ObtenerB().Controlador);
    }
}
