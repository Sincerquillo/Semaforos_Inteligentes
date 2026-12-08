using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Semaforos_Inteligentes.Web.Data;
using Semaforos_Inteligentes.Web.Entities;
using Semaforos_Inteligentes.Web.Models;
using Semaforos_Inteligentes.Web.Services.Cuentas;
using Semaforos_Inteligentes.Web.Services.Emergencias;

namespace Semaforos_Inteligentes.Web.Controllers;

/// <summary>
/// Pantalla de emergencias (sección 8.3, pantalla 3, y 8.5). La ven el administrador, el
/// operador y el solicitante. Crean solicitudes el administrador y el solicitante; las
/// rechazan el administrador y el operador (PC-04); las cancelan quien las creó y el
/// administrador (7B-3). Cada acción exige su permiso en el servidor, aunque la petición
/// llegue directa, sin pasar por la página.
/// </summary>
[Authorize(Policy = Permisos.VerEmergencias)]
public class EmergenciasController : Controller
{
    /// <summary>Cuántas solicitudes terminadas se muestran (las más recientes).</summary>
    public const int TerminadasQueSeMuestran = 30;

    private readonly SemaforosContext _bd;
    private readonly ServicioEmergencias _emergencias;
    private readonly IAuthorizationService _autorizacion;
    private readonly ILogger<EmergenciasController> _registro;

    public EmergenciasController(SemaforosContext bd, ServicioEmergencias emergencias, IAuthorizationService autorizacion,
        ILogger<EmergenciasController> registro)
    {
        _bd = bd;
        _emergencias = emergencias;
        _autorizacion = autorizacion;
        _registro = registro;
    }

    public async Task<IActionResult> Index(CancellationToken cancelacion)
    {
        try
        {
            return View(await ModeloAsync(new EmergenciaFormulario(), cancelacion));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _registro.LogWarning("No se pudo leer la lista de emergencias: {Motivo}", ex.Message);
            ViewData["ErrorBase"] = "No se pudo leer la lista de solicitudes. Revisen el panel «Sistema» del mapa: "
                + "la base de datos puede no responder o faltar un script.";
            return View(new EmergenciasViewModel { Abiertas = [], Terminadas = [], PuedeCrear = false });
        }
    }

    /// <summary>Solo la lista: la página la vuelve a pedir cada 2 s para mostrar el avance.</summary>
    public async Task<IActionResult> Lista(CancellationToken cancelacion) =>
        PartialView("_Lista", await ModeloAsync(new EmergenciaFormulario(), cancelacion));

