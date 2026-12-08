namespace Semaforos_Inteligentes.Web.Entities;

/// <summary>Intersección A (física) o B (virtual). Tabla Intersecciones.</summary>
public class Interseccion
{
    public int Id { get; set; }

    /// <summary>"A" o "B". Único.</summary>
    public string Codigo { get; set; } = "";

    public string Nombre { get; set; } = "";

    public TipoInterseccion Tipo { get; set; }

    public List<Acceso> Accesos { get; set; } = new();
}
