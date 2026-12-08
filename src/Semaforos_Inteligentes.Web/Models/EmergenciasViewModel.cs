using System.ComponentModel.DataAnnotations;
using Semaforos_Inteligentes.Web.Services.Emergencias;

namespace Semaforos_Inteligentes.Web.Models;

/// <summary>
/// Solicitud de emergencia (sección 8.3, pantalla 3). Los campos llegan como texto y los
/// valida el controlador, para responder en español aunque alguien envíe un valor
/// inventado con una petición directa.
/// </summary>
public class EmergenciaFormulario
{
    [Required(ErrorMessage = "Elijan la intersección.")]
    [Display(Name = "Intersección")]
    public string Interseccion { get; set; } = "A";

    /// <summary>Norte, Sur, Este u Oeste.</summary>
    [Required(ErrorMessage = "Elijan el acceso.")]
    [Display(Name = "Acceso")]
    public string Acceso { get; set; } = "Norte";

    /// <summary>Ambulancia, Bomberos o Policia.</summary>
    [Required(ErrorMessage = "Elijan el tipo de vehículo.")]
    [Display(Name = "Tipo de vehículo")]
    public string TipoVehiculo { get; set; } = "Ambulancia";

    [Required(ErrorMessage = "Escriban una descripción breve.")]
    [StringLength(ServicioEmergencias.LargoMaximoDescripcion, MinimumLength = 3,
        ErrorMessage = "La descripción debe tener entre {2} y {1} caracteres.")]
    [Display(Name = "Descripción breve")]
    public string Descripcion { get; set; } = "";
}

/// <summary>Una solicitud en la lista, ya con los textos para mostrar.</summary>
public sealed record FilaEmergencia(
    int Id,
    string Interseccion,
    string Acceso,
    string Vehiculo,
    string Descripcion,
    string Solicitante,
    bool EsPropia,
    string Estado,
    string Etapa,
    DateTime RecepcionUtc,
    DateTime? VerdeUtc,
    DateTime? CierreUtc,
    string? Accion,
    string? CerradaPor,
    string Origen,
    bool PuedeCancelar,
    bool PuedeRechazar)
{
    /// <summary>Segundos desde la recepción hasta el verde de emergencia.</summary>
    public double? SegundosHastaVerde => VerdeUtc is { } verde ? (verde - RecepcionUtc).TotalSeconds : null;

    public bool Abierta => CierreUtc is null;
}

public class EmergenciasViewModel
{
    public required IReadOnlyList<FilaEmergencia> Abiertas { get; init; }

    /// <summary>Las últimas solicitudes terminadas (atendidas, rechazadas o canceladas).</summary>
    public required IReadOnlyList<FilaEmergencia> Terminadas { get; init; }

    public bool PuedeCrear { get; init; }

    public EmergenciaFormulario Formulario { get; init; } = new();
}
