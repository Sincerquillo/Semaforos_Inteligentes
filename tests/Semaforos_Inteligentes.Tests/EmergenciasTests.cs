using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Semaforos_Inteligentes.Web.Entities;
using Semaforos_Inteligentes.Web.Services.Estado;
using Semaforos_Inteligentes.Web.Services.Registro;

namespace Semaforos_Inteligentes.Tests;

// Fase 7B: la pantalla de emergencias con la aplicación completa (base en memoria, sin
// puerto COM). Permisos de la sección 8.1 y PC-04, la prueba P-09 (solicitud atendida con
// transición segura, en B) y el escenario «Ambulancia» (7B-4).
public class EmergenciasTests
{
    private static Task<HttpResponseMessage> CrearAsync(HttpClient cliente, string token, string interseccion, string acceso,
        string tipo = "Ambulancia", string descripcion = "Prueba de emergencia") =>
        Sesion.EnviarAsync(cliente, "/Emergencias/Crear", token,
            ("Formulario.Interseccion", interseccion), ("Formulario.Acceso", acceso),
            ("Formulario.TipoVehiculo", tipo), ("Formulario.Descripcion", descripcion));

    private static async Task<SolicitudEmergencia> EsperarSolicitudAsync(FabricaAplicacion fabrica, Func<SolicitudEmergencia, bool> condicion,
        int segundos = 8)
    {
        SolicitudEmergencia? ultima = null;
        bool cumplida = await Esperar.HastaAsync(() =>
        {
            ultima = fabrica.EnBase(bd => bd.SolicitudesEmergencia.AsNoTracking().OrderByDescending(s => s.Id).FirstOrDefault());
            return ultima is not null && condicion(ultima);
        }, TimeSpan.FromSeconds(segundos));
        Assert.True(cumplida, $"La solicitud no llegó al estado esperado. Último: {ultima?.Estado}, «{ultima?.AccionEjecutada}».");
        return ultima!;
    }

    // ------------------------------------------------------------------
    // Permisos (sección 8.1, PC-04 y 7B-3)
    // ------------------------------------------------------------------

    [Theory]
    [InlineData("admin", true, true)]
    [InlineData("operador", true, false)]
    [InlineData("solicitante", true, true)]
    [InlineData("visor", false, false)]
    public async Task LaPantallaYElFormularioSoloLosVenLosPerfilesQueCorresponde(string usuario, bool ve, bool crea)
    {
        await using var fabrica = new FabricaAplicacion();
        using var cliente = await fabrica.ClienteConSesionAsync(usuario);

        string mapa = await Sesion.PaginaAsync(cliente, "/");
        var respuesta = await cliente.GetAsync("/Emergencias", TestContext.Current.CancellationToken);

        Assert.Equal(ve, mapa.Contains("id=\"menu-emergencias\""));
        if (ve)
        {
            string pagina = await Sesion.TextoAsync(respuesta);
            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            Assert.Contains("id=\"lista-emergencias\"", pagina);
            Assert.Equal(crea, pagina.Contains("id=\"form-emergencia\""));
        }
        else
        {
            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            Assert.Contains("/Cuenta/AccesoDenegado", respuesta.Headers.Location!.ToString());
        }
    }

    [Theory]
    [InlineData("operador", "/Emergencias/Crear")]      // PC-04: el operador no crea emergencias
    [InlineData("visor", "/Emergencias/Crear")]
    [InlineData("solicitante", "/Emergencias/Rechazar/1")]
    [InlineData("visor", "/Emergencias/Rechazar/1")]
    [InlineData("operador", "/Emergencias/Cancelar/1")]   // 7B-3: cancelan quien la creó y el administrador
    [InlineData("visor", "/Emergencias/Cancelar/1")]
    public async Task UnaAccionSinPermisoRespondeProhibidoAunqueLlegueDirecta(string usuario, string url)
    {
        await using var fabrica = new FabricaAplicacion();
        using var cliente = await fabrica.ClienteConSesionAsync(usuario);
        string token = await Sesion.TokenDeAsync(cliente, "/");

        var respuesta = await Sesion.EnviarAsync(cliente, url, token,
            ("Formulario.Interseccion", "B"), ("Formulario.Acceso", "Norte"),
            ("Formulario.TipoVehiculo", "Ambulancia"), ("Formulario.Descripcion", "Petición directa"));

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        Assert.Equal(0, fabrica.EnBase(bd => bd.SolicitudesEmergencia.Count()));
    }

