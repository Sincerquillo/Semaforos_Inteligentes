using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Semaforos_Inteligentes.Web.Entities;
using Semaforos_Inteligentes.Web.Services.Estado;
using Semaforos_Inteligentes.Web.Services.Registro;
using Semaforos_Inteligentes.Web.Services.Simulacion;

namespace Semaforos_Inteligentes.Tests;

// Fase 6A: la intersección B virtual, el tráfico simulado (PC-07) y la coordinación A–B,
// probados con la aplicación completa (base en memoria, sin puerto COM). Las pruebas con
// el corredor usan el emulador de A, como se acordó para la Fase 6A.
public class InterseccionBTests
{
    /// <summary>Tiempos de coordinación cortos para que las pruebas no tarden (en la base van 4 s y 3 s).</summary>
    private static readonly Dictionary<string, string> CoordinacionRapida = new() { ["CORACT"] = "500", ["SATUR"] = "500" };

    private static async Task<T> EsperarAsync<T>(HttpClient cliente, string url, Func<T, bool> condicion, int segundos = 10)
    {
        T? vista = default;
        var limite = DateTime.UtcNow.AddSeconds(segundos);
        while (DateTime.UtcNow < limite)
        {
            vista = await cliente.GetFromJsonAsync<T>(url, TestContext.Current.CancellationToken);
            if (vista is not null && condicion(vista))
            {
                return vista;
            }
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }
        Assert.Fail($"{url} no llegó a la condición esperada. Último estado: {vista}");
        return vista!;
    }

    private static Task<HttpResponseMessage> CambiarTraficoAsync(HttpClient cliente, string token, string interseccion,
        string escenario, string intensidad = "4") =>
        Sesion.EnviarAsync(cliente, "/Acciones/Trafico", token,
            ("Trafico.Interseccion", interseccion), ("Trafico.Escenario", escenario), ("Trafico.LlegadasPorMinuto", intensidad));

    // ------------------------------------------------------------------
    // Intersección B y endpoints
    // ------------------------------------------------------------------

    [Fact]
    public async Task LaInterseccionBSeVeComoSimuladaYGuardaSusEventosComoSimulado()
    {
        await using var fabrica = new FabricaAplicacion();
        using var cliente = await fabrica.ClienteConSesionAsync("visor");

        var vista = await EsperarAsync<VistaInterseccion>(cliente, "/api/estado/b", v => v.DatosActualizados);

        Assert.Equal("B", vista.Interseccion);
        Assert.Equal("Simulado", vista.Origen);
        Assert.Equal("Conectado", vista.Conexion);
        Assert.All(vista.Controlador!.Accesos, acceso => Assert.Equal("Rojo", acceso.Luz));   // sin tráfico: Always-Red
        Assert.Equal(new[] { 0, 0, 0, 0 }, vista.Vehiculos);
        Assert.NotNull(vista.Controlador.Coordinacion);    // B acepta el comando de coordinación
        Assert.Equal("Normal", vista.Trafico!.Escenario);
        Assert.True(await Esperar.HastaAsync(
            () => fabrica.Almacen.Guardados.Any(e => e is RegistroFase { Interseccion: "B", Origen: OrigenDatos.Simulado }),
            TimeSpan.FromSeconds(6)));
        Assert.DoesNotContain(fabrica.Almacen.Guardados, e => e.Interseccion == "B" && e.Origen != OrigenDatos.Simulado);
    }

    [Fact]
    public async Task SinAElEstadoGeneralMuestraLaCoordinacionEnPausaYNingunVehiculoEnA()
    {
        await using var fabrica = new FabricaAplicacion();
        using var cliente = await fabrica.ClienteConSesionAsync("visor");

        var general = await EsperarAsync<VistaGeneral>(cliente, "/api/estado",
            g => g.B.DatosActualizados && g.Coordinacion.Estado == "SinDatos" && g.Coordinacion.Detalle.Contains("de A"));

        Assert.Equal("PuertoSinConfigurar", general.A.Conexion);
        Assert.Null(general.A.Controlador);
        Assert.Null(general.A.Vehiculos);       // el gemelo de A nunca dibuja vehículos inventados
        Assert.Null(general.A.Trafico);         // con el Arduino, el tráfico de A son los carritos
        Assert.Equal(4000, general.Coordinacion.Parametros.ActivacionMs);
        Assert.Equal(35000, general.Coordinacion.Parametros.MaximoCorredorMs);
    }

