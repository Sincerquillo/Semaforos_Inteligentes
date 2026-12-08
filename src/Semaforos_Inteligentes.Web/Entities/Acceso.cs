namespace Semaforos_Inteligentes.Web.Entities;

/// <summary>Acceso (Norte, Sur, Este u Oeste) de una intersección. Tabla Accesos.</summary>
public class Acceso
{
    public int Id { get; set; }

    public int InterseccionId { get; set; }
    public Interseccion Interseccion { get; set; } = null!;

    /// <summary>Única dentro de cada intersección.</summary>
    public Orientacion Orientacion { get; set; }

    public List<Sensor> Sensores { get; set; } = new();
}
