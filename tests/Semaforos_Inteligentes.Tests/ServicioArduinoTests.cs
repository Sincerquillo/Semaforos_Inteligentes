using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging.Abstractions;
using Semaforos_Inteligentes.Web.Entities;
using Semaforos_Inteligentes.Web.Services.Arduino;
using Semaforos_Inteligentes.Web.Services.Arduino.Protocolo;
using Semaforos_Inteligentes.Web.Services.Estado;
using Semaforos_Inteligentes.Web.Services.Registro;

namespace Semaforos_Inteligentes.Tests;

// Pruebas del servicio que conversa con el controlador. Usan el emulador (sin
// tráfico, para que sean repetibles) o un controlador "de guion"; nunca un puerto real.
public class ServicioArduinoTests
{
    private static readonly TimeSpan Maximo = TimeSpan.FromSeconds(6);

    private sealed record Prueba(ServicioArduino Servicio, EstadoIntersecciones Estado, ColaEventos Cola);

    private static Prueba Crear(IFabricaConexiones fabrica, OpcionesArduino? opciones = null, IProveedorParametros? parametros = null)
    {
        var estado = new EstadoIntersecciones(TimeProvider.System);
        var cola = new ColaEventos();
        var servicio = new ServicioArduino(
            fabrica,
            new MonitorOpciones<OpcionesArduino>(opciones ?? new OpcionesArduino { IntervaloReconexionMs = 100 }),
            estado,
            cola,
            parametros ?? new ProveedorParametrosFalso(ProveedorParametrosFalso.PorDefecto),
            TimeProvider.System,
            NullLogger<ServicioArduino>.Instance);
        return new Prueba(servicio, estado, cola);
    }

    private static FabricaConexionesFalsa Emulador() => new(() => new ConexionEmulada(llegadasPorMinuto: 0));

