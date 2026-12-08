namespace Semaforos_Inteligentes.Web.Entities;

/// <summary>
/// Historial de cambios de configuración: parámetros y administración de cuentas.
/// Tabla CambiosConfiguracion.
/// </summary>
public class CambioConfiguracion
{
    public long Id { get; set; }

    public CategoriaCambio Categoria { get; set; }

    /// <summary>Qué cambió: la clave del parámetro o el nombre del usuario afectado.</summary>
    public string Elemento { get; set; } = "";

    public string? ValorAnterior { get; set; }
    public string? ValorNuevo { get; set; }

    /// <summary>Descripción del cambio; por ejemplo, "Cuenta deshabilitada".</summary>
    public string? Detalle { get; set; }

    /// <summary>Usuario responsable del cambio.</summary>
    public int UsuarioId { get; set; }
    public Usuario Usuario { get; set; } = null!;

    /// <summary>Hora del cambio, en UTC.</summary>
    public DateTime FechaUtc { get; set; }
}
