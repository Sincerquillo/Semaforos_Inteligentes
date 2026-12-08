namespace Semaforos_Inteligentes.Web.Entities;

/// <summary>
/// Activación o desactivación del corredor, o inicio y fin de una retención.
/// Tabla EventosCoordinacion. Las reglas (PC-01, PC-02 y PC-05, confirmadas el
/// 2026-12-05 y el 2026-12-06) están en Services/Coordinacion/ReglasCoordinacion.cs.
/// </summary>
public class EventoCoordinacion
{
    public long Id { get; set; }

    public TipoEventoCoordinacion Tipo { get; set; }

    /// <summary>Acceso retenido; solo en las retenciones.</summary>
    public int? AccesoId { get; set; }
    public Acceso? Acceso { get; set; }

    public string Motivo { get; set; } = "";

    /// <summary>Hora del servidor, en UTC.</summary>
    public DateTime FechaUtc { get; set; }

    public OrigenDatos Origen { get; set; }
}
