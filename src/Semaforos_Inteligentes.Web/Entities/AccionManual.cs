namespace Semaforos_Inteligentes.Web.Entities;

/// <summary>Orden de turno manual pedida por un usuario. Tabla AccionesManuales.</summary>
public class AccionManual
{
    public int Id { get; set; }

    public int UsuarioId { get; set; }
    public Usuario Usuario { get; set; } = null!;

    /// <summary>Acceso pedido (de él se obtiene la intersección).</summary>
    public int AccesoId { get; set; }
    public Acceso Acceso { get; set; } = null!;

    /// <summary>Motivo escrito por el usuario. Obligatorio.</summary>
    public string Motivo { get; set; } = "";

    /// <summary>Estado de la intersección cuando se pidió la orden (fase, acceso activo, luces y fila).</summary>
    public string EstadoPrevio { get; set; } = "";

    public ResultadoAccion Resultado { get; set; }

    /// <summary>Explicación del resultado; por ejemplo, la respuesta del controlador.</summary>
    public string? DetalleResultado { get; set; }

    /// <summary>Hora de la solicitud, en UTC.</summary>
    public DateTime FechaUtc { get; set; }

    public OrigenDatos Origen { get; set; }
}
