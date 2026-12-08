using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Semaforos_Inteligentes.Web.Data;
using Semaforos_Inteligentes.Web.Entities;
using Semaforos_Inteligentes.Web.Services.Arduino;
using Semaforos_Inteligentes.Web.Services.Arduino.Protocolo;
using Semaforos_Inteligentes.Web.Services.Registro;

namespace Semaforos_Inteligentes.Tests;

/// <summary>
/// Arranca la aplicación web en memoria para las pruebas, sin tocar nada real:
/// <list type="bullet">
/// <item>la base de datos es una base EN MEMORIA de Entity Framework, solo para las pruebas
/// (nunca se toca un SQL Server real);</item>
/// <item>el puerto COM queda vacío y el emulador apagado (ninguna prueba abre un puerto USB);</item>
/// <item>la intersección B arranca sin tráfico, para que las pruebas sean repetibles;</item>
/// <item>los eventos y los parámetros usan almacenes falsos en memoria;</item>
/// <item>hay una cuenta de prueba por perfil, más una deshabilitada, todas con la misma contraseña de prueba.</item>
/// </list>
/// </summary>
public class FabricaAplicacion : WebApplicationFactory<Program>
{
    public const string CadenaSinServidor =
        "Server=127.0.0.1,1;Database=SinBaseDeDatos;Trusted_Connection=True;TrustServerCertificate=True;Connect Timeout=2";

    /// <summary>Contraseña de las cuentas de prueba (solo existe en esta base en memoria).</summary>
    public const string ContrasenaDePrueba = "Clave-de-prueba-1";

    public static readonly IReadOnlyList<(string Usuario, PerfilUsuario Perfil, bool Habilitado)> CuentasDePrueba =
    [
        ("admin", PerfilUsuario.Administrador, true),
        ("operador", PerfilUsuario.Operador, true),
        ("visor", PerfilUsuario.Visualizador, true),
        ("solicitante", PerfilUsuario.SolicitanteEmergencia, true),
        ("inactivo", PerfilUsuario.Operador, false),
    ];

    private readonly string _baseEnMemoria = "Pruebas-" + Guid.NewGuid();

    public AlmacenEventosFalso Almacen { get; } = new();

    protected virtual IReadOnlyDictionary<ParametroTiempo, int>? TiemposGuardados => ProveedorParametrosFalso.PorDefecto;

    /// <summary>Otros parámetros guardados (DESEMPATE, CORACT...); null = los valores por defecto del servidor.</summary>
    protected virtual IReadOnlyDictionary<string, string>? ValoresGuardados => null;

    /// <summary>Cuentas que se crean al arrancar (una subclase puede no crear ninguna).</summary>
    protected virtual IReadOnlyList<(string Usuario, PerfilUsuario Perfil, bool Habilitado)> Cuentas => CuentasDePrueba;

