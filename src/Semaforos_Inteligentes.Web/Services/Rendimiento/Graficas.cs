using System.Globalization;
using Semaforos_Inteligentes.Web.Entities;

namespace Semaforos_Inteligentes.Web.Services.Rendimiento;

/// <summary>
/// Geometría y textos de las gráficas de Rendimiento (SVG dibujado en el servidor).
/// Marcas finas: barras de 24 px como máximo, con el extremo de datos redondeado (4 px)
/// y recto sobre la línea base; 2 px de separación entre barras vecinas.
/// </summary>
public static class Graficas
{
    public const int ClasesCalor = 5;

    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-DO");
    private static readonly CultureInfo Svg = CultureInfo.InvariantCulture;

    /// <summary>Número para un atributo SVG (siempre con punto decimal).</summary>
    public static string N(double valor) => Math.Round(valor, 2).ToString("0.##", Svg);

    /// <summary>Barra horizontal que crece desde x0: recta a la izquierda, redondeada a la derecha.</summary>
    public static string BarraHorizontal(double x0, double y, double largo, double grosor)
    {
        double r = Math.Min(4, Math.Min(largo, grosor / 2));
        double x1 = x0 + largo;
        return $"M{N(x0)},{N(y)} H{N(x1 - r)} Q{N(x1)},{N(y)} {N(x1)},{N(y + r)} V{N(y + grosor - r)} " +
               $"Q{N(x1)},{N(y + grosor)} {N(x1 - r)},{N(y + grosor)} H{N(x0)} Z";
    }

    /// <summary>Columna que crece hacia arriba desde la base: recta abajo, redondeada arriba.</summary>
    public static string Columna(double x, double baseY, double grosor, double alto)
    {
        double r = Math.Min(4, Math.Min(alto, grosor / 2));
        double y1 = baseY - alto;
        return $"M{N(x)},{N(baseY)} V{N(y1 + r)} Q{N(x)},{N(y1)} {N(x + r)},{N(y1)} H{N(x + grosor - r)} " +
               $"Q{N(x + grosor)},{N(y1)} {N(x + grosor)},{N(y1 + r)} V{N(baseY)} Z";
    }

    /// <summary>
    /// Escala de un eje con marcas redondas: el paso es 1, 2 o 5 por una potencia de 10 (unas
    /// <paramref name="marcas"/> marcas) y el tope, el primer múltiplo del paso que alcanza el máximo.
    /// Por ejemplo, con un máximo de 27: paso 10 y tope 30 (0, 10, 20, 30).
    /// </summary>
    public static (double Tope, double Paso) Escala(double maximo, int marcas = 4)
    {
        if (maximo <= 0)
        {
            return (1, 1);
        }
        double bruto = maximo / marcas;
        double potencia = Math.Pow(10, Math.Floor(Math.Log10(bruto)));
        double paso = new[] { 1.0, 2, 5, 10 }.Select(p => p * potencia).First(p => p >= bruto * (1 - 1e-9));
        return (Math.Ceiling(maximo / paso - 1e-9) * paso, paso);
    }

    /// <summary>
    /// Límites superiores de las clases del mapa de calor (intervalos iguales de 1 al
    /// máximo). Con un máximo de 5 o menos, cada valor es su propia clase.
    /// </summary>
    public static IReadOnlyList<int> LimitesCalor(int maximo)
    {
        if (maximo <= 0)
        {
            return [];
        }
        if (maximo <= ClasesCalor)
        {
            return Enumerable.Range(1, maximo).ToList();
        }
        return Enumerable.Range(1, ClasesCalor)
            .Select(k => (int)Math.Ceiling(maximo * k / (double)ClasesCalor))
            .Distinct()
            .ToList();
    }

    /// <summary>Clase de un valor: 0 = sin activaciones; 1 a 5 de menos a más.</summary>
    public static int ClaseCalor(int valor, IReadOnlyList<int> limites)
    {
        if (valor <= 0)
        {
            return 0;
        }
        for (int i = 0; i < limites.Count; i++)
        {
            if (valor <= limites[i])
            {
                // Con pocas clases se usan los pasos más oscuros, para que se vean sobre la superficie.
                return ClasesCalor - limites.Count + i + 1;
            }
        }
        return ClasesCalor;
    }

    public static string Segundos(double? segundos) =>
        segundos is { } s ? $"{s.ToString(s < 10 ? "0.0" : "0", Cultura)} s" : "sin datos";

    public static string Entero(int valor) => valor.ToString("N0", Cultura);

    public static string Porcentaje(int parte, int total) =>
        total == 0 ? "0 %" : $"{(100.0 * parte / total).ToString("0", Cultura)} %";

    public static string NombreMotivo(MotivoFinVerde? motivo) => motivo switch
    {
        MotivoFinVerde.SinDemanda => "Sin más demanda",
        MotivoFinVerde.Maximo => "Llegó al máximo",
        MotivoFinVerde.Manual => "Orden manual",
        MotivoFinVerde.Emergencia => "Emergencia",
        MotivoFinVerde.Coordinacion => "Coordinación",
        _ => "Sin dato",
    };

    public static string NombreInterseccion(string codigo) => codigo == "A" ? "A (maqueta)" : "B (virtual)";
}