    [Fact]
    public async Task LaTablaDePermisosMuestraQuienCancelaLasEmergencias()
    {
        await using var fabrica = new FabricaAplicacion();
        using var cliente = await fabrica.ClienteConSesionAsync("admin");

        string pagina = await Sesion.PaginaAsync(cliente, "/Administracion/TablaPermisos");

        Assert.Contains("Cancelar solicitudes de emergencia", pagina);
        Assert.Contains("Rechazar solicitudes de emergencia pendientes (PC-04)", pagina);
    }

    // ------------------------------------------------------------------
    // P-09: solicitud desde una cuenta autorizada, atendida con transición segura
    // ------------------------------------------------------------------

    [Fact]
    public async Task UnaEmergenciaEnBSeRegistraYSeAtiendeConSuVerde()
    {
        await using var fabrica = new FabricaAplicacionEmergenciaCorta();
        var estado = fabrica.Services.GetRequiredService<EstadoIntersecciones>();
        using var cliente = await fabrica.ClienteConSesionAsync("solicitante");
        Assert.True(await Esperar.HastaAsync(
            () => estado.ObtenerB().Parametros.Vigentes?.GetValueOrDefault("EMG") == FabricaAplicacionEmergenciaCorta.EmgGuardado,
            TimeSpan.FromSeconds(5)), "B no tomó el EMG guardado.");
        string token = await Sesion.TokenDeAsync(cliente, "/Emergencias");

        var respuesta = await CrearAsync(cliente, token, "B", "Este", "Bomberos", "Camión de bomberos hacia el incendio");
        string pagina = await Sesion.SeguirAsync(cliente, respuesta);

        Assert.Contains("Solicitud #1 registrada para Este de B.", pagina);
        var atendida = await EsperarSolicitudAsync(fabrica, s => s.FechaCierreUtc is not null);
        Assert.Equal(EstadoSolicitudEmergencia.Atendida, atendida.Estado);
        Assert.Equal(TipoVehiculoEmergencia.Bomberos, atendida.TipoVehiculo);
        Assert.Equal(OrigenDatos.Simulado, atendida.Origen);
        Assert.Equal(fabrica.IdDe("solicitante"), atendida.SolicitanteId);
        Assert.NotNull(atendida.FechaVerdeUtc);
        Assert.True(atendida.FechaVerdeUtc <= atendida.FechaCierreUtc);
        Assert.StartsWith("Verde de emergencia de", atendida.AccionEjecutada);
        // B dio el verde de emergencia a Este (el motor pasa por despeje: el candado lo revisa en sus pruebas).
        Assert.True(await Esperar.HastaAsync(() => fabrica.Almacen.Guardados.Any(e => e is RegistroFase
            { Interseccion: "B", Fase: FaseControlador.Verde, Turno: TurnoControlador.Emergencia, Activo: Orientacion.Este }),
            TimeSpan.FromSeconds(5)), "No se guardó el verde de emergencia de B.");

        string lista = await Sesion.PaginaAsync(cliente, "/Emergencias/Lista");
        Assert.Contains("id=\"panel-terminadas\"", lista);
        Assert.Contains("Atendida", lista);
        Assert.DoesNotContain("<html", lista);
    }

    [Fact]
    public async Task UnaEmergenciaEnAViajaPorElServicioDelArduinoYSeAtiende()
    {
        await using var fabrica = new FabricaAplicacionConEmulador();
        var estado = fabrica.Services.GetRequiredService<EstadoIntersecciones>();
        using var cliente = await fabrica.ClienteConSesionAsync("admin");
        Assert.True(await Esperar.HastaAsync(() => estado.ObtenerA().DatosActualizados, TimeSpan.FromSeconds(10)),
            "El emulador de A no se conectó.");

        await CrearAsync(cliente, await Sesion.TokenDeAsync(cliente, "/Emergencias"), "A", "Oeste");

        // E,O viaja por el ServicioArduino (el mismo camino que con el Arduino); sin vehículos, A está en reposo.
        var atendida = await EsperarSolicitudAsync(fabrica, s => s.FechaVerdeUtc is not null);
        Assert.Equal(EstadoSolicitudEmergencia.Atendida, atendida.Estado);
        Assert.Equal(OrigenDatos.Emulado, atendida.Origen);
        Assert.StartsWith("Verde de emergencia desde las", atendida.AccionEjecutada);
        Assert.Equal("Oeste", estado.ObtenerA().Controlador?.Emergencia);
    }