    [Theory]
    [InlineData("/api/estado")]
    [InlineData("/api/estado/b")]
    public async Task SinSesionLosEndpointsNuevosRespondenNoAutorizado(string url)
    {
        await using var fabrica = new FabricaAplicacion();
        using var cliente = fabrica.Cliente();

        var respuesta = await cliente.GetAsync(url, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Theory]
    [InlineData("admin", true)]
    [InlineData("operador", true)]
    [InlineData("visor", false)]
    [InlineData("solicitante", false)]
    public async Task LaPaginaMuestraByLaCoordinacionYElTraficoSoloAQuienPuedeCambiarlo(string usuario, bool puedeCambiar)
    {
        await using var fabrica = new FabricaAplicacion();
        using var cliente = await fabrica.ClienteConSesionAsync(usuario);

        string pagina = await Sesion.PaginaAsync(cliente, "/");

        Assert.Contains("id=\"dibujo-a\"", pagina);
        Assert.Contains("id=\"dibujo-b\"", pagina);
        Assert.Contains("id=\"panel-coordinacion\"", pagina);
        Assert.Equal(puedeCambiar, pagina.Contains("id=\"form-trafico\""));
    }

    [Fact]
    public async Task LaTablaDePermisosMuestraElPermisoDelTraficoDeB()
    {
        await using var fabrica = new FabricaAplicacion();
        using var cliente = await fabrica.ClienteConSesionAsync("admin");

        string pagina = await Sesion.PaginaAsync(cliente, "/Administracion/TablaPermisos");

        Assert.Contains("Cambiar el escenario y la intensidad del tráfico simulado de B (PC-07)", pagina);
    }

    // ------------------------------------------------------------------
    // Tráfico simulado (PC-07: administrador y operador)
    // ------------------------------------------------------------------

    [Fact]
    public async Task ElOperadorCambiaElEscenarioDeByQuedaRegistradoConSuUsuario()
    {
        await using var fabrica = new FabricaAplicacion();
        using var cliente = await fabrica.ClienteConSesionAsync("operador");
        string token = await Sesion.TokenDeAsync(cliente, "/");

        var respuesta = await CambiarTraficoAsync(cliente, token, "B", "CongestionEsteOeste");
        string pagina = await Sesion.SeguirAsync(cliente, respuesta);

        Assert.Contains("Tráfico simulado de B: Congestión Este–Oeste, intensidad media (4 vehículos por minuto).", pagina);
        var cambio = fabrica.EnBase(bd => bd.CambiosConfiguracion.Single(c => c.Categoria == CategoriaCambio.Simulacion));
        Assert.Equal("Tráfico simulado de B", cambio.Elemento);
        Assert.Equal("Tránsito normal, intensidad 0 vehículos por minuto", cambio.ValorAnterior);
        Assert.Equal("Congestión Este–Oeste, intensidad media (4 vehículos por minuto)", cambio.ValorNuevo);
        Assert.Equal(fabrica.IdDe("operador"), cambio.UsuarioId);

        // Este y Oeste de B se llenan: sus 3 sensores detectan.
        var vista = await EsperarAsync<VistaInterseccion>(cliente, "/api/estado/b",
            v => v.Controlador is { } c && c.Accesos[2].Ocupacion == 3 && c.Accesos[3].Ocupacion == 3);
        Assert.Equal("CongestionEsteOeste", vista.Trafico!.Escenario);
    }

    [Theory]
    [InlineData("visor")]
    [InlineData("solicitante")]
    public async Task SinPermisoNoSeCambiaElTraficoNiConUnaPeticionDirecta(string usuario)
    {
        await using var fabrica = new FabricaAplicacion();
        using var cliente = await fabrica.ClienteConSesionAsync(usuario);
        string token = await Sesion.TokenDeAsync(cliente, "/");   // token válido de su propia sesión

        var respuesta = await CambiarTraficoAsync(cliente, token, "B", "SinVehiculos");

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        Assert.False(fabrica.EnBase(bd => bd.CambiosConfiguracion.Any(c => c.Categoria == CategoriaCambio.Simulacion)));
        Assert.Equal(EscenarioTrafico.Normal, fabrica.Services.GetRequiredService<ControlTrafico>().Obtener("B").Configuracion.Escenario);
    }

    [Theory]
    [InlineData("A", "Normal", "4", "El tráfico de A solo se cambia con el emulador activo")]   // con el Arduino no
    [InlineData("C", "Normal", "4", "Intersección no válida.")]
    [InlineData("B", "Lluvia", "4", "Escenario no válido.")]   // «Ambulancia» crea una emergencia desde la 7B: ver EmergenciasTests
    [InlineData("B", "Normal", "7", "Intensidad no válida.")]
    public async Task UnCambioDeTraficoInvalidoNoSeAplicaNiSeRegistra(string interseccion, string escenario,
        string intensidad, string mensaje)
    {
        await using var fabrica = new FabricaAplicacion();
        using var cliente = await fabrica.ClienteConSesionAsync("admin");
        string token = await Sesion.TokenDeAsync(cliente, "/");

        var respuesta = await CambiarTraficoAsync(cliente, token, interseccion, escenario, intensidad);
        string pagina = await Sesion.SeguirAsync(cliente, respuesta);

        Assert.Contains(mensaje, pagina);
        Assert.False(fabrica.EnBase(bd => bd.CambiosConfiguracion.Any(c => c.Categoria == CategoriaCambio.Simulacion)));
    }

    // ------------------------------------------------------------------
    // Turno manual en B
    // ------------------------------------------------------------------

    [Fact]
    public async Task ElTurnoManualEnBLlegaAlSimuladorYQuedaRegistradoComoSimulado()
    {
        await using var fabrica = new FabricaAplicacion();
        using var cliente = await fabrica.ClienteConSesionAsync("operador");
        await EsperarAsync<VistaInterseccion>(cliente, "/api/estado/b", v => v.DatosActualizados);
        string token = await Sesion.TokenDeAsync(cliente, "/");

        var respuesta = await Sesion.EnviarAsync(cliente, "/Acciones/TurnoManual", token,
            ("TurnoManual.Interseccion", "B"), ("TurnoManual.Acceso", "Norte"), ("TurnoManual.Motivo", "Prueba en B"));
        string pagina = await Sesion.SeguirAsync(cliente, respuesta);

        // Sin tráfico, B (como el Arduino) rechaza el turno: no hay vehículos en el Norte.
        Assert.Contains("Turno manual para Norte de B rechazado: Sin vehiculos detectados en N", pagina);
        var accion = fabrica.EnBase(bd => bd.AccionesManuales
            .Select(a => new { Interseccion = a.Acceso.Interseccion.Codigo, a.Acceso.Orientacion, a.Resultado, a.Origen, a.EstadoPrevio })
            .Single());
        Assert.Equal("B", accion.Interseccion);
        Assert.Equal(Orientacion.Norte, accion.Orientacion);
        Assert.Equal(ResultadoAccion.Rechazada, accion.Resultado);
        Assert.Equal(OrigenDatos.Simulado, accion.Origen);
        Assert.Contains("origen: Simulado", accion.EstadoPrevio);
    }

    [Fact]
    public async Task ElTurnoManualEnBSeAceptaSiElAccesoTieneVehiculos()
    {
        await using var fabrica = new FabricaAplicacion();
        using var cliente = await fabrica.ClienteConSesionAsync("admin");
        string token = await Sesion.TokenDeAsync(cliente, "/");
        await CambiarTraficoAsync(cliente, token, "B", "SolicitudesSimultaneas", "2");
        await EsperarAsync<VistaInterseccion>(cliente, "/api/estado/b", v => v.Controlador is { } c && c.Accesos[1].Ocupacion > 0);

        var respuesta = await Sesion.EnviarAsync(cliente, "/Acciones/TurnoManual", token,
            ("TurnoManual.Interseccion", "B"), ("TurnoManual.Acceso", "Sur"), ("TurnoManual.Motivo", "Dar paso al Sur de B"));
        string pagina = await Sesion.SeguirAsync(cliente, respuesta);

        Assert.Contains("Turno manual para Sur de B aceptado: Turno manual aceptado", pagina);
        Assert.Equal(ResultadoAccion.Aceptada, fabrica.EnBase(bd => bd.AccionesManuales.Single().Resultado));
    }

    // ------------------------------------------------------------------
    // Coordinación A–B con el emulador de A (Fase 6A)
    // ------------------------------------------------------------------

    [Fact]
    public async Task ConElEmuladorLaCongestionEsteOesteActivaElCorredorEnAYEnB()
    {
        await using var fabrica = new FabricaAplicacionConEmulador(CoordinacionRapida);
        using var cliente = await fabrica.ClienteConSesionAsync("admin");
        await EsperarAsync<VistaGeneral>(cliente, "/api/estado",
            g => g.A.DatosActualizados && g.B.DatosActualizados && g.Coordinacion.Estado == "Normal");
        string token = await Sesion.TokenDeAsync(cliente, "/");

        var respuesta = await CambiarTraficoAsync(cliente, token, "AB", "CongestionEsteOeste", "2");
        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);

        // "corr" llega con el estado de cada segundo; la fase y las luces, enseguida.
        static bool EnCorredor(VistaInterseccion v) => v.Controlador is { Turno: "Corredor" } c
            && c.Coordinacion?.Corredor == true
            && c.Accesos[0].Luz == "Rojo" && c.Accesos[1].Luz == "Rojo"
            && c.Accesos[2].Luz == "Verde" && c.Accesos[3].Luz == "Verde";
        var general = await EsperarAsync<VistaGeneral>(cliente, "/api/estado",
            g => g.Coordinacion.Estado == "Corredor" && EnCorredor(g.A) && EnCorredor(g.B), segundos: 15);

        Assert.True(general.Coordinacion.CoordinacionEnA);
        Assert.True(general.A.Controlador!.Coordinacion!.Corredor);
        Assert.True(await Esperar.HastaAsync(() => fabrica.Almacen.Guardados.Any(e =>
            e is RegistroCoordinacion { Tipo: TipoEventoCoordinacion.CorredorActivado, Origen: OrigenDatos.Emulado }),
            TimeSpan.FromSeconds(6)));

        // El servidor confirma el corredor cada segundo: sigue activo después de los 3 s del controlador.
        await Task.Delay(4000, TestContext.Current.CancellationToken);
        var despues = await cliente.GetFromJsonAsync<VistaGeneral>("/api/estado", TestContext.Current.CancellationToken);
        Assert.True(despues!.A.Controlador?.Coordinacion?.Corredor);
        Assert.True(despues.B.Controlador?.Coordinacion?.Corredor);
    }