    [HttpPost]
    [Authorize(Policy = Permisos.CrearEmergencia)]
    public async Task<IActionResult> Crear([Bind(Prefix = nameof(EmergenciasViewModel.Formulario))] EmergenciaFormulario formulario,
        CancellationToken cancelacion)
    {
        // Las claves llevan el prefijo del formulario, para que cada error aparezca bajo su campo.
        static string Clave(string campo) => $"{nameof(EmergenciasViewModel.Formulario)}.{campo}";
        if (formulario.Interseccion is not ("A" or "B"))
        {
            ModelState.AddModelError(Clave(nameof(formulario.Interseccion)), "Intersección no válida: elijan A o B.");
        }
        if (!Enum.TryParse<Orientacion>(formulario.Acceso, out var acceso) || !Enum.IsDefined(acceso)
            || formulario.Acceso.Any(char.IsDigit))
        {
            ModelState.AddModelError(Clave(nameof(formulario.Acceso)), "Acceso no válido.");
        }
        if (!Enum.TryParse<TipoVehiculoEmergencia>(formulario.TipoVehiculo, out var tipo) || !Enum.IsDefined(tipo)
            || formulario.TipoVehiculo.Any(char.IsDigit))
        {
            ModelState.AddModelError(Clave(nameof(formulario.TipoVehiculo)), "Tipo de vehículo no válido.");
        }
        if (!ModelState.IsValid)
        {
            // Se vuelve a mostrar la página con lo que escribieron y los errores.
            return View(nameof(Index), await ModeloAsync(formulario, cancelacion));
        }

        try
        {
            var resultado = await _emergencias.CrearAsync(ValidadorSesion.UsuarioId(User), formulario.Interseccion, acceso, tipo,
                formulario.Descripcion, cancelacion);
            TempData["Aviso"] = resultado.Mensaje;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _registro.LogWarning("No se pudo registrar la solicitud de emergencia: {Motivo}", ex.Message);
            TempData["Aviso"] = "No se pudo registrar la solicitud en la base de datos, así que no se envió al controlador.";
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [Authorize(Policy = Permisos.CancelarEmergencia)]
    public async Task<IActionResult> Cancelar(int id, CancellationToken cancelacion)
    {
        bool esAdministrador = User.IsInRole(nameof(PerfilUsuario.Administrador));
        return await CerrarAsync(() => _emergencias.CancelarAsync(id, ValidadorSesion.UsuarioId(User), esAdministrador, cancelacion));
    }

    [HttpPost]
    [Authorize(Policy = Permisos.RechazarEmergencia)]
    public async Task<IActionResult> Rechazar(int id, CancellationToken cancelacion) =>
        await CerrarAsync(() => _emergencias.RechazarAsync(id, ValidadorSesion.UsuarioId(User), cancelacion));

    private async Task<IActionResult> CerrarAsync(Func<Task<ResultadoEmergencia>> cerrar)
    {
        try
        {
            TempData["Aviso"] = (await cerrar()).Mensaje;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _registro.LogWarning("No se pudo cerrar la solicitud de emergencia: {Motivo}", ex.Message);
            TempData["Aviso"] = "No se pudo registrar el cambio en la base de datos; la solicitud sigue como estaba.";
        }
        return RedirectToAction(nameof(Index));
    }

    private async Task<EmergenciasViewModel> ModeloAsync(EmergenciaFormulario formulario, CancellationToken cancelacion)
    {
        int usuarioId = ValidadorSesion.UsuarioId(User);
        bool esAdministrador = User.IsInRole(nameof(PerfilUsuario.Administrador));
        bool puedeCrear = (await _autorizacion.AuthorizeAsync(User, Permisos.CrearEmergencia)).Succeeded;
        bool puedeCancelar = (await _autorizacion.AuthorizeAsync(User, Permisos.CancelarEmergencia)).Succeeded;
        bool puedeRechazar = (await _autorizacion.AuthorizeAsync(User, Permisos.RechazarEmergencia)).Succeeded;
        var etapas = _emergencias.Etapas();

        var consulta = _bd.SolicitudesEmergencia.AsNoTracking().Select(s => new DatosSolicitud
        {
            Id = s.Id,
            Interseccion = s.Acceso.Interseccion.Codigo,
            Orientacion = s.Acceso.Orientacion,
            TipoVehiculo = s.TipoVehiculo,
            Descripcion = s.Descripcion,
            SolicitanteId = s.SolicitanteId,
            Solicitante = s.Solicitante.NombreUsuario,
            Estado = s.Estado,
            RecepcionUtc = s.FechaRecepcionUtc,
            VerdeUtc = s.FechaVerdeUtc,
            CierreUtc = s.FechaCierreUtc,
            Accion = s.AccionEjecutada,
            CerradaPor = s.CerradaPor == null ? null : s.CerradaPor.NombreUsuario,
            Origen = s.Origen,
        });
        var abiertas = await consulta.Where(s => s.CierreUtc == null)
            .OrderBy(s => s.RecepcionUtc).ThenBy(s => s.Id)
            .ToListAsync(cancelacion);
        var terminadas = await consulta.Where(s => s.CierreUtc != null)
            .OrderByDescending(s => s.CierreUtc).ThenByDescending(s => s.Id)
            .Take(TerminadasQueSeMuestran)
            .ToListAsync(cancelacion);

        FilaEmergencia Convertir(DatosSolicitud s)
        {
            bool abierta = s.CierreUtc is null;
            string estado = s.Estado == EstadoSolicitudEmergencia.Atendida && abierta
                ? "En verde"
                : ServicioEmergencias.NombreEstado(s.Estado);
            string etapa = abierta && s.Estado == EstadoSolicitudEmergencia.Pendiente && etapas.TryGetValue(s.Id, out var e)
                ? e == EtapaEmergencia.Enviada ? "enviada al controlador" : "en espera"
                : "";
            return new FilaEmergencia(
                s.Id,
                s.Interseccion,
                ServicioEmergencias.Nombre(s.Orientacion),
                ServicioEmergencias.NombreVehiculo(s.TipoVehiculo),
                s.Descripcion,
                s.Solicitante,
                s.SolicitanteId == usuarioId,
                estado,
                etapa,
                s.RecepcionUtc,
                s.VerdeUtc,
                s.CierreUtc,
                s.Accion,
                s.CerradaPor,
                s.Origen.ToString(),
                PuedeCancelar: abierta && puedeCancelar && (esAdministrador || s.SolicitanteId == usuarioId),
                PuedeRechazar: abierta && puedeRechazar && s.Estado == EstadoSolicitudEmergencia.Pendiente);
        }

        return new EmergenciasViewModel
        {
            Abiertas = abiertas.Select(Convertir).ToList(),
            Terminadas = terminadas.Select(Convertir).ToList(),
            PuedeCrear = puedeCrear,
            Formulario = formulario,
        };
    }

    /// <summary>Lo que se lee de cada solicitud para la lista.</summary>
    private sealed class DatosSolicitud
    {
        public int Id { get; init; }
        public string Interseccion { get; init; } = "";
        public Orientacion Orientacion { get; init; }
        public TipoVehiculoEmergencia TipoVehiculo { get; init; }
        public string Descripcion { get; init; } = "";
        public int SolicitanteId { get; init; }
        public string Solicitante { get; init; } = "";
        public EstadoSolicitudEmergencia Estado { get; init; }
        public DateTime RecepcionUtc { get; init; }
        public DateTime? VerdeUtc { get; init; }
        public DateTime? CierreUtc { get; init; }
        public string? Accion { get; init; }
        public string? CerradaPor { get; init; }
        public OrigenDatos Origen { get; init; }
    }
}
