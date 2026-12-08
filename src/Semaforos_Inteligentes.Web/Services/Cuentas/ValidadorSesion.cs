using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Semaforos_Inteligentes.Web.Data;
using Semaforos_Inteligentes.Web.Entities;

namespace Semaforos_Inteligentes.Web.Services.Cuentas;

/// <summary>
/// Sesiones con cookie. En cada petición se vuelve a leer la cuenta en la base de datos,
/// para que los cambios del administrador se apliquen enseguida (P-08):
/// <list type="bullet">
/// <item>si la cuenta se deshabilitó o se eliminó, la sesión se cierra;</item>
/// <item>si cambió el perfil, la sesión pasa a tener el perfil nuevo.</item>
/// </list>
/// Si no se puede consultar la base, la sesión también se cierra: el servidor no da
/// permisos que no puede comprobar.
/// </summary>
public static class ValidadorSesion
{
    public static ClaimsPrincipal CrearPrincipal(int usuarioId, string nombreUsuario, PerfilUsuario perfil) =>
        new(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, usuarioId.ToString()),
                new Claim(ClaimTypes.Name, nombreUsuario),
                new Claim(ClaimTypes.Role, perfil.ToString()),
            ],
            CookieAuthenticationDefaults.AuthenticationScheme));

    /// <summary>Id de la cuenta de la sesión actual.</summary>
    public static int UsuarioId(ClaimsPrincipal usuario) =>
        int.Parse(usuario.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new InvalidOperationException("No hay sesión."));

    public static async Task ValidarAsync(CookieValidatePrincipalContext contexto)
    {
        if (!int.TryParse(contexto.Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out int usuarioId))
        {
            await RechazarAsync(contexto);
            return;
        }

        var servicios = contexto.HttpContext.RequestServices;
        try
        {
            var bd = servicios.GetRequiredService<SemaforosContext>();
            var cuenta = await bd.Usuarios.AsNoTracking()
                .Where(u => u.Id == usuarioId)
                .Select(u => new { u.NombreUsuario, u.Perfil, u.Habilitado })
                .SingleOrDefaultAsync(contexto.HttpContext.RequestAborted);

            if (cuenta is null || !cuenta.Habilitado)
            {
                await RechazarAsync(contexto);
                return;
            }

            bool cambio = contexto.Principal!.FindFirstValue(ClaimTypes.Role) != cuenta.Perfil.ToString()
                || contexto.Principal.Identity?.Name != cuenta.NombreUsuario;
            if (cambio)
            {
                contexto.ReplacePrincipal(CrearPrincipal(usuarioId, cuenta.NombreUsuario, cuenta.Perfil));
                contexto.ShouldRenew = true;
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            servicios.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(ValidadorSesion))
                .LogWarning("No se pudo comprobar la cuenta de la sesión; se cierra la sesión: {Motivo}", ex.Message);
            await RechazarAsync(contexto);
        }
    }

    /// <summary>
    /// Sin sesión o sin permiso: las páginas (GET) se redirigen al inicio de sesión o a
    /// «Acceso denegado»; las acciones (POST) y la API responden 401 o 403, para que
    /// una petición directa se vea claramente rechazada.
    /// </summary>
    public static Task ResponderSinPermiso(RedirectContext<CookieAuthenticationOptions> contexto, int codigo)
    {
        var peticion = contexto.Request;
        if (peticion.Path.StartsWithSegments("/api") || !HttpMethods.IsGet(peticion.Method))
        {
            contexto.Response.StatusCode = codigo;
        }
        else
        {
            contexto.Response.Redirect(contexto.RedirectUri);
        }
        return Task.CompletedTask;
    }

    private static async Task RechazarAsync(CookieValidatePrincipalContext contexto)
    {
        contexto.RejectPrincipal();
        await contexto.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    }
}
