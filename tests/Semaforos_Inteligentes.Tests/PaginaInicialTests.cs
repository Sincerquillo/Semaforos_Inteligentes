using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Semaforos_Inteligentes.Web.Services.Arduino;

namespace Semaforos_Inteligentes.Tests;

// La aplicación arranca en memoria (sin navegador, sin puerto USB y con una base en memoria).
public class PaginaInicialTests : IClassFixture<FabricaAplicacion>
{
    private readonly FabricaAplicacion _fabrica;

    public PaginaInicialTests(FabricaAplicacion fabrica)
    {
        _fabrica = fabrica;
    }

    [Fact]
    public async Task SinSesionLaPaginaInicialLlevaAlInicioDeSesion()
    {
        using var cliente = _fabrica.Cliente();

        var respuesta = await cliente.GetAsync("/", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Contains("/Cuenta/IniciarSesion", respuesta.Headers.Location!.ToString());
    }

    [Fact]
    public async Task ConSesionLaPaginaInicialRespondeEnEspanol()
    {
        using var cliente = await _fabrica.ClienteConSesionAsync("visor");

        string html = await cliente.GetStringAsync("/", TestContext.Current.CancellationToken);

        Assert.Contains("<html lang=\"es\"", html);
        Assert.Contains("Mapa en vivo", html);   // desde la Fase 7 la página inicial es el mapa en vivo
        Assert.Contains("115200 baudios", html);
        Assert.Contains("id=\"usuario-actual\"", html);
    }

    [Fact]
    public async Task LaPaginaDeInicioDeSesionYSusEstilosNoExigenSesion()
    {
        using var cliente = _fabrica.Cliente();

        var pagina = await cliente.GetAsync("/Cuenta/IniciarSesion", TestContext.Current.CancellationToken);
        var estilos = await cliente.GetAsync("/css/site.css", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, pagina.StatusCode);
        Assert.Equal(HttpStatusCode.OK, estilos.StatusCode);
    }

    [Fact]
    public void AppsettingsUsaLaMismaVelocidadQueElFirmware()
    {
        var opciones = _fabrica.Services.GetRequiredService<IOptions<OpcionesArduino>>().Value;

        Assert.Equal(115200, opciones.Baudios);
        Assert.False(opciones.UsarEmulador);
    }
}
