using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Semaforos_Inteligentes.Web.Entities;

namespace Semaforos_Inteligentes.Tests;

// Prueba P-08 (sección 10): crear, modificar y deshabilitar una cuenta; los cambios se
// guardan, quedan en el historial con el administrador responsable y los permisos se
// aplican enseguida, también en las sesiones que ya estaban abiertas.
// Cada prueba usa su propia aplicación (y su propia base en memoria), porque cambia cuentas.
public class AdministracionTests
{
    private const string ClaveNueva = "Clave-nueva-123";

    [Fact]
    public async Task ElAdministradorCreaUnaCuentaQuePuedeIniciarSesionConSuPerfil()
    {
        await using var fabrica = new FabricaAplicacion();
        using var admin = await fabrica.ClienteConSesionAsync("admin");

        var respuesta = await CrearCuentaAsync(admin, "nueva.operadora", "Operador", ClaveNueva, ClaveNueva);
        string lista = await Sesion.SeguirAsync(admin, respuesta);

        Assert.Contains("Se creó la cuenta «nueva.operadora».", lista);
        var cuenta = fabrica.EnBase(bd => bd.Usuarios.Single(u => u.NombreUsuario == "nueva.operadora"));
        Assert.Equal(PerfilUsuario.Operador, cuenta.Perfil);
        Assert.True(cuenta.Habilitado);
        Assert.DoesNotContain(ClaveNueva, cuenta.HashContrasena);   // solo se guarda el hash
        var hasher = fabrica.Services.GetRequiredService<IPasswordHasher<Usuario>>();
        Assert.NotEqual(PasswordVerificationResult.Failed, hasher.VerifyHashedPassword(cuenta, cuenta.HashContrasena, ClaveNueva));

        var cambio = fabrica.EnBase(bd => bd.CambiosConfiguracion.Single(c => c.Elemento == "nueva.operadora"));
        Assert.Equal(CategoriaCambio.Usuario, cambio.Categoria);
        Assert.Equal("Cuenta creada", cambio.Detalle);
        Assert.Equal("Operador; habilitada", cambio.ValorNuevo);
        Assert.Equal(fabrica.IdDe("admin"), cambio.UsuarioId);

        using var nueva = await fabrica.ClienteConSesionAsync("nueva.operadora", ClaveNueva);
        Assert.Contains("id=\"form-turno-manual\"", await Sesion.PaginaAsync(nueva, "/"));
        var administracion = await nueva.GetAsync("/Administracion/Usuarios", TestContext.Current.CancellationToken);
        Assert.Contains("/Cuenta/AccesoDenegado", administracion.Headers.Location!.ToString());
    }

