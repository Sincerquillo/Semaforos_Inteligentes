using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Semaforos_Inteligentes.Web.Entities;
using Semaforos_Inteligentes.Web.Services.Estado;

namespace Semaforos_Inteligentes.Tests;

// Prueba P-07 (sección 10): el servidor rechaza lo que el perfil no permite, aunque la
// petición se envíe directamente, sin pasar por la página. Además: inicio y cierre de
// sesión, cuentas deshabilitadas y registro de los turnos manuales en la base.
public class SeguridadTests : IClassFixture<FabricaAplicacion>
{
    private readonly FabricaAplicacion _fabrica;

    public SeguridadTests(FabricaAplicacion fabrica)
    {
        _fabrica = fabrica;
    }

    // ------------------------------------------------------------------
    // Sin sesión
    // ------------------------------------------------------------------

    [Theory]
    [InlineData("/")]
    [InlineData("/Home/Index")]
    [InlineData("/Administracion/Usuarios")]
    [InlineData("/Administracion/Crear")]
    [InlineData("/Administracion/TablaPermisos")]
    public async Task SinSesionLasPaginasLlevanAlInicioDeSesion(string url)
    {
        using var cliente = _fabrica.Cliente();

        var respuesta = await cliente.GetAsync(url, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Contains("/Cuenta/IniciarSesion", respuesta.Headers.Location!.ToString());
    }

    [Theory]
    [InlineData("/Acciones/TurnoManual")]
    [InlineData("/Administracion/Crear")]
    [InlineData("/Cuenta/CerrarSesion")]
    public async Task SinSesionLasAccionesRespondenNoAutorizado(string url)
    {
        using var cliente = _fabrica.Cliente();

        var respuesta = await Sesion.EnviarAsync(cliente, url, null, ("TurnoManual.Acceso", "Norte"), ("TurnoManual.Motivo", "Prueba"));

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    // ------------------------------------------------------------------
    // Inicio y cierre de sesión
    // ------------------------------------------------------------------

    [Theory]
    [InlineData("visor", "otra-clave-cualquiera")]   // contraseña incorrecta
    [InlineData("nadie", FabricaAplicacion.ContrasenaDePrueba)]   // cuenta que no existe
    [InlineData("inactivo", "otra-clave-cualquiera")]   // deshabilitada y contraseña incorrecta
    public async Task UsuarioOContrasenaIncorrectosNoDicenCualFallo(string usuario, string contrasena)
    {
        using var cliente = _fabrica.Cliente();

        var respuesta = await Sesion.IniciarAsync(cliente, usuario, contrasena);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Contains("Usuario o contraseña incorrectos.", await Sesion.TextoAsync(respuesta));
        var inicio = await cliente.GetAsync("/", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Redirect, inicio.StatusCode);
    }

    [Fact]
    public async Task UnaCuentaDeshabilitadaNoPuedeIniciarSesion()
    {
        using var cliente = _fabrica.Cliente();

        var respuesta = await Sesion.IniciarAsync(cliente, "inactivo", FabricaAplicacion.ContrasenaDePrueba);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Contains("La cuenta está deshabilitada", await Sesion.TextoAsync(respuesta));
        var inicio = await cliente.GetAsync("/", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Redirect, inicio.StatusCode);
    }

    [Fact]
    public async Task ElInicioYElCierreDeSesionQuedanRegistrados()
    {
        int visor = _fabrica.IdDe("visor");
        int Contar(TipoEventoSesion tipo) => _fabrica.EnBase(bd => bd.EventosSesion.Count(e => e.UsuarioId == visor && e.Tipo == tipo));
        int iniciosAntes = Contar(TipoEventoSesion.Inicio);
        int cierresAntes = Contar(TipoEventoSesion.Cierre);

        using var cliente = await _fabrica.ClienteConSesionAsync("visor");
        string pagina = await Sesion.PaginaAsync(cliente, "/");
        Assert.Contains("visor (Visualizador)", pagina);
        Assert.Equal(iniciosAntes + 1, Contar(TipoEventoSesion.Inicio));

        string token = await Sesion.TokenDeAsync(cliente, "/");
        var cierre = await Sesion.EnviarAsync(cliente, "/Cuenta/CerrarSesion", token);

        Assert.Equal(HttpStatusCode.Redirect, cierre.StatusCode);
        Assert.Contains("/Cuenta/IniciarSesion", cierre.Headers.Location!.ToString());
        Assert.Equal(cierresAntes + 1, Contar(TipoEventoSesion.Cierre));
        var despues = await cliente.GetAsync("/", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Redirect, despues.StatusCode);
    }

    [Fact]
    public async Task DespuesDeIniciarSesionSoloSeVuelveAPaginasDelMismoSitio()
    {
        using var local = _fabrica.Cliente();
        var aLocal = await Sesion.IniciarAsync(local, "admin", FabricaAplicacion.ContrasenaDePrueba, "/Administracion/Usuarios");
        Assert.Equal("/Administracion/Usuarios", aLocal.Headers.Location!.ToString());

        using var externo = _fabrica.Cliente();
        var aExterno = await Sesion.IniciarAsync(externo, "admin", FabricaAplicacion.ContrasenaDePrueba, "https://ejemplo.com/");
        Assert.Equal(HttpStatusCode.Redirect, aExterno.StatusCode);
        Assert.DoesNotContain("ejemplo.com", aExterno.Headers.Location!.ToString());
    }

    // ------------------------------------------------------------------
    // P-07: cada perfil, solo lo suyo
    // ------------------------------------------------------------------

    [Theory]
    [InlineData("admin")]
    [InlineData("operador")]
    [InlineData("visor")]
    [InlineData("solicitante")]
    public async Task TodosLosPerfilesVenElInicioYElEstado(string usuario)
    {
        using var cliente = await _fabrica.ClienteConSesionAsync(usuario);

        var inicio = await cliente.GetAsync("/", TestContext.Current.CancellationToken);
        var estado = await cliente.GetAsync("/api/estado/a", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, inicio.StatusCode);
        Assert.Equal(HttpStatusCode.OK, estado.StatusCode);
    }

    [Theory]
    [InlineData("operador")]
    [InlineData("visor")]
    [InlineData("solicitante")]
    public async Task SoloElAdministradorEntraEnAdministracion(string usuario)
    {
        using var cliente = await _fabrica.ClienteConSesionAsync(usuario);

        foreach (var url in new[] { "/Administracion/Usuarios", "/Administracion/Crear", "/Administracion/TablaPermisos" })
        {
            var respuesta = await cliente.GetAsync(url, TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            Assert.Contains("/Cuenta/AccesoDenegado", respuesta.Headers.Location!.ToString());
        }
        Assert.DoesNotContain("id=\"menu-administracion\"", await Sesion.PaginaAsync(cliente, "/"));
    }

    [Fact]
    public async Task ElAdministradorEntraEnAdministracion()
    {
        using var cliente = await _fabrica.ClienteConSesionAsync("admin");

        Assert.Contains("id=\"menu-administracion\"", await Sesion.PaginaAsync(cliente, "/"));
        Assert.Contains("id=\"tabla-cuentas\"", await Sesion.PaginaAsync(cliente, "/Administracion/Usuarios"));
        string permisos = await Sesion.PaginaAsync(cliente, "/Administracion/TablaPermisos");
        Assert.Contains("id=\"tabla-permisos\"", permisos);
        Assert.Contains("Rechazar solicitudes de emergencia pendientes (PC-04)", permisos);
    }

    [Theory]
    [InlineData("admin", true)]
    [InlineData("operador", true)]
    [InlineData("visor", false)]
    [InlineData("solicitante", false)]
    public async Task ElFormularioDeTurnoManualSoloApareceSiSePuedeUsar(string usuario, bool aparece)
    {
        using var cliente = await _fabrica.ClienteConSesionAsync(usuario);

        string pagina = await Sesion.PaginaAsync(cliente, "/");

        Assert.Equal(aparece, pagina.Contains("id=\"form-turno-manual\""));
    }

    [Theory]
    [InlineData("visor")]
    [InlineData("solicitante")]
    public async Task UnaPeticionDirectaSinPermisoSeRechazaYNoSeRegistra(string usuario)
    {
        using var cliente = await _fabrica.ClienteConSesionAsync(usuario);
        // Token válido de la propia sesión (del formulario «Cerrar sesión»): la petición está
        // bien formada, pero el perfil no tiene permiso.
        string token = await Sesion.TokenDeAsync(cliente, "/");
        string motivo = $"Petición directa de {usuario}";
        int idAdmin = _fabrica.IdDe("admin");

        var turno = await Sesion.EnviarAsync(cliente, "/Acciones/TurnoManual", token,
            ("TurnoManual.Interseccion", "A"), ("TurnoManual.Acceso", "Norte"), ("TurnoManual.Motivo", motivo));
        var crear = await Sesion.EnviarAsync(cliente, "/Administracion/Crear", token,
            ("NombreUsuario", "intruso"), ("Perfil", "Administrador"),
            ("Contrasena", "Clave-intrusa-1"), ("ConfirmarContrasena", "Clave-intrusa-1"), ("Habilitado", "true"));
        var deshabilitar = await Sesion.EnviarAsync(cliente, $"/Administracion/Deshabilitar/{idAdmin}", token);

        Assert.Equal(HttpStatusCode.Forbidden, turno.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, crear.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, deshabilitar.StatusCode);
        Assert.False(_fabrica.EnBase(bd => bd.AccionesManuales.Any(a => a.Motivo == motivo)));
        Assert.False(_fabrica.EnBase(bd => bd.Usuarios.Any(u => u.NombreUsuario == "intruso")));
        Assert.True(_fabrica.EnBase(bd => bd.Usuarios.Single(u => u.Id == idAdmin).Habilitado));
    }

    [Fact]
    public async Task ElOperadorNoPuedeAdministrarCuentasNiConPeticionDirecta()
    {
        using var cliente = await _fabrica.ClienteConSesionAsync("operador");
        string token = await Sesion.TokenDeAsync(cliente, "/");
        int idVisor = _fabrica.IdDe("visor");

        var editar = await Sesion.EnviarAsync(cliente, "/Administracion/Editar", token,
            ("Id", idVisor.ToString()), ("Perfil", "Administrador"), ("Habilitado", "true"));
        var eliminar = await Sesion.EnviarAsync(cliente, $"/Administracion/Eliminar/{idVisor}", token);

        Assert.Equal(HttpStatusCode.Forbidden, editar.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, eliminar.StatusCode);
        Assert.Equal(PerfilUsuario.Visualizador, _fabrica.EnBase(bd => bd.Usuarios.Single(u => u.Id == idVisor).Perfil));
    }

    [Fact]
    public async Task UnFormularioSinTokenAntifalsificacionSeRechaza()
    {
        using var cliente = await _fabrica.ClienteConSesionAsync("admin");

        var respuesta = await Sesion.EnviarAsync(cliente, "/Administracion/Crear", null,
            ("NombreUsuario", "sin.token"), ("Perfil", "Visualizador"),
            ("Contrasena", "Clave-sin-token-1"), ("ConfirmarContrasena", "Clave-sin-token-1"), ("Habilitado", "true"));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.False(_fabrica.EnBase(bd => bd.Usuarios.Any(u => u.NombreUsuario == "sin.token")));
    }

    // ------------------------------------------------------------------
    // Turno manual: siempre queda registrado (sección 8.4)
    // ------------------------------------------------------------------

    [Theory]
    [InlineData("operador", "Sur")]
    [InlineData("admin", "Este")]
    public async Task ElTurnoManualQuedaRegistradoAunqueNoHayaConexion(string usuario, string acceso)
    {
        using var cliente = await _fabrica.ClienteConSesionAsync(usuario);
        string token = await Sesion.TokenDeAsync(cliente, "/");
        string motivo = $"Prueba de {usuario} sin conexión";

        var respuesta = await Sesion.EnviarAsync(cliente, "/Acciones/TurnoManual", token,
            ("TurnoManual.Interseccion", "A"), ("TurnoManual.Acceso", acceso), ("TurnoManual.Motivo", motivo));
        string pagina = await Sesion.SeguirAsync(cliente, respuesta);

        Assert.Contains($"Turno manual para {acceso} rechazado: No hay conexión con el controlador", pagina);
        var accion = _fabrica.EnBase(bd => bd.AccionesManuales
            .Where(a => a.Motivo == motivo)
            .Select(a => new { a.UsuarioId, a.Acceso.Orientacion, Interseccion = a.Acceso.Interseccion.Codigo, a.Resultado, a.DetalleResultado, a.EstadoPrevio, a.Origen })
            .Single());
        Assert.Equal(_fabrica.IdDe(usuario), accion.UsuarioId);
        Assert.Equal(Enum.Parse<Orientacion>(acceso), accion.Orientacion);
        Assert.Equal("A", accion.Interseccion);
        Assert.Equal(ResultadoAccion.Rechazada, accion.Resultado);
        Assert.Equal("No hay conexión con el controlador: la orden no se envió.", accion.DetalleResultado);
        Assert.StartsWith("Sin datos actualizados", accion.EstadoPrevio);
        Assert.Equal(OrigenDatos.Real, accion.Origen);
    }

    [Theory]
    [InlineData("A", "")]   // sin motivo
    [InlineData("C", "Intersección que no existe")]   // solo hay A y B
    public async Task UnTurnoManualInvalidoNoSeRegistra(string interseccion, string motivo)
    {
        using var cliente = await _fabrica.ClienteConSesionAsync("operador");
        string token = await Sesion.TokenDeAsync(cliente, "/");
        int antes = _fabrica.EnBase(bd => bd.AccionesManuales.Count());

        var respuesta = await Sesion.EnviarAsync(cliente, "/Acciones/TurnoManual", token,
            ("TurnoManual.Interseccion", interseccion), ("TurnoManual.Acceso", "Norte"), ("TurnoManual.Motivo", motivo));
        string pagina = await Sesion.SeguirAsync(cliente, respuesta);

        Assert.Contains(motivo == "" ? "Escriba el motivo del turno manual." : "Intersección no válida: elijan A o B.", pagina);
        Assert.Equal(antes, _fabrica.EnBase(bd => bd.AccionesManuales.Count()));
    }

    [Fact]
    public async Task ConElEmuladorElTurnoManualLlegaAlControladorYGuardaSuRespuesta()
    {
        await using var fabrica = new FabricaAplicacionConEmulador();
        using var cliente = await fabrica.ClienteConSesionAsync("operador");
        var estado = fabrica.Services.GetRequiredService<EstadoIntersecciones>();
        Assert.True(await Esperar.HastaAsync(() => estado.ObtenerA().DatosActualizados, TimeSpan.FromSeconds(10)));
        string token = await Sesion.TokenDeAsync(cliente, "/");

        var respuesta = await Sesion.EnviarAsync(cliente, "/Acciones/TurnoManual", token,
            ("TurnoManual.Interseccion", "A"), ("TurnoManual.Acceso", "Norte"), ("TurnoManual.Motivo", "Prueba con el emulador"));
        string pagina = await Sesion.SeguirAsync(cliente, respuesta);

        // Sin tráfico, el controlador (como el firmware) rechaza la orden: no hay vehículos en N.
        Assert.Contains("Turno manual para Norte rechazado: Sin vehiculos detectados en N", pagina);
        var accion = fabrica.EnBase(bd => bd.AccionesManuales.Single());
        Assert.Equal(ResultadoAccion.Rechazada, accion.Resultado);
        Assert.Equal("Sin vehiculos detectados en N", accion.DetalleResultado);
        Assert.Equal(OrigenDatos.Emulado, accion.Origen);
        Assert.Contains("origen: Emulado", accion.EstadoPrevio);
    }
}
