using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Semaforos_Inteligentes.Web.Models;
using Semaforos_Inteligentes.Web.Services.Arduino;
using Semaforos_Inteligentes.Web.Services.BaseDatos;
using Semaforos_Inteligentes.Web.Services.Cuentas;
using Semaforos_Inteligentes.Web.Services.Estado;

namespace Semaforos_Inteligentes.Web.Controllers;

public class HomeController : Controller
{
    private readonly IOptionsMonitor<OpcionesArduino> _opcionesArduino;
    private readonly VerificadorBaseDatos _verificadorBaseDatos;
    private readonly ConsultaEstado _consulta;
    private readonly IAuthorizationService _autorizacion;

    public HomeController(
        IOptionsMonitor<OpcionesArduino> opcionesArduino,
        VerificadorBaseDatos verificadorBaseDatos,
        ConsultaEstado consulta,
        IAuthorizationService autorizacion)
    {
        _opcionesArduino = opcionesArduino;
        _verificadorBaseDatos = verificadorBaseDatos;
        _consulta = consulta;
        _autorizacion = autorizacion;
    }

    // Mapa en vivo (Fase 7A): A y B, la coordinación y, para administrador y operador, el
    // turno manual y el tráfico simulado (con el escenario «Ambulancia» solo para quien
    // puede crear emergencias).
    [Authorize(Policy = Permisos.VerMapa)]
    public async Task<IActionResult> Index(CancellationToken cancelacion)
    {
        var modelo = new InicioViewModel
        {
            Arduino = _opcionesArduino.CurrentValue,
            BaseDatos = await _verificadorBaseDatos.RevisarAsync(cancelacion),
            InterseccionA = _consulta.A(),
            InterseccionB = _consulta.B(),
            Coordinacion = _consulta.Coordinacion(),
            PuedePedirTurnoManual = (await _autorizacion.AuthorizeAsync(User, Permisos.PedirTurnoManual)).Succeeded,
            PuedeControlarSimulacion = (await _autorizacion.AuthorizeAsync(User, Permisos.ControlarSimulacion)).Succeeded,
            PuedeCrearEmergencia = (await _autorizacion.AuthorizeAsync(User, Permisos.CrearEmergencia)).Succeeded,
        };
        return View(modelo);
    }

    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