    protected virtual Dictionary<string, string?> Configuracion() => new()
    {
        ["ConnectionStrings:SemaforosInteligentes"] = CadenaSinServidor,
        ["Arduino:Puerto"] = "",
        ["Arduino:UsarEmulador"] = "false",
        ["AdminInicial:Usuario"] = "",
        ["AdminInicial:Contrasena"] = "",
        ["Simulacion:LlegadasPorMinutoB"] = "0",
    };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, configuracion) => configuracion.AddInMemoryCollection(Configuracion()));
        builder.ConfigureServices(servicios =>
        {
            servicios.RemoveAll<DbContextOptions<SemaforosContext>>();
            servicios.RemoveAll<IDbContextOptionsConfiguration<SemaforosContext>>();
            servicios.AddDbContext<SemaforosContext>(opciones => opciones.UseInMemoryDatabase(_baseEnMemoria));
            servicios.AddSingleton<IAlmacenEventos>(Almacen);
            servicios.AddSingleton<IProveedorParametros>(new ProveedorParametrosFalso(TiemposGuardados, ValoresGuardados));
            // En el primer lugar: así la base queda lista antes de que arranque cualquier
            // otro servicio (por ejemplo, el que revisa el administrador inicial).
            servicios.Insert(0, ServiceDescriptor.Singleton<IHostedService>(proveedor => new PreparadorBase(proveedor, Cuentas)));
        });
    }

    /// <summary>Consulta la base en memoria de la aplicación.</summary>
    public T EnBase<T>(Func<SemaforosContext, T> consulta)
    {
        using var ambito = Services.CreateScope();
        return consulta(ambito.ServiceProvider.GetRequiredService<SemaforosContext>());
    }

    public int IdDe(string usuario) => EnBase(bd => bd.Usuarios.Single(u => u.NombreUsuario == usuario).Id);

    /// <summary>Cliente que no sigue las redirecciones, para poder comprobarlas.</summary>
    public HttpClient Cliente() => CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    /// <summary>Cliente con la sesión iniciada como la cuenta indicada.</summary>
    public async Task<HttpClient> ClienteConSesionAsync(string usuario, string contrasena = ContrasenaDePrueba)
    {
        var cliente = Cliente();
        var respuesta = await Sesion.IniciarAsync(cliente, usuario, contrasena);
        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        return cliente;
    }

    /// <summary>
    /// Carga los datos de referencia (intersecciones, accesos, sensores, parámetros) y crea
    /// las cuentas de prueba. La base en memoria solo carga los datos de referencia si
    /// EnsureCreated es lo primero que se hace con ella; por eso corre antes que todo.
    /// </summary>
    private sealed class PreparadorBase(IServiceProvider proveedor,
        IReadOnlyList<(string Usuario, PerfilUsuario Perfil, bool Habilitado)> cuentas) : IHostedService
    {
        public Task StartAsync(CancellationToken cancellationToken)
        {
            using var ambito = proveedor.CreateScope();
            var bd = ambito.ServiceProvider.GetRequiredService<SemaforosContext>();
            bd.Database.EnsureCreated();
            var hasher = ambito.ServiceProvider.GetRequiredService<IPasswordHasher<Usuario>>();
            foreach (var (nombre, perfil, habilitado) in cuentas)
            {
                var usuario = new Usuario { NombreUsuario = nombre, Perfil = perfil, Habilitado = habilitado };
                usuario.HashContrasena = hasher.HashPassword(usuario, ContrasenaDePrueba);
                bd.Usuarios.Add(usuario);
            }
            bd.SaveChanges();
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}

/// <summary>
/// Igual, pero con el emulador de la intersección A activado (sin tráfico, para que
/// las pruebas sean repetibles) y con un VMAX guardado distinto del de fábrica.
/// <paramref name="valores"/> permite guardar otros parámetros; por ejemplo, tiempos de
/// coordinación más cortos para que las pruebas del corredor no tarden.
/// </summary>
public sealed class FabricaAplicacionConEmulador(IReadOnlyDictionary<string, string>? valores = null) : FabricaAplicacion
{
    public const int VmaxGuardado = 15000;

    protected override IReadOnlyDictionary<string, string>? ValoresGuardados => valores;

    protected override IReadOnlyDictionary<ParametroTiempo, int>? TiemposGuardados =>
        new Dictionary<ParametroTiempo, int>(ProveedorParametrosFalso.PorDefecto) { [ParametroTiempo.VMAX] = VmaxGuardado };

    protected override Dictionary<string, string?> Configuracion()
    {
        var configuracion = base.Configuracion();
        configuracion["Arduino:UsarEmulador"] = "true";
        configuracion["Arduino:EmuladorLlegadasPorMinuto"] = "0";
        return configuracion;
    }
}

/// <summary>
/// Con el verde de emergencia guardado en 1 s (EMG = 1000, el mínimo) para que las pruebas
/// de emergencias en B no esperen los 10 s de fábrica.
/// </summary>
public sealed class FabricaAplicacionEmergenciaCorta : FabricaAplicacion
{
    public const int EmgGuardado = 1000;

    protected override IReadOnlyDictionary<ParametroTiempo, int>? TiemposGuardados =>
        new Dictionary<ParametroTiempo, int>(ProveedorParametrosFalso.PorDefecto) { [ParametroTiempo.EMG] = EmgGuardado };
}

/// <summary>
/// Base sin ninguna cuenta, como la primera vez que se arranca la aplicación (PC-12):
/// con AdminInicial en la configuración (los user secrets completos) o sin él.
/// </summary>
public sealed class FabricaAplicacionSinCuentas(bool conAdminInicial = true) : FabricaAplicacion
{
    public const string AdministradorInicial = "primer.admin";

    protected override IReadOnlyList<(string Usuario, PerfilUsuario Perfil, bool Habilitado)> Cuentas => [];

    protected override Dictionary<string, string?> Configuracion()
    {
        var configuracion = base.Configuracion();
        if (conAdminInicial)
        {
            configuracion["AdminInicial:Usuario"] = AdministradorInicial;
            configuracion["AdminInicial:Contrasena"] = ContrasenaDePrueba;
        }
        return configuracion;
    }
}

/// <summary>Ayudas para iniciar sesión, leer páginas y enviar formularios con el token antifalsificación.</summary>
public static class Sesion
{
    private static readonly Regex Token = new("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"");

    /// <summary>Abre una página y devuelve el token antifalsificación de su formulario.</summary>
    public static async Task<string> TokenDeAsync(HttpClient cliente, string url)
    {
        string html = await cliente.GetStringAsync(url, TestContext.Current.CancellationToken);
        var coincidencia = Token.Match(html);
        Assert.True(coincidencia.Success, $"La página {url} no tiene un formulario con token antifalsificación.");
        return coincidencia.Groups[1].Value;
    }

    /// <summary>
    /// Abre una página y devuelve su HTML con las entidades decodificadas (la aplicación
    /// escribe «ñ» o «á» como entidades HTML; así las pruebas pueden buscar el texto tal cual).
    /// </summary>
    public static async Task<string> PaginaAsync(HttpClient cliente, string url)
    {
        var respuesta = await cliente.GetAsync(url, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return await TextoAsync(respuesta);
    }

    /// <summary>Lee la respuesta como texto con las entidades HTML decodificadas.</summary>
    public static async Task<string> TextoAsync(HttpResponseMessage respuesta) =>
        WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

    /// <summary>Comprueba que la respuesta es una redirección y abre la página de destino.</summary>
    public static async Task<string> SeguirAsync(HttpClient cliente, HttpResponseMessage respuesta)
    {
        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        return await PaginaAsync(cliente, respuesta.Headers.Location!.ToString());
    }

    public static async Task<HttpResponseMessage> IniciarAsync(HttpClient cliente, string usuario, string contrasena,
        string? returnUrl = null)
    {
        string token = await TokenDeAsync(cliente, "/Cuenta/IniciarSesion");
        var campos = new List<(string, string)> { ("NombreUsuario", usuario), ("Contrasena", contrasena) };
        if (returnUrl is not null)
        {
            campos.Add(("ReturnUrl", returnUrl));
        }
        return await EnviarAsync(cliente, "/Cuenta/IniciarSesion", token, [.. campos]);
    }

    /// <summary>Envía un formulario por POST (con token, o sin él para simular una petición directa).</summary>
    public static Task<HttpResponseMessage> EnviarAsync(HttpClient cliente, string url, string? token,
        params (string Campo, string Valor)[] campos)
    {
        var valores = campos.Select(c => new KeyValuePair<string, string>(c.Campo, c.Valor)).ToList();
        if (token is not null)
        {
            valores.Add(new("__RequestVerificationToken", token));
        }
        return cliente.PostAsync(url, new FormUrlEncodedContent(valores), TestContext.Current.CancellationToken);
    }
}
