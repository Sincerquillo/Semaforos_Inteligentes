using Semaforos_Inteligentes.Web.Entities;
using Semaforos_Inteligentes.Web.Services.Coordinacion;
using Semaforos_Inteligentes.Web.Services.Simulacion;

namespace Semaforos_Inteligentes.Web.Services.Estado;

/// <summary>Todo lo que muestra el mapa: A, B y la coordinación (GET /api/estado).</summary>
public sealed record VistaGeneral(VistaInterseccion A, VistaInterseccion B, VistaCoordinacion Coordinacion);

/// <summary>
/// Junta lo que muestran el endpoint JSON y la página: el estado en memoria de A y de B,
/// el escenario del tráfico simulado y la coordinación. Solo lee; no envía nada.
/// </summary>
public sealed class ConsultaEstado
{
    private readonly EstadoIntersecciones _estado;
    private readonly ControlTrafico _trafico;
    private readonly ServicioCoordinacion _coordinacion;

    public ConsultaEstado(EstadoIntersecciones estado, ControlTrafico trafico, ServicioCoordinacion coordinacion)
    {
        _estado = estado;
        _trafico = trafico;
        _coordinacion = coordinacion;
    }

    /// <summary>A con su escenario solo si está emulada: con el Arduino, el tráfico son los carritos.</summary>
    public VistaInterseccion A()
    {
        var vista = _estado.ObtenerA();
        return vista.Origen == nameof(OrigenDatos.Emulado) ? vista with { Trafico = Trafico("A") } : vista;
    }

    public VistaInterseccion B() => _estado.ObtenerB() with { Trafico = Trafico("B") };

    public VistaCoordinacion Coordinacion() => _coordinacion.Obtener();

    public VistaGeneral Todo() => new(A(), B(), Coordinacion());

    /// <summary>Cambios de luz de A y de B en los últimos segundos (diagrama de tiempos).</summary>
    public VistaLucesRecientes Luces(TimeSpan ventana) => new(_estado.A.ObtenerLuces(ventana), _estado.B.ObtenerLuces(ventana));

    private VistaTrafico Trafico(string interseccion)
    {
        var configuracion = _trafico.Obtener(interseccion).Configuracion;
        return new VistaTrafico(
            configuracion.Escenario.ToString(),
            EscenariosTrafico.Nombre(configuracion.Escenario),
            EscenariosTrafico.Descripcion(configuracion.Escenario, interseccion),
            configuracion.LlegadasPorMinuto,
            EscenariosTrafico.NombreIntensidad(configuracion.LlegadasPorMinuto));
    }
}
