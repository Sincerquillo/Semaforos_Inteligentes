namespace Semaforos_Inteligentes.Web.Entities;

/// <summary>
/// Cambio de fase del controlador de una intersección. Tabla EventosFase.
/// Viene del mensaje "fase".
/// </summary>
public class EventoFase
{
    public long Id { get; set; }

    public int InterseccionId { get; set; }
    public Interseccion Interseccion { get; set; } = null!;

    public FaseControlador Fase { get; set; }

    /// <summary>
    /// Acceso en verde o en amarillo; null en reposo y en despeje. Debe ser un
    /// acceso de la misma intersección (lo garantiza la aplicación).
    /// </summary>
    public int? AccesoActivoId { get; set; }
    public Acceso? AccesoActivo { get; set; }

    public TurnoControlador Turno { get; set; }

    /// <summary>
    /// Solo en los amarillos: por qué terminó el verde (F0-10, desde la Fase 6B). Es null
    /// en las demás fases y en los datos de un firmware anterior que no lo informa.
    /// </summary>
    public MotivoFinVerde? MotivoFin { get; set; }

    /// <summary>Hora del servidor al recibir el cambio, en UTC.</summary>
    public DateTime FechaUtc { get; set; }

    public OrigenDatos Origen { get; set; }
}