    [Theory]
    [InlineData("OPERADOR", ClaveNueva, ClaveNueva, "Ya existe una cuenta llamada «OPERADOR».")]
    [InlineData("José", ClaveNueva, ClaveNueva, "El nombre de usuario debe tener de 3 a 50 caracteres")]
    [InlineData("corta", "1234567", "1234567", "La contraseña debe tener entre 8 y 100 caracteres.")]
    [InlineData("distinta", ClaveNueva, "Otra-clave-456", "Las contraseñas no coinciden.")]
    public async Task UnaCuentaInvalidaNoSeCrea(string nombre, string contrasena, string confirmacion, string error)
    {
        await using var fabrica = new FabricaAplicacion();
        using var admin = await fabrica.ClienteConSesionAsync("admin");
        int antes = fabrica.EnBase(bd => bd.Usuarios.Count());

        var respuesta = await CrearCuentaAsync(admin, nombre, "Visualizador", contrasena, confirmacion);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);   // vuelve al formulario con el error
        Assert.Contains(error, await Sesion.TextoAsync(respuesta));
        Assert.Equal(antes, fabrica.EnBase(bd => bd.Usuarios.Count()));
        Assert.Equal(0, fabrica.EnBase(bd => bd.CambiosConfiguracion.Count()));
    }

    [Fact]
    public async Task ElCambioDePerfilSeAplicaEnLaSesionYaAbierta()
    {
        await using var fabrica = new FabricaAplicacion();
        using var visor = await fabrica.ClienteConSesionAsync("visor");
        Assert.DoesNotContain("id=\"form-turno-manual\"", await Sesion.PaginaAsync(visor, "/"));
        using var admin = await fabrica.ClienteConSesionAsync("admin");
        int idVisor = fabrica.IdDe("visor");

        var respuesta = await EditarCuentaAsync(admin, idVisor, "Operador", habilitado: true);
        Assert.Contains("Se guardaron los cambios de «visor».", await Sesion.SeguirAsync(admin, respuesta));

        // La misma sesión del visor, sin volver a entrar: ya tiene el perfil nuevo.
        string pagina = await Sesion.PaginaAsync(visor, "/");
        Assert.Contains("visor (Operador)", pagina);
        Assert.Contains("id=\"form-turno-manual\"", pagina);
        var cambio = fabrica.EnBase(bd => bd.CambiosConfiguracion.Single(c => c.Detalle == "Perfil cambiado"));
        Assert.Equal("visor", cambio.Elemento);
        Assert.Equal("Visualizador", cambio.ValorAnterior);
        Assert.Equal("Operador", cambio.ValorNuevo);
        Assert.Equal(fabrica.IdDe("admin"), cambio.UsuarioId);
    }

    [Fact]
    public async Task DeshabilitarCierraLaSesionAbiertaYHabilitarDevuelveElAcceso()
    {
        await using var fabrica = new FabricaAplicacion();
        using var operador = await fabrica.ClienteConSesionAsync("operador");
        string tokenOperador = await Sesion.TokenDeAsync(operador, "/");
        using var admin = await fabrica.ClienteConSesionAsync("admin");
        int idOperador = fabrica.IdDe("operador");

        string tokenAdmin = await Sesion.TokenDeAsync(admin, "/Administracion/Usuarios");
        var deshabilitar = await Sesion.EnviarAsync(admin, $"/Administracion/Deshabilitar/{idOperador}", tokenAdmin);
        Assert.Contains("Se guardaron los cambios de «operador».", await Sesion.SeguirAsync(admin, deshabilitar));
        Assert.False(fabrica.EnBase(bd => bd.Usuarios.Single(u => u.Id == idOperador).Habilitado));
        Assert.Equal("Cuenta deshabilitada", fabrica.EnBase(bd => bd.CambiosConfiguracion.Single(c => c.Elemento == "operador").Detalle));

        // La sesión que el operador tenía abierta deja de servir enseguida.
        var pagina = await operador.GetAsync("/", TestContext.Current.CancellationToken);
        Assert.Contains("/Cuenta/IniciarSesion", pagina.Headers.Location!.ToString());
        var turno = await Sesion.EnviarAsync(operador, "/Acciones/TurnoManual", tokenOperador,
            ("TurnoManual.Interseccion", "A"), ("TurnoManual.Acceso", "Norte"), ("TurnoManual.Motivo", "Después de deshabilitada"));
        Assert.Equal(HttpStatusCode.Unauthorized, turno.StatusCode);
        Assert.Equal(0, fabrica.EnBase(bd => bd.AccionesManuales.Count()));
        var otraVez = await Sesion.IniciarAsync(fabrica.Cliente(), "operador", FabricaAplicacion.ContrasenaDePrueba);
        Assert.Contains("La cuenta está deshabilitada", await Sesion.TextoAsync(otraVez));

        tokenAdmin = await Sesion.TokenDeAsync(admin, "/Administracion/Usuarios");
        var habilitar = await Sesion.EnviarAsync(admin, $"/Administracion/Habilitar/{idOperador}", tokenAdmin);
        Assert.Equal(HttpStatusCode.Redirect, habilitar.StatusCode);
        using var deNuevo = await fabrica.ClienteConSesionAsync("operador");
        Assert.Contains("id=\"form-turno-manual\"", await Sesion.PaginaAsync(deNuevo, "/"));
    }

    [Fact]
    public async Task CambiarLaContrasenaNoLaGuardaEnElHistorial()
    {
        await using var fabrica = new FabricaAplicacion();
        using var admin = await fabrica.ClienteConSesionAsync("admin");
        int idVisor = fabrica.IdDe("visor");

        var respuesta = await EditarCuentaAsync(admin, idVisor, "Visualizador", habilitado: true, ClaveNueva);
        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);

        var cambio = fabrica.EnBase(bd => bd.CambiosConfiguracion.Single(c => c.Elemento == "visor"));
        Assert.Equal("Contraseña cambiada", cambio.Detalle);
        Assert.Null(cambio.ValorAnterior);
        Assert.Null(cambio.ValorNuevo);
        var conLaAnterior = await Sesion.IniciarAsync(fabrica.Cliente(), "visor", FabricaAplicacion.ContrasenaDePrueba);
        Assert.Equal(HttpStatusCode.OK, conLaAnterior.StatusCode);   // ya no sirve
        using var conLaNueva = await fabrica.ClienteConSesionAsync("visor", ClaveNueva);
    }

    [Fact]
    public async Task UnaCuentaSinHistorialSeEliminaYUnaConHistorialNo()
    {
        await using var fabrica = new FabricaAplicacion();
        using (await fabrica.ClienteConSesionAsync("visor")) { }   // el visor ya inició sesión una vez: tiene historial
        using var admin = await fabrica.ClienteConSesionAsync("admin");
        int idVisor = fabrica.IdDe("visor");
        int idSolicitante = fabrica.IdDe("solicitante");

        // La lista solo ofrece «Eliminar» para la cuenta sin historial.
        string lista = await Sesion.PaginaAsync(admin, "/Administracion/Usuarios");
        Assert.Contains($"action=\"/Administracion/Eliminar/{idSolicitante}\"", lista);
        Assert.DoesNotContain($"action=\"/Administracion/Eliminar/{idVisor}\"", lista);

        // F0-11: aunque se envíe la petición directamente, la cuenta con historial no se elimina.
        string token = await Sesion.TokenDeAsync(admin, "/Administracion/Usuarios");
        var conHistorial = await Sesion.EnviarAsync(admin, $"/Administracion/Eliminar/{idVisor}", token);
        Assert.Contains("«visor» tiene historial", await Sesion.SeguirAsync(admin, conHistorial));
        Assert.True(fabrica.EnBase(bd => bd.Usuarios.Any(u => u.Id == idVisor)));

        token = await Sesion.TokenDeAsync(admin, "/Administracion/Usuarios");
        var sinHistorial = await Sesion.EnviarAsync(admin, $"/Administracion/Eliminar/{idSolicitante}", token);
        Assert.Contains("Se eliminó la cuenta «solicitante».", await Sesion.SeguirAsync(admin, sinHistorial));
        Assert.False(fabrica.EnBase(bd => bd.Usuarios.Any(u => u.Id == idSolicitante)));
        var cambio = fabrica.EnBase(bd => bd.CambiosConfiguracion.Single(c => c.Detalle == "Cuenta eliminada"));
        Assert.Equal("solicitante", cambio.Elemento);
        Assert.Equal("Solicitante de emergencia; habilitada", cambio.ValorAnterior);
        Assert.Equal(fabrica.IdDe("admin"), cambio.UsuarioId);
    }

    [Fact]
    public async Task ElAdministradorNoPuedeQuitarseElPerfilNiDeshabilitarseNiEliminarse()
    {
        await using var fabrica = new FabricaAplicacion();
        using var admin = await fabrica.ClienteConSesionAsync("admin");
        int idAdmin = fabrica.IdDe("admin");

        var perfil = await EditarCuentaAsync(admin, idAdmin, "Operador", habilitado: true);
        Assert.Equal(HttpStatusCode.OK, perfil.StatusCode);
        Assert.Contains("No puede cambiar su propio perfil ni deshabilitar su propia cuenta.", await Sesion.TextoAsync(perfil));

        string token = await Sesion.TokenDeAsync(admin, "/Administracion/Usuarios");
        var deshabilitar = await Sesion.EnviarAsync(admin, $"/Administracion/Deshabilitar/{idAdmin}", token);
        Assert.Contains("No puede cambiar su propio perfil ni deshabilitar su propia cuenta.", await Sesion.SeguirAsync(admin, deshabilitar));

        token = await Sesion.TokenDeAsync(admin, "/Administracion/Usuarios");
        var eliminar = await Sesion.EnviarAsync(admin, $"/Administracion/Eliminar/{idAdmin}", token);
        Assert.Contains("No puede eliminar su propia cuenta.", await Sesion.SeguirAsync(admin, eliminar));

        var cuenta = fabrica.EnBase(bd => bd.Usuarios.Single(u => u.Id == idAdmin));
        Assert.Equal(PerfilUsuario.Administrador, cuenta.Perfil);
        Assert.True(cuenta.Habilitado);
        Assert.Equal(0, fabrica.EnBase(bd => bd.CambiosConfiguracion.Count()));

        // Su propia contraseña sí la puede cambiar.
        var contrasena = await EditarCuentaAsync(admin, idAdmin, "Administrador", habilitado: true, ClaveNueva);
        Assert.Equal(HttpStatusCode.Redirect, contrasena.StatusCode);
    }

    [Fact]
    public async Task UnSegundoAdministradorPuedeDeshabilitarAlPrimero()
    {
        await using var fabrica = new FabricaAplicacion();
        using var admin = await fabrica.ClienteConSesionAsync("admin");
        await CrearCuentaAsync(admin, "admin2", "Administrador", ClaveNueva, ClaveNueva);
        using var admin2 = await fabrica.ClienteConSesionAsync("admin2", ClaveNueva);
        int idAdmin = fabrica.IdDe("admin");

        string token = await Sesion.TokenDeAsync(admin2, "/Administracion/Usuarios");
        var respuesta = await Sesion.EnviarAsync(admin2, $"/Administracion/Deshabilitar/{idAdmin}", token);

        Assert.Contains("Se guardaron los cambios de «admin».", await Sesion.SeguirAsync(admin2, respuesta));
        var sinAcceso = await admin.GetAsync("/Administracion/Usuarios", TestContext.Current.CancellationToken);
        Assert.Contains("/Cuenta/IniciarSesion", sinAcceso.Headers.Location!.ToString());
    }

    private static async Task<HttpResponseMessage> CrearCuentaAsync(HttpClient admin, string nombre, string perfil,
        string contrasena, string confirmacion)
    {
        string token = await Sesion.TokenDeAsync(admin, "/Administracion/Crear");
        return await Sesion.EnviarAsync(admin, "/Administracion/Crear", token,
            ("NombreUsuario", nombre), ("Perfil", perfil), ("Contrasena", contrasena),
            ("ConfirmarContrasena", confirmacion), ("Habilitado", "true"));
    }

    private static async Task<HttpResponseMessage> EditarCuentaAsync(HttpClient admin, int id, string perfil, bool habilitado,
        string? nuevaContrasena = null)
    {
        string token = await Sesion.TokenDeAsync(admin, $"/Administracion/Editar/{id}");
        return await Sesion.EnviarAsync(admin, "/Administracion/Editar", token,
            ("Id", id.ToString()), ("Perfil", perfil), ("Habilitado", habilitado ? "true" : "false"),
            ("NuevaContrasena", nuevaContrasena ?? ""), ("ConfirmarContrasena", nuevaContrasena ?? ""));
    }
}
