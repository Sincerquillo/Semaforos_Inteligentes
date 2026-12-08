using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Semaforos_Inteligentes.Web.Models;
using Semaforos_Inteligentes.Web.Services.Cuentas;
using Semaforos_Inteligentes.Web.Services.Parametros;

namespace Semaforos_Inteligentes.Web.Controllers;

/// <summary>
/// Administración de cuentas y parámetros (sección 8.3.6). Solo el perfil Administrador
/// entra aquí: la política se comprueba en el servidor en cada petición (prueba P-08).
/// </summary>
[Authorize(Policy = Permisos.Administrar)]
public class AdministracionController : Controller
{
    private readonly ServicioCuentas _cuentas;
    private readonly ServicioParametros _parametros;
    private readonly ILogger<AdministracionController> _registro;

    public AdministracionController(ServicioCuentas cuentas, ServicioParametros parametros, ILogger<AdministracionController> registro)
    {
        _cuentas = cuentas;
        _parametros = parametros;
        _registro = registro;
    }

    private int Responsable => ValidadorSesion.UsuarioId(User);

    [HttpGet]
    public async Task<IActionResult> Usuarios(CancellationToken cancelacion)
    {
        ViewData["UsuarioActual"] = Responsable;
        return View(await _cuentas.ListarAsync(cancelacion));
    }

    [HttpGet]
    public IActionResult Crear() => View(new CrearCuentaFormulario());

    [HttpPost]
    public async Task<IActionResult> Crear(CrearCuentaFormulario formulario, CancellationToken cancelacion)
    {
        if (!ModelState.IsValid)
        {
            return View(formulario);
        }
        var resultado = await _cuentas.CrearAsync(Responsable, formulario.NombreUsuario, formulario.Perfil,
            formulario.Contrasena, formulario.Habilitado, cancelacion);
        if (!resultado.Exito)
        {
            ModelState.AddModelError(string.Empty, resultado.Mensaje);
            return View(formulario);
        }
        TempData["Aviso"] = resultado.Mensaje;
        return RedirectToAction(nameof(Usuarios));
    }

    [HttpGet]
    public async Task<IActionResult> Editar(int id, CancellationToken cancelacion)
    {
        var usuario = await _cuentas.BuscarAsync(id, cancelacion);
        if (usuario is null)
        {
            return NotFound();
        }
        return View(new EditarCuentaFormulario
        {
            Id = usuario.Id,
            NombreUsuario = usuario.NombreUsuario,
            Perfil = usuario.Perfil,
            Habilitado = usuario.Habilitado,
            EsPropia = usuario.Id == Responsable,
        });
    }

    [HttpPost]
    public async Task<IActionResult> Editar(EditarCuentaFormulario formulario, CancellationToken cancelacion)
    {
        formulario.EsPropia = formulario.Id == Responsable;
        if (!ModelState.IsValid)
        {
            return View(formulario);
        }
        var resultado = await _cuentas.ModificarAsync(Responsable, formulario.Id, formulario.Perfil, formulario.Habilitado,
            formulario.NuevaContrasena, cancelacion);
        if (!resultado.Exito)
        {
            ModelState.AddModelError(string.Empty, resultado.Mensaje);
            return View(formulario);
        }
        TempData["Aviso"] = resultado.Mensaje;
        return RedirectToAction(nameof(Usuarios));
    }

    [HttpPost]
    public async Task<IActionResult> Habilitar(int id, CancellationToken cancelacion) =>
        Volver(await _cuentas.CambiarHabilitadoAsync(Responsable, id, true, cancelacion));

    [HttpPost]
    public async Task<IActionResult> Deshabilitar(int id, CancellationToken cancelacion) =>
        Volver(await _cuentas.CambiarHabilitadoAsync(Responsable, id, false, cancelacion));

    [HttpPost]
    public async Task<IActionResult> Eliminar(int id, CancellationToken cancelacion) =>
        Volver(await _cuentas.EliminarAsync(Responsable, id, cancelacion));

    /// <summary>Tabla de permisos por perfil (solo lectura; sale de la misma definición que usa el servidor).</summary>
    [HttpGet]
    public IActionResult TablaPermisos() => View(Permisos.Todos);

    /// <summary>Parámetros del controlador y de la coordinación (Fase 7C, propuesta 7C-2).</summary>
    [HttpGet]
    public async Task<IActionResult> Parametros(CancellationToken cancelacion) =>
        View(new ParametrosViewModel { Parametros = await _parametros.ListarAsync(cancelacion) });

    [HttpPost]
    public async Task<IActionResult> Parametros([FromForm(Name = "Valores")] Dictionary<string, string?> valores,
        CancellationToken cancelacion)
    {
        try
        {
            var resultado = await _parametros.CambiarAsync(Responsable, valores ?? [], cancelacion);
            if (!resultado.Ok)
            {
                // Se vuelve a mostrar el formulario con lo que escribieron y los errores.
                return View(new ParametrosViewModel
                {
                    Parametros = await _parametros.ListarAsync(cancelacion),
                    Escritos = valores ?? [],
                    Errores = resultado.Errores,
                });
            }
            TempData["Aviso"] = resultado.Mensaje;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _registro.LogWarning("No se pudieron guardar los parámetros: {Motivo}", ex.Message);
            TempData["Aviso"] = "No se pudieron guardar los parámetros en la base de datos, así que no se aplicó ningún cambio.";
        }
        return RedirectToAction(nameof(Parametros));
    }

    private IActionResult Volver(ResultadoOperacion resultado)
    {
        TempData["Aviso"] = resultado.Mensaje;
        return RedirectToAction(nameof(Usuarios));
    }
}
