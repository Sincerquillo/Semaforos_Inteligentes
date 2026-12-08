using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Semaforos_Inteligentes.Web.Entities;
using Semaforos_Inteligentes.Web.Services.Coordinacion;
using Semaforos_Inteligentes.Web.Services.Estado;
using Semaforos_Inteligentes.Web.Services.Simulacion;

namespace Semaforos_Inteligentes.Tests;

// Fase 7C (propuesta 7C-2): parámetros editables por el administrador. Se guardan con el
// usuario responsable y se aplican sin reiniciar: tiempos a A y B (comando T),
// coordinación desde la próxima vuelta y desempate solo en B (PC-14).
public class ParametrosTests
{
    private static async Task<HttpResponseMessage> GuardarAsync(HttpClient cliente, params (string Clave, string Valor)[] valores)
    {
        string token = await Sesion.TokenDeAsync(cliente, "/Administracion/Parametros");
        return await Sesion.EnviarAsync(cliente, "/Administracion/Parametros", token,
            valores.Select(v => ($"Valores[{v.Clave}]", v.Valor)).ToArray());
    }

    [Theory]
    [InlineData("operador")]
    [InlineData("visor")]
    [InlineData("solicitante")]
    public async Task SoloElAdministradorVeYCambiaLosParametros(string usuario)
    {
        await using var fabrica = new FabricaAplicacion();
        using var cliente = await fabrica.ClienteConSesionAsync(usuario);

        var pagina = await cliente.GetAsync("/Administracion/Parametros", TestContext.Current.CancellationToken);
        var cambio = await Sesion.EnviarAsync(cliente, "/Administracion/Parametros", await Sesion.TokenDeAsync(cliente, "/"),
            ("Valores[VMAX]", "25"));

        Assert.Equal(HttpStatusCode.Redirect, pagina.StatusCode);
        Assert.Contains("/Cuenta/AccesoDenegado", pagina.Headers.Location!.ToString());
        Assert.Equal(HttpStatusCode.Forbidden, cambio.StatusCode);
        Assert.Equal("20000", fabrica.EnBase(bd => bd.Parametros.Single(p => p.Clave == "VMAX").Valor));
    }

    [Fact]
    public async Task LaPantallaMuestraLosDoceParametrosEnSegundos()
    {
        await using var fabrica = new FabricaAplicacion();
        using var cliente = await fabrica.ClienteConSesionAsync("admin");

        string pagina = await Sesion.PaginaAsync(cliente, "/Administracion/Parametros");

        Assert.Contains("id=\"form-parametros\"", pagina);
        foreach (var clave in new[] { "VMIN", "VMAX", "EXT", "AMA", "DES", "MAN", "EMG", "CORACT", "CORMAX", "SATUR", "RETMAX", "DESEMPATE" })
        {
            Assert.Contains($"name=\"Valores[{clave}]\"", pagina);
        }
        Assert.Contains("id=\"valor-VMIN\" name=\"Valores[VMIN]\" value=\"6\"", pagina);
        Assert.Contains("id=\"valor-DESEMPATE\" name=\"Valores[DESEMPATE]\" value=\"NSEO\"", pagina);
        Assert.Contains("Solo cambia B", pagina);
    }

