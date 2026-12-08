using System.Net;
using System.Net.Http.Json;
using Semaforos_Inteligentes.Web.Entities;
using Semaforos_Inteligentes.Web.Services.Arduino.Protocolo;
using Semaforos_Inteligentes.Web.Services.Estado;

namespace Semaforos_Inteligentes.Tests;

// Fase 7A: mapa en vivo. La página la dibuja wwwroot/js/mapa.js con /api/estado y
// /api/estado/luces; aquí se prueba lo que entrega el servidor.
public class MapaEnVivoTests : IClassFixture<FabricaAplicacion>
{
    private readonly FabricaAplicacion _fabrica;

    public MapaEnVivoTests(FabricaAplicacion fabrica)
    {
        _fabrica = fabrica;
    }

    // ------------------------------------------------------------------
    // Historia reciente de las luces (diagrama de tiempos)
    // ------------------------------------------------------------------

    private static (EstadoInterseccion Estado, RelojFalso Reloj) Conectada()
    {
        var reloj = new RelojFalso();
        var estado = new EstadoIntersecciones(reloj).A;
        estado.MarcarConectando(OrigenDatos.Real, "COM4 a 115200 baudios");
        estado.MarcarConectado("COM4 a 115200 baudios");
        return (estado, reloj);
    }

    private static MensajeEstado Reposo() => (MensajeEstado)LectorMensajes.Interpretar(LineasFirmware.EstadoReposo, out _)!;

    [Fact]
    public void LasLucesRecientesTienenElColorAlEmpezarLaVentanaYCadaCambio()
    {
        var (estado, reloj) = Conectada();
        estado.Aplicar(Reposo());                                    // todo en rojo
        reloj.Avanzar(TimeSpan.FromSeconds(30));
        estado.Aplicar(new MensajeLuz(1, Orientacion.Norte, ColorSemaforo.Rojo, ColorSemaforo.Verde));
        reloj.Avanzar(TimeSpan.FromSeconds(6));
        estado.Aplicar(new MensajeLuz(2, Orientacion.Norte, ColorSemaforo.Verde, ColorSemaforo.Amarillo));
        reloj.Avanzar(TimeSpan.FromSeconds(1));

        var luces = estado.ObtenerLuces(TimeSpan.FromSeconds(20));

        Assert.True(luces.DatosActualizados);
        Assert.Equal(new[] { "Rojo", "Rojo", "Rojo", "Rojo" }, luces.Iniciales);   // hace 20 s, todo en rojo
        Assert.Equal(new (string, string?)[] { ("Norte", "Verde"), ("Norte", "Amarillo") }, luces.Cambios.Select(c => (c.Acceso, c.Luz)));
        Assert.Equal(TimeSpan.FromSeconds(20), luces.HastaUtc - luces.DesdeUtc);
    }

    [Fact]
    public void SinConexionLaHistoriaDiceSinDatosEnLugarDeLaUltimaLuz()
    {
        var (estado, reloj) = Conectada();
        estado.Aplicar(Reposo());
        reloj.Avanzar(TimeSpan.FromSeconds(5));

        estado.MarcarSinConexion(EstadoConexion.SinConexion, "Se desconectó el USB.");
        var luces = estado.ObtenerLuces(TimeSpan.FromSeconds(60));

        Assert.False(luces.DatosActualizados);
        var ultimos = luces.Cambios.GroupBy(c => c.Acceso).Select(g => g.Last().Luz);
        Assert.All(ultimos, luz => Assert.Null(luz));
    }

    [Fact]
    public void LoQuePasoHaceMasDeTresMinutosSeOlvidaPeroSeSabeComoQuedoCadaLuz()
    {
        var (estado, reloj) = Conectada();
        estado.Aplicar(Reposo());
        estado.Aplicar(new MensajeLuz(1, Orientacion.Este, ColorSemaforo.Rojo, ColorSemaforo.Verde));

        reloj.Avanzar(TimeSpan.FromMinutes(4));
        estado.Aplicar(Reposo() with { Luces = [ColorSemaforo.Rojo, ColorSemaforo.Rojo, ColorSemaforo.Verde, ColorSemaforo.Rojo] });
        var luces = estado.ObtenerLuces(TimeSpan.FromMinutes(10));   // se limita a 3 minutos

        Assert.Empty(luces.Cambios);
        Assert.Equal(new[] { "Rojo", "Rojo", "Verde", "Rojo" }, luces.Iniciales);
        Assert.Equal(EstadoInterseccion.HistorialLuces, luces.HastaUtc - luces.DesdeUtc);
    }

