namespace Semaforos_Inteligentes.Web.Entities;

/// <summary>Inicio o cierre de sesión de un usuario. Tabla EventosSesion.</summary>
public class EventoSesion
{
    public long Id { get; set; }

    public int UsuarioId { get; set; }
    public Usuario Usuario { get; set; } = null!;

    public TipoEventoSesion Tipo { get; set; }

    /// <summary>Hora del evento, en UTC.</summary>
    public DateTime FechaUtc { get; set; }
}
