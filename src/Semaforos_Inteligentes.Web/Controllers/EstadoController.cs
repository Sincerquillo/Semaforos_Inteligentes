using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Semaforos_Inteligentes.Web.Services.Cuentas;
using Semaforos_Inteligentes.Web.Services.Estado;

namespace Semaforos_Inteligentes.Web.Controllers;

/// <summary>
/// Estado en vivo de las intersecciones, en JSON. El gemelo digital (Fase 7) lo
/// consultará cada segundo. Solo lee el estado en memoria: no envía nada a los controladores.
/// </summary>
[ApiController]
[Route("api/estado")]
[Authorize(Policy = Permisos.VerMapa)]   // los cuatro perfiles ven el mapa; sin sesión responde 401
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class EstadoController : ControllerBase
{
    private readonly ConsultaEstado _consulta;

    public EstadoController(ConsultaEstado consulta)
    {
        _consulta = consulta;
    }

    /// <summary>GET /api/estado — A, B y la coordinación juntas (lo que usará el mapa).</summary>
    [HttpGet]
    public VistaGeneral Todo() => _consulta.Todo();

    /// <summary>GET /api/estado/a — estado de la intersección A (real o emulada).</summary>
    [HttpGet("a")]
    public VistaInterseccion InterseccionA() => _consulta.A();

    /// <summary>GET /api/estado/b — estado de la intersección B (simulada).</summary>
    [HttpGet("b")]
    public VistaInterseccion InterseccionB() => _consulta.B();

    /// <summary>
    /// GET /api/estado/luces?segundos=120 — cambios de luz recientes de A y de B, para el
    /// diagrama de tiempos del mapa (de 10 a 180 segundos).
    /// </summary>
    [HttpGet("luces")]
    public VistaLucesRecientes Luces([FromQuery] int segundos = 120) =>
        _consulta.Luces(TimeSpan.FromSeconds(Math.Clamp(segundos, 10, 180)));
}