    private static async Task ConServicioAsync(Prueba prueba, Func<Task> pasos)
    {
        await prueba.Servicio.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            await pasos();
        }
        finally
        {
            await prueba.Servicio.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task ConElEmuladorSeConectaYLeReenviaLosTiemposGuardados()
    {
        var guardados = new Dictionary<ParametroTiempo, int>(ProveedorParametrosFalso.PorDefecto) { [ParametroTiempo.VMAX] = 15000 };
        var prueba = Crear(Emulador(), parametros: new ProveedorParametrosFalso(guardados));

        await ConServicioAsync(prueba, async () =>
        {
            Assert.True(await Esperar.HastaAsync(
                () => prueba.Estado.ObtenerA().Parametros.Sincronizacion == "Sincronizados", Maximo));
            var vista = prueba.Estado.ObtenerA();
            Assert.Equal("Emulado", vista.Origen);
            Assert.Equal(15000, vista.Parametros.Vigentes!["VMAX"]);
            Assert.True(await Esperar.HastaAsync(() => prueba.Estado.ObtenerA().DatosActualizados, Maximo));
        });
    }

    [Fact]
    public async Task UnTurnoManualSinVehiculosLoRechazaElControlador()
    {
        var prueba = Crear(Emulador());

        await ConServicioAsync(prueba, async () =>
        {
            Assert.True(await Esperar.HastaAsync(() => prueba.Estado.ControladorListo, Maximo));
            var resultado = await prueba.Servicio.EnviarAsync(ComandoControlador.TurnoManual(Orientacion.Norte),
                TestContext.Current.CancellationToken);

            Assert.Equal(EstadoResultado.Rechazado, resultado.Estado);
            Assert.Equal("Sin vehiculos detectados en N", resultado.Mensaje);
        });
    }

    [Fact]
    public async Task UnaEmergenciaSeAtiendeYSusCambiosVanALaColaComoEmulados()
    {
        var prueba = Crear(Emulador());

        await ConServicioAsync(prueba, async () =>
        {
            Assert.True(await Esperar.HastaAsync(() => prueba.Estado.ControladorListo, Maximo));
            var resultado = await prueba.Servicio.EnviarAsync(ComandoControlador.Emergencia(Orientacion.Oeste),
                TestContext.Current.CancellationToken);
            Assert.Equal(EstadoResultado.Aceptado, resultado.Estado);

            Assert.True(await Esperar.HastaAsync(() =>
                prueba.Estado.ObtenerA().Controlador is { Turno: "Emergencia", Activo: "Oeste" }, Maximo));

            var eventos = new List<RegistroEvento>();
            while (prueba.Cola.Lector.TryRead(out var evento))
            {
                eventos.Add(evento);
            }
            Assert.Contains(eventos, e => e is RegistroLuz { Acceso: Orientacion.Oeste, De: ColorSemaforo.Rojo, A: ColorSemaforo.Verde, Origen: OrigenDatos.Emulado });
            Assert.Contains(eventos, e => e is RegistroFase { Fase: FaseControlador.Verde, Turno: TurnoControlador.Emergencia });
        });
    }

    [Fact]
    public async Task SinPuertoConfiguradoNoSeEnviaNada()
    {
        var prueba = Crear(new FabricaConexionesFalsa(() => null));

        await ConServicioAsync(prueba, async () =>
        {
            Assert.True(await Esperar.HastaAsync(() => prueba.Estado.ObtenerA().Conexion == "PuertoSinConfigurar", Maximo));
            var resultado = await prueba.Servicio.EnviarAsync(ComandoControlador.PedirEstado(), TestContext.Current.CancellationToken);

            Assert.Equal(EstadoResultado.SinConexion, resultado.Estado);
            Assert.Null(prueba.Estado.ObtenerA().Controlador);
        });
    }

    [Fact]
    public async Task SiElControladorDejaDeEnviarDatosSeVuelveAConectar()
    {
        var fabrica = new FabricaConexionesFalsa(() => new ConexionGuionada());
        var prueba = Crear(fabrica, new OpcionesArduino { SilencioMaximoMs = 200, IntervaloReconexionMs = 50 });

        await ConServicioAsync(prueba, async () =>
        {
            Assert.True(await Esperar.HastaAsync(() => fabrica.Creadas >= 2, Maximo));
        });
    }

    [Fact]
    public async Task SiSeCortaLaConexionDejaDeMostrarLucesYReintenta()
    {
        var primera = new ConexionGuionada();
        primera.Enviar(LineasFirmware.Inicio, LineasFirmware.EstadoReposo);
        var conexiones = new Queue<IConexionControlador>([primera]);
        var fabrica = new FabricaConexionesFalsa(() => conexiones.Count > 0 ? conexiones.Dequeue() : null);
        var prueba = Crear(fabrica, parametros: new ProveedorParametrosFalso(null),
            opciones: new OpcionesArduino { EsperaRespuestaMs = 100, IntervaloReconexionMs = 50 });

        await ConServicioAsync(prueba, async () =>
        {
            Assert.True(await Esperar.HastaAsync(() => prueba.Estado.ObtenerA().DatosActualizados, Maximo));
            primera.Cortar();

            Assert.True(await Esperar.HastaAsync(() => fabrica.Creadas >= 2, Maximo));
            Assert.Null(prueba.Estado.ObtenerA().Controlador);
        });
    }

    [Fact]
    public async Task LasLineasInvalidasSeDescartanSinCortarLaConexion()
    {
        var conexion = new ConexionGuionada();
        conexion.Enviar("basura del reinicio", "{\"tipo\":\"luz\",\"ms\":1", LineasFirmware.Inicio, LineasFirmware.EstadoReposo);
        var prueba = Crear(new FabricaConexionesFalsa(() => conexion), parametros: new ProveedorParametrosFalso(null),
            opciones: new OpcionesArduino { EsperaRespuestaMs = 100 });

        await ConServicioAsync(prueba, async () =>
        {
            Assert.True(await Esperar.HastaAsync(() => prueba.Estado.ObtenerA().DatosActualizados, Maximo));
            Assert.Equal(2, prueba.Estado.ObtenerA().LineasDescartadas);
        });
    }

    [Fact]
    public async Task SiElControladorNoRespondeElComandoQuedaSinRespuesta()
    {
        var conexion = new ConexionGuionada();
        conexion.Enviar(LineasFirmware.Inicio, LineasFirmware.EstadoReposo);
        var prueba = Crear(new FabricaConexionesFalsa(() => conexion), parametros: new ProveedorParametrosFalso(null),
            opciones: new OpcionesArduino { EsperaRespuestaMs = 200 });

        await ConServicioAsync(prueba, async () =>
        {
            Assert.True(await Esperar.HastaAsync(() => prueba.Estado.ControladorListo, Maximo));
            var resultado = await prueba.Servicio.EnviarAsync(ComandoControlador.TurnoManual(Orientacion.Norte),
                TestContext.Current.CancellationToken);

            Assert.Equal(EstadoResultado.SinRespuesta, resultado.Estado);
        });
    }

    [Fact]
    public async Task SoloSeEscribenComandosDelProtocolo()
    {
        // Responde "ok" a todo, como un controlador que acepta.
        var conexion = new ConexionGuionada(linea =>
            [$"{{\"tipo\":\"resp\",\"cmd\":\"{linea}\",\"ok\":true,\"msg\":\"ok\"}}"]);
        conexion.Enviar(LineasFirmware.Inicio, LineasFirmware.EstadoReposo);
        var prueba = Crear(new FabricaConexionesFalsa(() => conexion), opciones: new OpcionesArduino { EsperaRespuestaMs = 200 });

        await ConServicioAsync(prueba, async () =>
        {
            Assert.True(await Esperar.HastaAsync(() => prueba.Estado.ControladorListo, Maximo));
            await prueba.Servicio.EnviarAsync(ComandoControlador.TurnoManual(Orientacion.Sur), TestContext.Current.CancellationToken);
            Assert.True(await Esperar.HastaAsync(() => conexion.Escritas.Contains("K"), Maximo));
        });

        var protocolo = new Regex(@"^(\?|K|C|[ME],[NSEO]|T,(VMIN|VMAX|EXT|AMA|DES|MAN|EMG),\d{1,6})$");
        Assert.All(conexion.Escritas, linea => Assert.Matches(protocolo, linea));
        Assert.Contains("M,S", conexion.Escritas);
        Assert.Contains("T,VMIN,6000", conexion.Escritas);
    }
}