    [Fact]
    public async Task SinSesionLasLucesRecientesRespondenNoAutorizado()
    {
        using var cliente = _fabrica.Cliente();

        var respuesta = await cliente.GetAsync("/api/estado/luces", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Fact]
    public async Task ConElEmuladorElEndpointDevuelveLasLucesDeAyB()
    {
        await using var fabrica = new FabricaAplicacionConEmulador();
        using var cliente = await fabrica.ClienteConSesionAsync("visor");
        var cancelacion = TestContext.Current.CancellationToken;

        static bool Listas(VistaLucesRecientes? l) => l is { A.DatosActualizados: true, B.DatosActualizados: true }
            && l.A.Cambios.Any(c => c.Luz == "Rojo") && l.B.Cambios.Any(c => c.Luz == "Rojo");
        VistaLucesRecientes? luces = null;
        var limite = DateTime.UtcNow.AddSeconds(10);
        while (!Listas(luces) && DateTime.UtcNow < limite)
        {
            await Task.Delay(100, cancelacion);
            luces = await cliente.GetFromJsonAsync<VistaLucesRecientes>("/api/estado/luces?segundos=30", cancelacion);
        }

        Assert.True(Listas(luces), $"Las luces no llegaron: {luces}");
        Assert.Equal("A", luces!.A.Interseccion);
        Assert.Equal("B", luces.B.Interseccion);
        Assert.Equal(TimeSpan.FromSeconds(30), luces.A.HastaUtc - luces.A.DesdeUtc);
        Assert.Equal(4, luces.A.Iniciales.Count);
    }

    // ------------------------------------------------------------------
    // Página del mapa
    // ------------------------------------------------------------------

    [Theory]
    [InlineData("admin", true, true)]
    [InlineData("operador", true, true)]
    [InlineData("visor", false, false)]
    [InlineData("solicitante", false, false)]
    public async Task CadaPerfilVeElMapaYSoloLosPanelesQuePuedeUsar(string usuario, bool turnoManual, bool trafico)
    {
        using var cliente = await _fabrica.ClienteConSesionAsync(usuario);

        string pagina = await Sesion.PaginaAsync(cliente, "/");

        foreach (string id in new[] { "dibujo-a", "dibujo-b", "via-compartida", "panel-coordinacion", "diagrama-tiempos", "tabla-cambios", "panel-sistema" })
        {
            Assert.Contains($"id=\"{id}\"", pagina);
        }
        Assert.Equal(turnoManual, pagina.Contains("id=\"panel-turno-manual\""));
        Assert.Equal(trafico, pagina.Contains("id=\"panel-trafico\""));
        Assert.Contains("/js/mapa.js", pagina);
        Assert.Contains("id=\"menu-mapa\"", pagina);
    }

    [Fact]
    public async Task SoloElDibujoDeBTieneLugarParaVehiculosSimulados()
    {
        using var cliente = await _fabrica.ClienteConSesionAsync("visor");

        string pagina = await Sesion.PaginaAsync(cliente, "/");
        int inicioA = pagina.LastIndexOf("<svg", pagina.IndexOf("id=\"dibujo-a\"", StringComparison.Ordinal), StringComparison.Ordinal);
        int inicioB = pagina.LastIndexOf("<svg", pagina.IndexOf("id=\"dibujo-b\"", StringComparison.Ordinal), StringComparison.Ordinal);
        string dibujoA = pagina[inicioA..inicioB];
        string dibujoB = pagina[inicioB..pagina.IndexOf("</svg>", inicioB, StringComparison.Ordinal)];

        // Sección 3: el gemelo de A no dibuja vehículos inventados; en B sí se pueden dibujar.
        Assert.DoesNotContain("class=\"vehiculos\"", dibujoA);
        Assert.Equal(4, dibujoB.Split("class=\"vehiculos\"").Length - 1);
        // Mientras no llegan datos, los dos dibujos empiezan «sin datos» (luces vacías).
        Assert.Contains("class=\"dibujo-interseccion sin-datos\"", dibujoA);
    }

    [Fact]
    public async Task ElTemaClaroUOscuroSeEligeEnTodasLasPaginas()
    {
        using var cliente = _fabrica.Cliente();

        string inicioSesion = await Sesion.PaginaAsync(cliente, "/Cuenta/IniciarSesion");
        var script = await cliente.GetAsync("/js/mapa.js", TestContext.Current.CancellationToken);

        Assert.Contains("id=\"cambiar-tema\"", inicioSesion);
        Assert.Contains("prefers-color-scheme: dark", inicioSesion);
        Assert.Equal(HttpStatusCode.OK, script.StatusCode);   // los archivos estáticos no exigen sesión
    }
}