    [Fact]
    public async Task SinConexionConAQuedaPendienteYElOperadorLaRechaza()
    {
        await using var fabrica = new FabricaAplicacion();    // A sin puerto configurado
        using var administrador = await fabrica.ClienteConSesionAsync("admin");
        string token = await Sesion.TokenDeAsync(administrador, "/Emergencias");
        await CrearAsync(administrador, token, "A", "Sur", "Policia", "Patrulla");

        var pendiente = await EsperarSolicitudAsync(fabrica, s => s.AccionEjecutada?.StartsWith("Sin conexión con A") == true);
        Assert.Equal(EstadoSolicitudEmergencia.Pendiente, pendiente.Estado);
        Assert.Equal(OrigenDatos.Real, pendiente.Origen);

        using var operador = await fabrica.ClienteConSesionAsync("operador");
        string lista = await Sesion.PaginaAsync(operador, "/Emergencias");
        Assert.Contains($"/Emergencias/Rechazar/{pendiente.Id}", lista);
        Assert.DoesNotContain($"/Emergencias/Cancelar/{pendiente.Id}", lista);   // el operador no cancela
        var respuesta = await Sesion.EnviarAsync(operador, $"/Emergencias/Rechazar/{pendiente.Id}",
            await Sesion.TokenDeAsync(operador, "/Emergencias"));
        string pagina = await Sesion.SeguirAsync(operador, respuesta);

        Assert.Contains($"Solicitud #{pendiente.Id} rechazada.", pagina);
        var rechazada = fabrica.EnBase(bd => bd.SolicitudesEmergencia.AsNoTracking().Single(s => s.Id == pendiente.Id));
        Assert.Equal(EstadoSolicitudEmergencia.Rechazada, rechazada.Estado);
        Assert.Equal(fabrica.IdDe("operador"), rechazada.CerradaPorId);
        Assert.NotNull(rechazada.FechaCierreUtc);
        Assert.Equal("Rechazada antes de recibir el verde. No se había enviado al controlador.", rechazada.AccionEjecutada);
    }

    [Fact]
    public async Task ElSolicitanteCancelaSuSolicitudPeroNoLaDeOtro()
    {
        await using var fabrica = new FabricaAplicacion();
        using var administrador = await fabrica.ClienteConSesionAsync("admin");
        await CrearAsync(administrador, await Sesion.TokenDeAsync(administrador, "/Emergencias"), "A", "Norte");
        int deAdministrador = (await EsperarSolicitudAsync(fabrica, _ => true)).Id;
        using var solicitante = await fabrica.ClienteConSesionAsync("solicitante");
        await CrearAsync(solicitante, await Sesion.TokenDeAsync(solicitante, "/Emergencias"), "A", "Oeste");
        int propia = (await EsperarSolicitudAsync(fabrica, s => s.Id != deAdministrador)).Id;

        string lista = await Sesion.PaginaAsync(solicitante, "/Emergencias");
        Assert.Contains($"/Emergencias/Cancelar/{propia}", lista);
        Assert.DoesNotContain($"/Emergencias/Cancelar/{deAdministrador}", lista);

        // Aunque arme la petición a mano, la del administrador no la puede cancelar.
        var ajena = await Sesion.EnviarAsync(solicitante, $"/Emergencias/Cancelar/{deAdministrador}",
            await Sesion.TokenDeAsync(solicitante, "/Emergencias"));
        Assert.Contains("Solo quien creó la solicitud", await Sesion.SeguirAsync(solicitante, ajena));
        var suya = await Sesion.EnviarAsync(solicitante, $"/Emergencias/Cancelar/{propia}",
            await Sesion.TokenDeAsync(solicitante, "/Emergencias"));
        Assert.Contains($"Solicitud #{propia} cancelada.", await Sesion.SeguirAsync(solicitante, suya));

        var estados = fabrica.EnBase(bd => bd.SolicitudesEmergencia.AsNoTracking().ToDictionary(s => s.Id, s => s.Estado));
        Assert.Equal(EstadoSolicitudEmergencia.Pendiente, estados[deAdministrador]);
        Assert.Equal(EstadoSolicitudEmergencia.Cancelada, estados[propia]);
    }

