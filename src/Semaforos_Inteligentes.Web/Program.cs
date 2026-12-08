using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Semaforos_Inteligentes.Web.Data;
using Semaforos_Inteligentes.Web.Entities;
using Semaforos_Inteligentes.Web.Services.Acciones;
using Semaforos_Inteligentes.Web.Services.Arduino;
using Semaforos_Inteligentes.Web.Services.BaseDatos;
using Semaforos_Inteligentes.Web.Services.Coordinacion;
using Semaforos_Inteligentes.Web.Services.Cuentas;
using Semaforos_Inteligentes.Web.Services.Emergencias;
using Semaforos_Inteligentes.Web.Services.Estado;
using Semaforos_Inteligentes.Web.Services.Historial;
using Semaforos_Inteligentes.Web.Services.Parametros;
using Semaforos_Inteligentes.Web.Services.Rendimiento;
using Semaforos_Inteligentes.Web.Services.Registro;
using Semaforos_Inteligentes.Web.Services.Simulacion;

var builder = WebApplication.CreateBuilder(args);

// Servicios de la aplicación. Todos los formularios POST exigen el token antifalsificación (8.2).
builder.Services.AddControllersWithViews(opciones => opciones.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));
builder.Services.AddSingleton(TimeProvider.System);

// Configuración de la conexión con el Arduino (sección "Arduino" de appsettings.json
// y de los user secrets, donde cada computadora pone su puerto COM).
builder.Services.Configure<OpcionesArduino>(builder.Configuration.GetSection(OpcionesArduino.Seccion));

// Base de datos (SQL Server). La cadena de conexión real va en los user secrets
// (ver database/README.md); appsettings.json solo trae un ejemplo.
builder.Services.AddDbContext<SemaforosContext>((servicios, opciones) =>
    opciones.UseSqlServer(servicios.GetRequiredService<IConfiguration>().GetConnectionString("SemaforosInteligentes")));
builder.Services.AddScoped<VerificadorBaseDatos>();

// Cuentas y permisos (Fase 5): cookie de sesión con tabla propia de usuarios (PC-11).
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(opciones =>
    {
        opciones.LoginPath = "/Cuenta/IniciarSesion";
        opciones.LogoutPath = "/Cuenta/CerrarSesion";
        opciones.AccessDeniedPath = "/Cuenta/AccesoDenegado";
        opciones.Cookie.Name = "SemaforosInteligentes.Sesion";
        opciones.Cookie.HttpOnly = true;
        opciones.Cookie.SameSite = SameSiteMode.Lax;
        opciones.ExpireTimeSpan = TimeSpan.FromHours(8);
        opciones.SlidingExpiration = true;
        opciones.Events = new CookieAuthenticationEvents
        {
            OnValidatePrincipal = ValidadorSesion.ValidarAsync,
            OnRedirectToLogin = contexto => ValidadorSesion.ResponderSinPermiso(contexto, StatusCodes.Status401Unauthorized),
            OnRedirectToAccessDenied = contexto => ValidadorSesion.ResponderSinPermiso(contexto, StatusCodes.Status403Forbidden),
        };
    });
builder.Services.AddAuthorization(opciones =>
{
    // Todo exige una sesión iniciada, salvo lo marcado con [AllowAnonymous].
    opciones.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
    Permisos.Registrar(opciones);
});
builder.Services.AddSingleton<IPasswordHasher<Usuario>, PasswordHasher<Usuario>>();
builder.Services.AddScoped<ServicioCuentas>();
builder.Services.AddHostedService<CreadorAdministradorInicial>();
builder.Services.AddScoped<ServicioAccionesManuales>();

// Intersección A: estado en memoria, conexión (Arduino o emulador) y registro de eventos.
builder.Services.AddSingleton<EstadoIntersecciones>();
builder.Services.AddSingleton<ColaEventos>();
builder.Services.AddSingleton<IAlmacenEventos, AlmacenEventosEf>();
builder.Services.AddHostedService<EscritorEventos>();
builder.Services.AddSingleton<IFabricaConexiones, FabricaConexiones>();
builder.Services.AddSingleton<IProveedorParametros, ProveedorParametrosEf>();
builder.Services.AddSingleton<ServicioArduino>();
builder.Services.AddHostedService(servicios => servicios.GetRequiredService<ServicioArduino>());

// Intersección B virtual y tráfico simulado (Fase 6). Sección "Simulacion" de appsettings.json.
builder.Services.Configure<OpcionesSimulacion>(builder.Configuration.GetSection(OpcionesSimulacion.Seccion));
builder.Services.AddSingleton<ControlTrafico>();
builder.Services.AddScoped<ServicioTrafico>();
builder.Services.AddSingleton<SimuladorInterseccionB>();
builder.Services.AddHostedService(servicios => servicios.GetRequiredService<SimuladorInterseccionB>());

// Las órdenes (turno manual, coordinación) llegan a A o a B con los mismos comandos.
builder.Services.AddSingleton<IControladorInterseccion>(servicios => servicios.GetRequiredService<ServicioArduino>());
builder.Services.AddSingleton<IControladorInterseccion>(servicios => servicios.GetRequiredService<SimuladorInterseccionB>());

// Coordinación A–B (corredor Este–Oeste y retención, sección 7.2) y lo que se muestra.
builder.Services.AddSingleton<ServicioCoordinacion>();
builder.Services.AddHostedService(servicios => servicios.GetRequiredService<ServicioCoordinacion>());
builder.Services.AddSingleton<ConsultaEstado>();

// Solicitudes de emergencia (Fase 7B, sección 8.5): las envía a A o a B y sigue su avance.
builder.Services.AddSingleton<ServicioEmergencias>();
builder.Services.AddHostedService(servicios => servicios.GetRequiredService<ServicioEmergencias>());

// Fase 7C: parámetros (administrador), historial y rendimiento.
builder.Services.AddScoped<ServicioParametros>();
builder.Services.AddScoped<ServicioHistorial>();
builder.Services.AddSingleton<InicioAplicacion>();
builder.Services.AddScoped<ServicioRendimiento>();

var app = builder.Build();

// La «sesión» de Rendimiento empieza cuando arranca la aplicación (7C-3): se anota la hora ahora.
app.Services.GetRequiredService<InicioAplicacion>();

// Cómo se atiende cada petición HTTP.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // HSTS: el navegador recuerda usar solo HTTPS (30 días por defecto).
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

// Los archivos estáticos (CSS, JS) no exigen sesión: la página de inicio de sesión los necesita.
app.MapStaticAssets().AllowAnonymous();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();

// Permite que el proyecto de pruebas arranque la aplicación en memoria
// con WebApplicationFactory<Program>.
public partial class Program { }
