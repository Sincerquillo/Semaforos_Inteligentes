namespace Semaforos_Inteligentes.Web.Data.Configuraciones;

/// <summary>Ayudas para escribir restricciones CHECK.</summary>
internal static class Restricciones
{
    /// <summary>
    /// Condición "[Columna] IN ('Valor1', 'Valor2', ...)" con los nombres de una
    /// enumeración, que es como se guardan en la base de datos.
    /// </summary>
    public static string SoloValoresDe<TEnum>(string columna)
        where TEnum : struct, Enum
    {
        var valores = Enum.GetNames<TEnum>().Select(nombre => $"'{nombre}'");
        return $"[{columna}] IN ({string.Join(", ", valores)})";
    }

    /// <summary>Condición para que un texto obligatorio no quede en blanco.</summary>
    public static string NoVacio(string columna) => $"LEN(LTRIM([{columna}])) > 0";
}