    [Theory]
    [InlineData("C", "Norte", "Ambulancia", "Prueba", "Intersección no válida")]
    [InlineData("A", "Centro", "Ambulancia", "Prueba", "Acceso no válido")]
    [InlineData("A", "Norte", "Taxi", "Prueba", "Tipo de vehículo no válido")]
    [InlineData("A", "1", "Ambulancia", "Prueba", "Acceso no válido")]
    [InlineData("A", "Norte", "Ambulancia", "", "Escriban una descripción breve")]
    public async Task UnaSolicitudConDatosInvalidosNoSeRegistraYExplicaElError(string interseccion, string acceso, string tipo,
        string descripcion, string error)
    {
        await using var fabrica = new FabricaAplicacion();
        using var cliente = await fabrica.ClienteConSesionAsync("solicitante");

        var respuesta = await CrearAsync(cliente, await Sesion.TokenDeAsync(cliente, "/Emergencias"), interseccion, acceso, tipo,
            descripcion);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);    // vuelve el formulario con el error
        Assert.Contains(error, await Sesion.TextoAsync(respuesta));
        Assert.Equal(0, fabrica.EnBase(bd => bd.SolicitudesEmergencia.Count()));
    }

    // ------------------------------------------------------------------
    // Escenario «Ambulancia» de B (7B-4)
    // ------------------------------------------------------------------

    [Theory]
    [InlineData("admin", true)]
    [InlineData("operador", false)]
    public async Task ElEscenarioAmbulanciaSoloLoVeElAdministrador(string usuario, bool loVe)
    {
        await using var fabrica = new FabricaAplicacion();
        using var cliente = await fabrica.ClienteConSesionAsync(usuario);

        string pagina = await Sesion.PaginaAsync(cliente, "/");

        Assert.Contains("id=\"form-trafico\"", pagina);
        Assert.Equal(loVe, pagina.Contains("value=\"Ambulancia\""));
    }

    [Fact]
    public async Task ElEscenarioAmbulanciaCreaUnaSolicitudRealEnBANombreDelAdministrador()
    {
        await using var fabrica = new FabricaAplicacion();
        using var cliente = await fabrica.ClienteConSesionAsync("admin");
        string token = await Sesion.TokenDeAsync(cliente, "/");

        var respuesta = await Sesion.EnviarAsync(cliente, "/Acciones/Trafico", token,
            ("Trafico.Interseccion", "B"), ("Trafico.Escenario", "Ambulancia"), ("Trafico.LlegadasPorMinuto", "4"));
        string pagina = await Sesion.SeguirAsync(cliente, respuesta);

        Assert.Contains("Escenario «Ambulancia»: Solicitud #1 registrada", pagina);
        var solicitud = fabrica.EnBase(bd => bd.SolicitudesEmergencia.Include(s => s.Acceso).ThenInclude(a => a.Interseccion).Single());
        Assert.Equal("B", solicitud.Acceso.Interseccion.Codigo);
        Assert.Equal(TipoVehiculoEmergencia.Ambulancia, solicitud.TipoVehiculo);
        Assert.Equal(fabrica.IdDe("admin"), solicitud.SolicitanteId);
        Assert.Equal(OrigenDatos.Simulado, solicitud.Origen);
        // No cambia el tráfico: no queda un cambio de escenario en CambiosConfiguracion.
        Assert.Equal(0, fabrica.EnBase(bd => bd.CambiosConfiguracion.Count(c => c.Categoria == CategoriaCambio.Simulacion)));
    }

    [Fact]
    public async Task ElOperadorNoPuedeUsarElEscenarioAmbulanciaNiConUnaPeticionDirecta()
    {
        await using var fabrica = new FabricaAplicacion();
        using var cliente = await fabrica.ClienteConSesionAsync("operador");
        string token = await Sesion.TokenDeAsync(cliente, "/");

        var respuesta = await Sesion.EnviarAsync(cliente, "/Acciones/Trafico", token,
            ("Trafico.Interseccion", "B"), ("Trafico.Escenario", "Ambulancia"), ("Trafico.LlegadasPorMinuto", "4"));

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        Assert.Equal(0, fabrica.EnBase(bd => bd.SolicitudesEmergencia.Count()));
    }

    [Fact]
    public async Task ElEscenarioAmbulanciaNoSeUsaEnA()
    {
        await using var fabrica = new FabricaAplicacionConEmulador();
        using var cliente = await fabrica.ClienteConSesionAsync("admin");
        string token = await Sesion.TokenDeAsync(cliente, "/");

        var respuesta = await Sesion.EnviarAsync(cliente, "/Acciones/Trafico", token,
            ("Trafico.Interseccion", "A"), ("Trafico.Escenario", "Ambulancia"), ("Trafico.LlegadasPorMinuto", "4"));

        Assert.Contains("solo se usa en B", await Sesion.SeguirAsync(cliente, respuesta));
        Assert.Equal(0, fabrica.EnBase(bd => bd.SolicitudesEmergencia.Count()));
    }
}
