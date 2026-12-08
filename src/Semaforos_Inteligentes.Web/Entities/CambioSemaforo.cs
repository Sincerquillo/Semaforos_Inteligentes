namespace Semaforos_Inteligentes.Web.Entities;

/// <summary>
/// Cambio de color de un semáforo (estado semafórico). Tabla CambiosSemaforo.
/// Viene del mensaje "luz" del controlador.
/// </summary>
public class CambioSemaforo
{
    public long Id { get; set; }

    public int AccesoId { get; set; }
    public Acceso Acceso { get; set; } = null!;

    public ColorSemaforo ColorAnterior { get; set; }
    public ColorSemaforo ColorNuevo { get; set; }

    /// <summary>Hora del servidor al recibir el cambio, en UTC.</summary>
    public DateTime FechaUtc { get; set; }

    public OrigenDatos Origen { get; set; }
}
