using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Semaforos_Inteligentes.Web.Services;
using Semaforos_Inteligentes.Web.Services.Cuentas;
using Semaforos_Inteligentes.Web.Services.Historial;

namespace Semaforos_Inteligentes.Web.Controllers;

/// <summary>
/// Historial (sección 8.3, pantalla 5): lo ven el administrador, el operador y el
/// visualizador. Los filtros llegan por la dirección (GET) y se validan aquí: un valor
/// inventado se cambia por el de por defecto.
/// </summary>
[Authorize(Policy = Permisos.VerHistorial)]
public class HistorialController : Controller
{
    private readonly ServicioHistorial _historial;
    private readonly TimeProvider _reloj;
    private readonly ILogger<HistorialController> _registro;

    public HistorialController(ServicioHistorial historial, TimeProvider reloj, ILogger<HistorialController> registro)
    {
        _historial = historial;
        _reloj = reloj;
        _registro = registro;
    }

    public async Task<IActionResult> Index(string? tipo, string? interseccion, string? dia, CancellationToken cancelacion)
    {
        var filtro = Filtro(tipo, interseccion, dia);
        try
        {
            return View(await _historial.ConsultarAsync(filtro, cancelacion));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _registro.LogWarning("No se pudo leer el historial: {Motivo}", ex.Message);
            ViewData["ErrorBase"] = "No se pudo leer el historial. Revisen el panel «Sistema» del mapa: "
                + "la base de datos puede no responder o faltar un script.";
            return View(new ResultadoHistorial(filtro, [], false));
        }
    }

    /// <summary>Las mismas filas como archivo CSV (UTF-8 con BOM, para que Excel lea bien las tildes).</summary>
    public async Task<IActionResult> Csv(string? tipo, string? interseccion, string? dia, CancellationToken cancelacion)
    {
        var filtro = Filtro(tipo, interseccion, dia);
        var resultado = await _historial.ConsultarAsync(filtro, cancelacion);
        byte[] contenido = [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(ServicioHistorial.Csv(resultado.Filas))];
        return File(contenido, "text/csv; charset=utf-8", $"historial-{filtro.Dia:yyyy-MM-dd}-{filtro.Interseccion}.csv");
    }

    private FiltroHistorial Filtro(string? tipo, string? interseccion, string? dia)
    {
        var tipoValido = Enum.TryParse<TipoHistorial>(tipo, out var t) && Enum.IsDefined(t) && !(tipo ?? "").Any(char.IsDigit)
            ? t
            : TipoHistorial.Todos;
        string interseccionValida = interseccion is "A" or "B" ? interseccion : "AB";
        var diaValido = DateOnly.TryParseExact(dia, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? d
            : HoraLocal.Hoy(_reloj);
        return new FiltroHistorial(tipoValido, interseccionValida, diaValido);
    }
}
