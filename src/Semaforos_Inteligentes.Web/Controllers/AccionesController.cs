using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Semaforos_Inteligentes.Web.Entities;
using Semaforos_Inteligentes.Web.Models;
using Semaforos_Inteligentes.Web.Services.Acciones;
using Semaforos_Inteligentes.Web.Services.Arduino;
using Semaforos_Inteligentes.Web.Services.Cuentas;
using Semaforos_Inteligentes.Web.Services.Emergencias;
using Semaforos_Inteligentes.Web.Services.Simulacion;

namespace Semaforos_Inteligentes.Web.Controllers;

/// <summary>
/// Órdenes a los semáforos y al tráfico simulado. El servidor comprueba el perfil en cada
/// petición: un usuario sin permiso recibe 403 aunque envíe la petición directamente,
/// sin pasar por el formulario (prueba P-07).
/// </summary>
public class AccionesController : Controller
{
    private readonly ServicioAccionesManuales _acciones;
    private readonly ServicioTrafico _trafico;
    private readonly ServicioEmergencias _emergencias;
    private readonly IAuthorizationService _autorizacion;
    private readonly IOptionsMonitor<OpcionesArduino> _opcionesArduino;
    private readonly ILogger<AccionesController> _registro;

    public AccionesController(ServicioAccionesManuales acciones, ServicioTrafico trafico, ServicioEmergencias emergencias,
        IAuthorizationService autorizacion, IOptionsMonitor<OpcionesArduino> opcionesArduino, ILogger<AccionesController> registro)
    {
        _acciones = acciones;
        _trafico = trafico;
        _emergencias = emergencias;
        _autorizacion = autorizacion;
        _opcionesArduino = opcionesArduino;
        _registro = registro;
    }

    [HttpPost]
    [Authorize(Policy = Permisos.PedirTurnoManual)]
    public async Task<IActionResult> TurnoManual([Bind(Prefix = nameof(InicioViewModel.TurnoManual))] TurnoManualFormulario formulario,
        CancellationToken cancelacion)
    {
        if (formulario.Interseccion is not ("A" or "B"))
        {
            ModelState.AddModelError(nameof(formulario.Interseccion), "Intersección no válida: elijan A o B.");
        }
        if (!Enum.IsDefined(formulario.Acceso))
        {
            ModelState.AddModelError(nameof(formulario.Acceso), "Acceso no válido.");
        }
        if (!ModelState.IsValid)
        {
            TempData["Aviso"] = Errores();
            return RedirectToAction("Index", "Home");
        }

        // En A se conserva el texto de la Fase 5; en B se nombra la intersección.
        string destino = formulario.Interseccion == "B" ? $"{formulario.Acceso} de B" : $"{formulario.Acceso}";
        try
        {
            var resultado = await _acciones.PedirTurnoManualAsync(ValidadorSesion.UsuarioId(User), formulario.Interseccion,
                formulario.Acceso, formulario.Motivo, cancelacion);
            TempData["Aviso"] = resultado.Resultado switch
            {
                ResultadoAccion.Aceptada => $"Turno manual para {destino} aceptado: {resultado.Detalle}",
                ResultadoAccion.Rechazada => $"Turno manual para {destino} rechazado: {resultado.Detalle}",
                _ => $"Turno manual para {destino}: {resultado.Detalle}",
            };
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _registro.LogWarning("No se pudo registrar el turno manual: {Motivo}", ex.Message);
            TempData["Aviso"] = "No se pudo registrar la orden en la base de datos, así que no se envió al controlador.";
        }
        return RedirectToAction("Index", "Home");
    }

