namespace Semaforos_Inteligentes.Web.Entities;

/// <summary>
/// Parámetro vigente del controlador. Tabla Parametros.
/// Los tiempos usan las mismas claves que el comando T del firmware (VMIN, VMAX, EXT,
/// AMA, DES, MAN y EMG) y se guardan en milisegundos.
/// </summary>
public class Parametro
{
    /// <summary>Clave, por ejemplo "VMIN". Es la clave primaria.</summary>
    public string Clave { get; set; } = "";

    /// <summary>Valor vigente, guardado como texto (los tiempos, en milisegundos).</summary>
    public string Valor { get; set; } = "";

    public string Descripcion { get; set; } = "";

    /// <summary>Última modificación, en UTC (null = valor por defecto).</summary>
    public DateTime? FechaModificacionUtc { get; set; }

    /// <summary>Quién hizo la última modificación (null = valor por defecto).</summary>
    public int? ModificadoPorId { get; set; }
    public Usuario? ModificadoPor { get; set; }
}
