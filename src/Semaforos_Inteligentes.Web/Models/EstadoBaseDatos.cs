namespace Semaforos_Inteligentes.Web.Models;

/// <summary>Resultado de revisar la base de datos, para mostrarlo en la página inicial.</summary>
public class EstadoBaseDatos
{
    /// <summary>true si la aplicación pudo conectarse.</summary>
    public bool Conectada { get; init; }

    /// <summary>Scripts de database/scripts que todavía no se ejecutaron (vacío = al día).</summary>
    public IReadOnlyList<string> ScriptsPendientes { get; init; } = [];

    // Cantidad de filas de los datos de referencia (solo si está al día).
    public int Intersecciones { get; init; }
    public int Accesos { get; init; }
    public int Sensores { get; init; }
    public int Parametros { get; init; }

    public string Mensaje { get; init; } = "";
}