    /// <summary>Escenario e intensidad del tráfico simulado (PC-07: administrador y operador).</summary>
    [HttpPost]
    [Authorize(Policy = Permisos.ControlarSimulacion)]
    public async Task<IActionResult> Trafico([Bind(Prefix = nameof(InicioViewModel.Trafico))] TraficoFormulario formulario,
        CancellationToken cancelacion)
    {
        if (formulario.Escenario == EscenariosTrafico.Ambulancia)
        {
            return await AmbulanciaAsync(formulario, cancelacion);
        }

        bool aEmulada = _opcionesArduino.CurrentValue.UsarEmulador;
        string[]? intersecciones = formulario.Interseccion switch
        {
            "B" => ["B"],
            "A" when aEmulada => ["A"],
            "AB" when aEmulada => ["A", "B"],
            _ => null,
        };
        if (intersecciones is null)
        {
            ModelState.AddModelError(nameof(formulario.Interseccion), formulario.Interseccion is "A" or "AB"
                ? "El tráfico de A solo se cambia con el emulador activo: con el Arduino, los escenarios se arman con los carritos."
                : "Intersección no válida.");
        }
        if (!Enum.TryParse<EscenarioTrafico>(formulario.Escenario, out var escenario)
            || !Enum.IsDefined(escenario) || formulario.Escenario.Any(char.IsDigit))
        {
            ModelState.AddModelError(nameof(formulario.Escenario), "Escenario no válido.");
        }
        if (!double.TryParse(formulario.LlegadasPorMinuto, NumberStyles.Float, CultureInfo.InvariantCulture, out double llegadas)
            || !EscenariosTrafico.EsIntensidadValida(llegadas))
        {
            ModelState.AddModelError(nameof(formulario.LlegadasPorMinuto), "Intensidad no válida.");
        }
        if (!ModelState.IsValid)
        {
            TempData["Aviso"] = Errores();
            return RedirectToAction("Index", "Home");
        }

        var nueva = new ConfiguracionTrafico(escenario, llegadas);
        try
        {
            await _trafico.CambiarAsync(ValidadorSesion.UsuarioId(User), intersecciones!, nueva, cancelacion);
            TempData["Aviso"] = $"Tráfico simulado de {string.Join(" y ", intersecciones!)}: {ServicioTrafico.Texto(nueva)}.";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _registro.LogWarning("No se pudo registrar el cambio de tráfico simulado: {Motivo}", ex.Message);
            TempData["Aviso"] = "No se pudo registrar el cambio en la base de datos, así que no se aplicó.";
        }
        return RedirectToAction("Index", "Home");
    }

    /// <summary>
    /// Escenario «Ambulancia» (7B-4): no cambia el tráfico; crea una solicitud de emergencia
    /// real en un acceso de B elegido al azar, a nombre de quien lo eligió. Por eso exige
    /// también el permiso de crear emergencias (PC-04): el operador recibe 403.
    /// </summary>
    private async Task<IActionResult> AmbulanciaAsync(TraficoFormulario formulario, CancellationToken cancelacion)
    {
        if (!(await _autorizacion.AuthorizeAsync(User, Permisos.CrearEmergencia)).Succeeded)
        {
            return Forbid();
        }
        if (formulario.Interseccion != "B")
        {
            TempData["Aviso"] = "El escenario «Ambulancia» solo se usa en B. En A, las emergencias se piden desde la pantalla «Emergencias».";
            return RedirectToAction("Index", "Home");
        }

        var accesos = Enum.GetValues<Orientacion>();
        var acceso = accesos[Random.Shared.Next(accesos.Length)];
        try
        {
            var resultado = await _emergencias.CrearAsync(ValidadorSesion.UsuarioId(User), "B", acceso,
                TipoVehiculoEmergencia.Ambulancia, "Ambulancia simulada (escenario «Ambulancia» del tráfico de B).", cancelacion);
            TempData["Aviso"] = $"Escenario «Ambulancia»: {resultado.Mensaje} Pueden seguirla en «Emergencias».";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _registro.LogWarning("No se pudo registrar la solicitud de la ambulancia simulada: {Motivo}", ex.Message);
            TempData["Aviso"] = "No se pudo registrar la solicitud de la ambulancia en la base de datos, así que no se envió a B.";
        }
        return RedirectToAction("Index", "Home");
    }

    private string Errores() => string.Join(" ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
}
