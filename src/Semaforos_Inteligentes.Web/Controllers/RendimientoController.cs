using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Semaforos_Inteligentes.Web.Services;
using Semaforos_Inteligentes.Web.Services.Cuentas;
using Semaforos_Inteligentes.Web.Services.Rendimiento;

namespace Semaforos_Inteligentes.Web.Controllers;

/// <summary>
/// Rendimiento (sección 8.3, pantalla 4): lo ven el administrador, el operador y el
/// visualizador. Los filtros llegan por la dirección (GET); un valor inventado se cambia
/// por el de por defecto (la sesión, con A y B).
/// </summary>
[Authorize(Policy = Permisos.VerRendimiento)]
public class RendimientoController : Controller
{
    private readonly ServicioRendimiento _rendimiento;
    private readonly TimeProvider _reloj;
    private readonly ILogger<RendimientoController> _registro;

    public RendimientoController(ServicioRendimiento rendimiento, TimeProvider reloj, ILogger<RendimientoController> registro)
    {
        _rendimiento = rendimiento;
        _reloj = reloj;
        _registro = registro;
    }

    public async Task<IActionResult> Index(string? periodo, string? dia, string? interseccion, CancellationToken cancelacion)
    {
        var filtro = new FiltroRendimiento(
            periodo == nameof(PeriodoRendimiento.Dia) ? PeriodoRendimiento.Dia : PeriodoRendimiento.Sesion,
            DateOnly.TryParseExact(dia, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
                ? d
                : HoraLocal.Hoy(_reloj),
            interseccion is "A" or "B" ? interseccion : "AB");
        ViewData["Filtro"] = filtro;
        try
        {
            return View(await _rendimiento.CalcularAsync(filtro, cancelacion));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _registro.LogWarning("No se pudo calcular el rendimiento: {Motivo}", ex.Message);
            ViewData["ErrorBase"] = "No se pudieron leer los eventos. Revisen el panel «Sistema» del mapa: "
                + "la base de datos puede no responder o faltar un script (por ejemplo, el 03_Fase7.sql).";
            return View((ResultadoRendimiento?)null);
        }
    }
}