    [Fact]
    public async Task ElAdministradorCambiaParametrosQueSeRegistranYSeAplicanSinReiniciar()
    {
        await using var fabrica = new FabricaAplicacion();
        var estado = fabrica.Services.GetRequiredService<EstadoIntersecciones>();
        using var cliente = await fabrica.ClienteConSesionAsync("admin");
        Assert.True(await Esperar.HastaAsync(() => estado.ObtenerB().DatosActualizados, TimeSpan.FromSeconds(5)), "B no arrancó.");

        var respuesta = await GuardarAsync(cliente, ("VMAX", "25"), ("CORMAX", "40,5"), ("DESEMPATE", "sneo"), ("VMIN", "6"));
        string pagina = await Sesion.SeguirAsync(cliente, respuesta);

        Assert.Contains("Se guardaron 3 cambios.", pagina);           // VMIN no cambió
        var guardados = fabrica.EnBase(bd => bd.Parametros.AsNoTracking().ToDictionary(p => p.Clave));
        Assert.Equal("25000", guardados["VMAX"].Valor);
        Assert.Equal("40500", guardados["CORMAX"].Valor);
        Assert.Equal("SNEO", guardados["DESEMPATE"].Valor);
        Assert.Equal(fabrica.IdDe("admin"), guardados["VMAX"].ModificadoPorId);
        Assert.NotNull(guardados["VMAX"].FechaModificacionUtc);
        Assert.Null(guardados["VMIN"].ModificadoPorId);

        var cambios = fabrica.EnBase(bd => bd.CambiosConfiguracion.AsNoTracking()
            .Where(c => c.Categoria == CategoriaCambio.Parametro).ToList());
        Assert.Equal(3, cambios.Count);
        var vmax = cambios.Single(c => c.Elemento.StartsWith("VMAX"));
        Assert.Equal(("20 s", "25 s"), (vmax.ValorAnterior, vmax.ValorNuevo));
        Assert.Equal(fabrica.IdDe("admin"), vmax.UsuarioId);
        Assert.Contains("A: sin conexión; los recibe al reconectarse.", vmax.Detalle);   // A sin puerto configurado
        Assert.Contains("B: aplicado.", vmax.Detalle);
        Assert.Contains("PC-14", cambios.Single(c => c.Elemento.StartsWith("DESEMPATE")).Detalle);

        // Aplicados sin reiniciar: B con el nuevo VMAX y desempate, y la coordinación con el nuevo máximo.
        Assert.True(await Esperar.HastaAsync(() => estado.ObtenerB().Parametros.Vigentes?.GetValueOrDefault("VMAX") == 25000,
            TimeSpan.FromSeconds(5)), "B no tomó el VMAX nuevo.");
        Assert.Equal("SNEO", fabrica.Services.GetRequiredService<SimuladorInterseccionB>().OrdenDesempate);
        var coordinacion = fabrica.Services.GetRequiredService<ServicioCoordinacion>();
        Assert.True(await Esperar.HastaAsync(() => coordinacion.Obtener().Parametros.MaximoCorredorMs == 40500,
            TimeSpan.FromSeconds(5)), "La coordinación no tomó el CORMAX nuevo.");
    }

    [Theory]
    [InlineData("VMIN", "0.2", "Verde mínimo (VMIN): debe estar entre 1 y 60 s.")]
    [InlineData("AMA", "1.5", "Amarillo (AMA): debe estar entre 2 y 10 s.")]
    [InlineData("EXT", "abc", "Extensión sin detección (EXT): escriban los segundos con un número")]
    [InlineData("EXT", "-3", "Extensión sin detección (EXT): escriban los segundos con un número")]
    [InlineData("DES", "1.0005", "Despeje (todo en rojo) (DES): escriban los segundos con un número")]
    [InlineData("VMIN", "30", "El verde mínimo (VMIN) no puede ser mayor que el verde máximo (VMAX).")]
    [InlineData("DESEMPATE", "NNSE", "Orden de desempate: escriban las letras N, S, E y O")]
    [InlineData("CORACT", "700", "Activación del corredor (CORACT): debe estar entre 0.5 y 600 s.")]
    public async Task UnValorInvalidoNoGuardaNadaYSeExplica(string clave, string valor, string error)
    {
        await using var fabrica = new FabricaAplicacion();
        using var cliente = await fabrica.ClienteConSesionAsync("admin");

        var respuesta = await GuardarAsync(cliente, (clave, valor), ("VMAX", "25"));
        string pagina = await Sesion.TextoAsync(respuesta);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Contains(error, pagina);
        Assert.Contains($"value=\"{valor}\"", pagina);                // lo escrito no se pierde
        Assert.Equal("20000", fabrica.EnBase(bd => bd.Parametros.Single(p => p.Clave == "VMAX").Valor));   // ni el válido
        Assert.Equal(0, fabrica.EnBase(bd => bd.CambiosConfiguracion.Count(c => c.Categoria == CategoriaCambio.Parametro)));
    }

    [Fact]
    public async Task ConElEmuladorLosTiemposLleganTambienAA()
    {
        await using var fabrica = new FabricaAplicacionConEmulador();
        var estado = fabrica.Services.GetRequiredService<EstadoIntersecciones>();
        using var cliente = await fabrica.ClienteConSesionAsync("admin");
        Assert.True(await Esperar.HastaAsync(
            () => estado.ObtenerA().Parametros.Sincronizacion == nameof(SincronizacionParametros.Sincronizados), TimeSpan.FromSeconds(10)),
            "El emulador de A no se sincronizó.");

        var respuesta = await GuardarAsync(cliente, ("EMG", "12"));
        string pagina = await Sesion.SeguirAsync(cliente, respuesta);

        Assert.Contains("EMG = 12 s (A: aplicado. B: aplicado.)", pagina);
        Assert.True(await Esperar.HastaAsync(() => estado.ObtenerA().Parametros.Vigentes?.GetValueOrDefault("EMG") == 12000,
            TimeSpan.FromSeconds(5)), "A no tomó el EMG nuevo.");
        Assert.Equal(12000, estado.ObtenerB().Parametros.Vigentes?.GetValueOrDefault("EMG"));
    }
}
