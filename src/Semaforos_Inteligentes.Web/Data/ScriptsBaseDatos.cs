namespace Semaforos_Inteligentes.Web.Data;

/// <summary>Convención de nombres de los scripts de la carpeta database/scripts.</summary>
public static class ScriptsBaseDatos
{
    /// <summary>
    /// Nombre del script de una migración: su número de orden con dos cifras y su
    /// nombre. Por ejemplo, la primera migración ("20261129..._Inicial") se guarda en
    /// "01_Inicial.sql". El script "00_crear_base_de_datos.sql" no es una migración.
    /// </summary>
    /// <param name="posicion">Posición de la migración, empezando en 0.</param>
    /// <param name="idMigracion">Identificador completo de la migración.</param>
    public static string NombreArchivo(int posicion, string idMigracion)
    {
        int guion = idMigracion.IndexOf('_');
        string nombre = guion >= 0 ? idMigracion[(guion + 1)..] : idMigracion;
        return $"{posicion + 1:00}_{nombre}.sql";
    }
}
