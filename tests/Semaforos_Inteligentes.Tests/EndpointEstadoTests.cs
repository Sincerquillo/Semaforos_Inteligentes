using System.Net;
using System.Net.Http.Json;
using Semaforos_Inteligentes.Web.Entities;
using Semaforos_Inteligentes.Web.Services.Estado;
using Semaforos_Inteligentes.Web.Services.Registro;

namespace Semaforos_Inteligentes.Tests;

// Condición de cierre de la Fase 4: con el emulador, el estado se ve en el endpoint
// JSON y los eventos llegan al registro (aquí, un almacén falso en lugar de la base).
// Desde la Fase 5 el endpoint exige una sesión (cualquier perfil).
public class EndpointEstadoTests
{
    [Fact]
    public async Task SinSesionElEndpointRespondeNoAutorizado()
    {
        await using var fabrica = new FabricaAplicacion();
        using var cliente = fabrica.Cliente();

        var respuesta = await cliente.GetAsync("/api/estado/a", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Fact]
    public async Task SinPuertoNiEmuladorElEstadoLoDiceYNoMuestraLuces()
    {
        await using var fabrica = new FabricaAplicacion();
        using var cliente = await fabrica.ClienteConSesionAsync("visor");

        var vista = await EsperarVistaAsync(cliente, v => v.Conexion == "PuertoSinConfigurar");

        Assert.False(vista.DatosActualizados);
        Assert.Null(vista.Controlador);
    }

    [Fact]
    public async Task ConElEmuladorElEstadoSeVeEnElEndpointYLosEventosSeRegistran()
    {
        await using var fabrica = new FabricaAplicacionConEmulador();
        using var cliente = await fabrica.ClienteConSesionAsync("visor");

        var vista = await EsperarVistaAsync(cliente, v => v.DatosActualizados && v.Parametros.Sincronizacion == "Sincronizados");

        Assert.Equal("Emulado", vista.Origen);
        Assert.Equal(4, vista.Controlador!.Accesos.Count);
        Assert.All(vista.Controlador.Accesos, acceso => Assert.Equal("Rojo", acceso.Luz));   // sin tráfico: Always-Red
        Assert.Equal(FabricaAplicacionConEmulador.VmaxGuardado, vista.Parametros.Vigentes!["VMAX"]);
        Assert.True(await Esperar.HastaAsync(
            () => fabrica.Almacen.Guardados.Any(e => e is RegistroFase { Fase: FaseControlador.Reposo, Origen: OrigenDatos.Emulado }),
            TimeSpan.FromSeconds(6)));
    }

    [Fact]
    public async Task ConElEmuladorLaPaginaMuestraElAviso()
    {
        await using var fabrica = new FabricaAplicacionConEmulador();
        using var cliente = await fabrica.ClienteConSesionAsync("visor");

        string html = await cliente.GetStringAsync("/", TestContext.Current.CancellationToken);

        Assert.Contains("id=\"aviso-emulador\"", html);
    }

    [Fact]
    public async Task SinEmuladorLaPaginaNoMuestraElAviso()
    {
        await using var fabrica = new FabricaAplicacion();
        using var cliente = await fabrica.ClienteConSesionAsync("visor");

        string html = await cliente.GetStringAsync("/", TestContext.Current.CancellationToken);

        Assert.DoesNotContain("id=\"aviso-emulador\"", html);
    }

    private static async Task<VistaInterseccion> EsperarVistaAsync(HttpClient cliente, Func<VistaInterseccion, bool> condicion)
    {
        VistaInterseccion? vista = null;
        var limite = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < limite)
        {
            vista = await cliente.GetFromJsonAsync<VistaInterseccion>("/api/estado/a", TestContext.Current.CancellationToken);
            if (vista is not null && condicion(vista))
            {
                return vista;
            }
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }
        Assert.Fail($"El estado no llegó a la condición esperada. Último estado: {vista}");
        return vista!;
    }
}
