using Semaforos_Inteligentes.Web.Services.Arduino;
using Semaforos_Inteligentes.Web.Services.Coordinacion;
using Semaforos_Inteligentes.Web.Services.Estado;

namespace Semaforos_Inteligentes.Web.Models;

/// <summary>Datos de la página inicial.</summary>
public class InicioViewModel
{
    public required OpcionesArduino Arduino { get; init; }
    public required EstadoBaseDatos BaseDatos { get; init; }
    public required VistaInterseccion InterseccionA { get; init; }
    public required VistaInterseccion InterseccionB { get; init; }
    public required VistaCoordinacion Coordinacion { get; init; }

    /// <summary>Solo administrador y operador ven el formulario de turno manual.</summary>
    public bool PuedePedirTurnoManual { get; init; }

    /// <summary>Solo administrador y operador cambian el tráfico simulado (PC-07).</summary>
    public bool PuedeControlarSimulacion { get; init; }

    /// <summary>
    /// Administrador y solicitante crean emergencias (PC-04). Con el tráfico, habilita el
    /// escenario «Ambulancia» de B (7B-4): en la práctica, solo para el administrador.
    /// </summary>
    public bool PuedeCrearEmergencia { get; init; }

    public TurnoManualFormulario TurnoManual { get; init; } = new();

    public TraficoFormulario Trafico { get; init; } = new();
}
