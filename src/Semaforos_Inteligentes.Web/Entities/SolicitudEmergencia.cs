namespace Semaforos_Inteligentes.Web.Entities;

/// <summary>Solicitud de prioridad para un vehículo de emergencia. Tabla SolicitudesEmergencia.</summary>
public class SolicitudEmergencia
{
    public int Id { get; set; }

    public int SolicitanteId { get; set; }
    public Usuario Solicitante { get; set; } = null!;

    public TipoVehiculoEmergencia TipoVehiculo { get; set; }

    /// <summary>Descripción breve escrita por quien la solicita.</summary>
    public string Descripcion { get; set; } = "";

    /// <summary>Acceso que debe recibir el verde (de él se obtiene la intersección).</summary>
    public int AccesoId { get; set; }
    public Acceso Acceso { get; set; } = null!;

    public EstadoSolicitudEmergencia Estado { get; set; }

    /// <summary>Hora de recepción, en UTC.</summary>
    public DateTime FechaRecepcionUtc { get; set; }

    /// <summary>Hora en que el acceso recibió el verde de emergencia, en UTC.</summary>
    public DateTime? FechaVerdeUtc { get; set; }

    /// <summary>Hora en que terminó (atendida, rechazada o cancelada), en UTC.</summary>
    public DateTime? FechaCierreUtc { get; set; }

    /// <summary>Lo que hizo el sistema; por ejemplo, el comando enviado o el motivo del rechazo.</summary>
    public string? AccionEjecutada { get; set; }

    /// <summary>Usuario que la canceló o la rechazó, si corresponde.</summary>
    public int? CerradaPorId { get; set; }
    public Usuario? CerradaPor { get; set; }

    public OrigenDatos Origen { get; set; }
}
