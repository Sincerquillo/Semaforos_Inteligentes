using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Semaforos_Inteligentes.Web.Models;
using Semaforos_Inteligentes.Web.Services.Cuentas;

namespace Semaforos_Inteligentes.Web.Controllers;

/// <summary>Inicio y cierre de sesión (sección 8.2).</summary>
public class CuentaController : Controller
{
    private readonly ServicioCuentas _cuentas;
    private readonly ILogger<CuentaController> _registro;

    public CuentaController(ServicioCuentas cuentas, ILogger<CuentaController> registro)
    {
        _cuentas = cuentas;
        _registro = registro;
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> IniciarSesion(string? returnUrl, CancellationToken cancelacion)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Home");
        }
        await AvisarSiNoHayCuentasAsync(cancelacion);
        return View(new IniciarSesionFormulario { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [AllowAnonymous]
    public async Task<IActionResult> IniciarSesion(IniciarSesionFormulario formulario, CancellationToken cancelacion)
    {
        if (!ModelState.IsValid)
        {
            return View(formulario);
        }

        try
        {
            var (resultado, cuenta) = await _cuentas.AutenticarAsync(formulario.NombreUsuario, formulario.Contrasena, cancelacion);
            if (resultado == ResultadoInicioSesion.Correcto && cuenta is not null)
            {
                await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
                    ValidadorSesion.CrearPrincipal(cuenta.Id, cuenta.NombreUsuario, cuenta.Perfil));
                return Url.IsLocalUrl(formulario.ReturnUrl)
                    ? LocalRedirect(formulario.ReturnUrl)
                    : RedirectToAction("Index", "Home");
            }
            ModelState.AddModelError(string.Empty, resultado == ResultadoInicioSesion.Deshabilitada
                ? "La cuenta está deshabilitada. Pida a un administrador que la habilite."
                : "Usuario o contraseña incorrectos.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _registro.LogWarning("No se pudo iniciar sesión: {Motivo}", ex.Message);
            ModelState.AddModelError(string.Empty, "No se pudo conectar con la base de datos. Intente de nuevo en unos segundos.");
        }
        return View(formulario);
    }

    /// <summary>Cierra la sesión y lo registra (EventosSesion).</summary>
    [HttpPost]
    public async Task<IActionResult> CerrarSesion(CancellationToken cancelacion)
    {
        try
        {
            await _cuentas.RegistrarCierreAsync(ValidadorSesion.UsuarioId(User), cancelacion);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _registro.LogWarning("No se pudo registrar el cierre de sesión: {Motivo}", ex.Message);
        }
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(IniciarSesion));
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult AccesoDenegado() => View();

    private async Task AvisarSiNoHayCuentasAsync(CancellationToken cancelacion)
    {
        try
        {
            if (!await _cuentas.HayCuentasAsync(cancelacion))
            {
                ViewData["Aviso"] = "Todavía no hay cuentas. Configuren el administrador inicial (AdminInicial) en los "
                    + "user secrets y reinicien la aplicación: ver docs/usuarios-y-permisos.md.";
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _registro.LogWarning("No se pudo consultar las cuentas: {Motivo}", ex.Message);
            ViewData["Aviso"] = "No se pudo conectar con la base de datos: no se podrá iniciar sesión hasta que responda.";
        }
    }
}