    [Fact]
    public async Task ConElEmuladorLaViaReceptoraLlenaEnBRetieneElOesteDeA()
    {
        await using var fabrica = new FabricaAplicacionConEmulador(CoordinacionRapida);
        using var cliente = await fabrica.ClienteConSesionAsync("operador");
        await EsperarAsync<VistaGeneral>(cliente, "/api/estado", g => g.A.DatosActualizados && g.B.DatosActualizados);
        string token = await Sesion.TokenDeAsync(cliente, "/");

        await CambiarTraficoAsync(cliente, token, "B", "ViaReceptoraLlena", "2");

        var general = await EsperarAsync<VistaGeneral>(cliente, "/api/estado",
            g => g.Coordinacion.Estado == "Retencion" && g.A.Controlador?.Coordinacion?.Retenidos.Contains("Oeste") == true,
            segundos: 15);
        var retencion = Assert.Single(general.Coordinacion.Retenciones);
        Assert.Equal(("A", "Oeste", "Oeste de B"), (retencion.Interseccion, retencion.Acceso, retencion.ViaReceptora));
        Assert.True(await Esperar.HastaAsync(() => fabrica.Almacen.Guardados.Any(e => e is RegistroCoordinacion
            {
                Tipo: TipoEventoCoordinacion.RetencionIniciada, Interseccion: "A", Acceso: Orientacion.Oeste, Origen: OrigenDatos.Emulado,
            }), TimeSpan.FromSeconds(6)));
    }
}
