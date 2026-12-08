using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Semaforos_Inteligentes.Web.Data;
using Semaforos_Inteligentes.Web.Entities;
using Semaforos_Inteligentes.Web.Services.Cuentas;

namespace Semaforos_Inteligentes.Tests;

// Reglas de las cuentas (ServicioCuentas) con una base en memoria, y el primer
// administrador (PC-12) con la aplicación completa.
public class CuentasTests
{
    private const string Clave = "Clave-de-prueba-1";

    private readonly RelojFalso _reloj = new();
    private readonly PasswordHasher<Usuario> _hasher = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // ------------------------------------------------------------------
    // Primer administrador (PC-12)
    // ------------------------------------------------------------------

    [Fact]
    public async Task ElAdministradorInicialSeCreaUnaSolaVez()
    {
        using var bd = NuevaBase();
        var cuentas = new ServicioCuentas(bd, _hasher, _reloj);

        var primera = await cuentas.CrearAdministradorInicialAsync(" primer.admin ", "Clave-inicial-1", Ct);
        var segunda = await cuentas.CrearAdministradorInicialAsync("otro.admin", "Otra-clave-123", Ct);

        Assert.True(primera.Exito);
        Assert.True(segunda.Exito);
        Assert.Equal("Ya existe un administrador; no se crea otro.", segunda.Mensaje);
        var admin = Assert.Single(bd.Usuarios.AsNoTracking());
        Assert.Equal("primer.admin", admin.NombreUsuario);
        Assert.Equal(PerfilUsuario.Administrador, admin.Perfil);
        Assert.True(admin.Habilitado);
        Assert.DoesNotContain("Clave-inicial-1", admin.HashContrasena);
        Assert.NotEqual(PasswordVerificationResult.Failed, _hasher.VerifyHashedPassword(admin, admin.HashContrasena, "Clave-inicial-1"));
        var cambio = Assert.Single(bd.CambiosConfiguracion.AsNoTracking());
        Assert.Equal("Administrador inicial creado al arrancar (user secrets)", cambio.Detalle);
        Assert.Equal(admin.Id, cambio.UsuarioId);
        Assert.Equal(_reloj.Ahora.UtcDateTime, cambio.FechaUtc);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", "")]
    [InlineData("admin", "")]
    [InlineData("   ", Clave)]
    public async Task SinAdminInicialConfiguradoSoloLoAvisa(string? usuario, string? contrasena)
    {
        using var bd = NuevaBase();

        var resultado = await new ServicioCuentas(bd, _hasher, _reloj).CrearAdministradorInicialAsync(usuario, contrasena, Ct);

        Assert.False(resultado.Exito);
        Assert.Contains("AdminInicial", resultado.Mensaje);
        Assert.Empty(bd.Usuarios);
    }

    [Theory]
    [InlineData("admin", "corta", "La contraseña debe tener entre 8 y 100 caracteres.")]
    [InlineData("Ádmin", Clave, "El nombre de usuario debe tener de 3 a 50 caracteres")]
    public async Task UnAdminInicialInvalidoNoSeCrea(string usuario, string contrasena, string error)
    {
        using var bd = NuevaBase();

        var resultado = await new ServicioCuentas(bd, _hasher, _reloj).CrearAdministradorInicialAsync(usuario, contrasena, Ct);

        Assert.False(resultado.Exito);
        Assert.StartsWith("No se pudo crear el administrador inicial:", resultado.Mensaje);
        Assert.Contains(error, resultado.Mensaje);
        Assert.Empty(bd.Usuarios);
    }

    [Fact]
    public async Task AlArrancarSinCuentasSeCreaElAdministradorDeLosUserSecrets()
    {
        await using var fabrica = new FabricaAplicacionSinCuentas();

        // El administrador se crea en segundo plano, al arrancar.
        Assert.True(await Esperar.HastaAsync(() => fabrica.EnBase(bd => bd.Usuarios.Any()), TimeSpan.FromSeconds(10)));
        using var cliente = await fabrica.ClienteConSesionAsync(FabricaAplicacionSinCuentas.AdministradorInicial);

        string pagina = await Sesion.PaginaAsync(cliente, "/");
        Assert.Contains($"{FabricaAplicacionSinCuentas.AdministradorInicial} (Administrador)", pagina);
        Assert.Contains("id=\"menu-administracion\"", pagina);
        Assert.Equal("Administrador inicial creado al arrancar (user secrets)",
            fabrica.EnBase(bd => bd.CambiosConfiguracion.Single().Detalle));
    }

    [Fact]
    public async Task SinCuentasNiAdminInicialLaPaginaDeInicioDeSesionExplicaQueHacer()
    {
        await using var fabrica = new FabricaAplicacionSinCuentas(conAdminInicial: false);
        using var cliente = fabrica.Cliente();

        string pagina = await Sesion.PaginaAsync(cliente, "/Cuenta/IniciarSesion");

        Assert.Contains("Todavía no hay cuentas.", pagina);
        Assert.Contains("docs/usuarios-y-permisos.md", pagina);
        Assert.Equal(0, fabrica.EnBase(bd => bd.Usuarios.Count()));
    }

    // ------------------------------------------------------------------
    // Inicio de sesión
    // ------------------------------------------------------------------

    [Fact]
    public async Task SoloSeDiceQueLaCuentaEstaDeshabilitadaSiLaContrasenaEsCorrecta()
    {
        using var bd = NuevaBase();
        var cuentas = new ServicioCuentas(bd, _hasher, _reloj);
        Agregar(bd, "activa", PerfilUsuario.Operador, true);
        Agregar(bd, "apagada", PerfilUsuario.Operador, false);

        var (correcto, cuenta) = await cuentas.AutenticarAsync("activa", Clave, Ct);
        var (incorrecto, _) = await cuentas.AutenticarAsync("activa", "otra-clave-cualquiera", Ct);
        var (inexistente, _) = await cuentas.AutenticarAsync("nadie", Clave, Ct);
        var (deshabilitada, _) = await cuentas.AutenticarAsync("apagada", Clave, Ct);
        var (deshabilitadaYMal, _) = await cuentas.AutenticarAsync("apagada", "otra-clave-cualquiera", Ct);

        Assert.Equal(ResultadoInicioSesion.Correcto, correcto);
        Assert.Equal(PerfilUsuario.Operador, cuenta!.Perfil);
        Assert.Equal(ResultadoInicioSesion.Incorrecto, incorrecto);
        Assert.Equal(ResultadoInicioSesion.Incorrecto, inexistente);
        Assert.Equal(ResultadoInicioSesion.Deshabilitada, deshabilitada);
        Assert.Equal(ResultadoInicioSesion.Incorrecto, deshabilitadaYMal);
        var evento = Assert.Single(bd.EventosSesion.AsNoTracking());   // solo el inicio correcto queda registrado
        Assert.Equal(cuenta.Id, evento.UsuarioId);
        Assert.Equal(TipoEventoSesion.Inicio, evento.Tipo);
    }

    // ------------------------------------------------------------------
    // Validaciones
    // ------------------------------------------------------------------

    [Theory]
    [InlineData("ana.perez", true)]
    [InlineData("op_2", true)]
    [InlineData("A-1", true)]
    [InlineData("ab", false)]
    [InlineData("José", false)]
    [InlineData("con espacio", false)]
    [InlineData("correo@dominio", false)]
    public void FormatoDelNombreDeUsuario(string nombre, bool valido)
    {
        Assert.Equal(valido, ServicioCuentas.ValidarNombreUsuario(nombre) is null);
    }

    [Theory]
    [InlineData(7, false)]
    [InlineData(8, true)]
    [InlineData(100, true)]
    [InlineData(101, false)]
    public void LargoDeLaContrasena(int largo, bool valida)
    {
        Assert.Equal(valida, ServicioCuentas.ValidarContrasena(new string('x', largo)) is null);
    }

    [Fact]
    public void UnNombreDeUsuarioDeMasDe50CaracteresNoEsValido()
    {
        Assert.Null(ServicioCuentas.ValidarNombreUsuario(new string('a', 50)));
        Assert.NotNull(ServicioCuentas.ValidarNombreUsuario(new string('a', 51)));
    }

    // ------------------------------------------------------------------
    // Administración
    // ------------------------------------------------------------------

    [Fact]
    public async Task DebeQuedarAlMenosUnAdministradorHabilitado()
    {
        // En la aplicación nadie puede quitarse el perfil a sí mismo; esta regla es la
        // segunda barrera, por si alguna vez el responsable no fuera un administrador.
        using var bd = NuevaBase();
        var cuentas = new ServicioCuentas(bd, _hasher, _reloj);
        int admin = Agregar(bd, "admin", PerfilUsuario.Administrador, true);
        int otro = Agregar(bd, "otro", PerfilUsuario.Operador, true);

        var resultados = new[]
        {
            await cuentas.ModificarAsync(otro, admin, PerfilUsuario.Operador, true, null, Ct),
            await cuentas.CambiarHabilitadoAsync(otro, admin, false, Ct),
            await cuentas.EliminarAsync(otro, admin, Ct),
        };

        Assert.All(resultados, resultado =>
        {
            Assert.False(resultado.Exito);
            Assert.Equal("Debe quedar al menos un administrador habilitado.", resultado.Mensaje);
        });
        var cuenta = bd.Usuarios.AsNoTracking().Single(u => u.Id == admin);
        Assert.Equal(PerfilUsuario.Administrador, cuenta.Perfil);
        Assert.True(cuenta.Habilitado);
        Assert.Empty(bd.CambiosConfiguracion);
    }

    [Fact]
    public async Task SinCambiosNoSeRegistraNada()
    {
        using var bd = NuevaBase();
        var cuentas = new ServicioCuentas(bd, _hasher, _reloj);
        int admin = Agregar(bd, "admin", PerfilUsuario.Administrador, true);
        int visor = Agregar(bd, "visor", PerfilUsuario.Visualizador, true);

        var resultado = await cuentas.ModificarAsync(admin, visor, PerfilUsuario.Visualizador, true, null, Ct);

        Assert.True(resultado.Exito);
        Assert.Equal("No había cambios que guardar.", resultado.Mensaje);
        Assert.Empty(bd.CambiosConfiguracion);
    }

    [Fact]
    public async Task CualquierRegistroCuentaComoHistorial()
    {
        using var bd = NuevaBase();
        var cuentas = new ServicioCuentas(bd, _hasher, _reloj);
        int admin = Agregar(bd, "admin", PerfilUsuario.Administrador, true);
        int nueva = Agregar(bd, "nueva", PerfilUsuario.Visualizador, true);
        int responsable = Agregar(bd, "responsable", PerfilUsuario.Administrador, true);
        int parametros = Agregar(bd, "parametros", PerfilUsuario.Administrador, true);

        // «responsable» hizo un cambio y «parametros» modificó un parámetro.
        await cuentas.CambiarHabilitadoAsync(responsable, nueva, false, Ct);
        var parametro = bd.Parametros.First();
        parametro.ModificadoPorId = parametros;
        bd.SaveChanges();

        Assert.False(await cuentas.TieneHistorialAsync(admin, Ct));
        Assert.True(await cuentas.TieneHistorialAsync(responsable, Ct));
        Assert.True(await cuentas.TieneHistorialAsync(parametros, Ct));
        var eliminar = await cuentas.EliminarAsync(admin, parametros, Ct);
        Assert.False(eliminar.Exito);
        Assert.Contains("Deshabilítela en su lugar.", eliminar.Mensaje);
        Assert.True(bd.Usuarios.Any(u => u.Id == parametros));
    }

    private static SemaforosContext NuevaBase()
    {
        var opciones = new DbContextOptionsBuilder<SemaforosContext>()
            .UseInMemoryDatabase("Cuentas-" + Guid.NewGuid())
            .Options;
        var bd = new SemaforosContext(opciones);
        bd.Database.EnsureCreated();   // datos de referencia (parámetros, accesos...)
        return bd;
    }

    private int Agregar(SemaforosContext bd, string nombre, PerfilUsuario perfil, bool habilitado)
    {
        var usuario = new Usuario { NombreUsuario = nombre, Perfil = perfil, Habilitado = habilitado };
        usuario.HashContrasena = _hasher.HashPassword(usuario, Clave);
        bd.Usuarios.Add(usuario);
        bd.SaveChanges();
        return usuario.Id;
    }
}
