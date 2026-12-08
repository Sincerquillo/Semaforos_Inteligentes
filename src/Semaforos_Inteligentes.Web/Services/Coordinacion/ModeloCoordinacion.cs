using Semaforos_Inteligentes.Web.Entities;
using Semaforos_Inteligentes.Web.Services.Arduino.Protocolo;

namespace Semaforos_Inteligentes.Web.Services.Coordinacion;

/// <summary>
/// Parámetros de la coordinación A–B, en milisegundos (tabla Parametros, Fase 6).
/// Los valores por defecto son los que confirmó el equipo el 2026-12-05.
/// </summary>
/// <param name="ActivacionMs">CORACT: los 6 sensores de un sentido llenos este tiempo activan el corredor.</param>
/// <param name="MaximoCorredorMs">CORMAX: duración máxima del corredor si esperan vehículos en Norte o Sur (PC-02).</param>
/// <param name="SaturacionMs">SATUR: con sus 3 sensores activos este tiempo, una vía está llena (PC-05).</param>
/// <param name="RetencionMaximaMs">RETMAX: máximo que espera un acceso retenido con vehículos (PC-05).</param>
/// <param name="VerdeMinimoMs">VMIN: el corredor dura al menos esto.</param>
/// <param name="ExtensionMs">EXT: sin vehículos en Este ni Oeste durante este tiempo, el corredor termina.</param>
public sealed record ParametrosCoordinacion(
    int ActivacionMs, int MaximoCorredorMs, int SaturacionMs, int RetencionMaximaMs, int VerdeMinimoMs, int ExtensionMs)
{
    public static readonly ParametrosCoordinacion PorDefecto = new(4000, 35000, 3000, 20000, 6000, 2000);

    /// <summary>Claves de la tabla Parametros que se leen.</summary>
    public static readonly IReadOnlyList<string> Claves = ["CORACT", "CORMAX", "SATUR", "RETMAX", "VMIN", "EXT"];

    /// <summary>
    /// Toma los valores guardados que sean números válidos (de 0,5 s a 10 min); los que
    /// faltan o no son válidos quedan con el valor por defecto.
    /// </summary>
    public static ParametrosCoordinacion Desde(IReadOnlyDictionary<string, string>? valores)
    {
        int Leer(string clave, int defecto) =>
            valores is not null && valores.TryGetValue(clave, out var texto)
            && int.TryParse(texto, out int valor) && valor is >= 500 and <= 600_000
                ? valor
                : defecto;

        var d = PorDefecto;
        return new ParametrosCoordinacion(
            Leer("CORACT", d.ActivacionMs),
            Leer("CORMAX", d.MaximoCorredorMs),
            Leer("SATUR", d.SaturacionMs),
            Leer("RETMAX", d.RetencionMaximaMs),
            Leer("VMIN", d.VerdeMinimoMs),
            Leer("EXT", d.ExtensionMs));
    }
}

/// <summary>Sentido del tránsito denso que activa el corredor.</summary>
public enum SentidoCorredor
{
    /// <summary>Hacia el este: Oeste de A y Oeste de B.</summary>
    OesteEste,

    /// <summary>Hacia el oeste: Este de B y Este de A.</summary>
    EsteOeste,
}

/// <summary>Lo que el servidor le pide a una intersección con el comando X.</summary>
public sealed record PedidoCoordinacion(bool Corredor, IReadOnlyList<Orientacion> Retenidos)
{
    public static readonly PedidoCoordinacion Normal = new(false, []);

    public bool EsNormal => !Corredor && Retenidos.Count == 0;

    public bool Igual(PedidoCoordinacion otro) => Corredor == otro.Corredor && Retenidos.SequenceEqual(otro.Retenidos);

    public ComandoControlador Comando() => ComandoControlador.Coordinacion(Corredor, Retenidos);
}

/// <summary>Activación o fin del corredor, o inicio o fin de una retención (tabla EventosCoordinacion).</summary>
/// <param name="Interseccion">La del acceso retenido; en el corredor, "A".</param>
/// <param name="Acceso">Acceso retenido; null en el corredor.</param>
public sealed record EventoDecidido(TipoEventoCoordinacion Tipo, string Interseccion, Orientacion? Acceso, string Motivo);

public sealed record ResultadoCoordinacion(
    PedidoCoordinacion ParaA,
    PedidoCoordinacion ParaB,
    IReadOnlyList<EventoDecidido> Eventos,
    VistaCoordinacion Vista);

// ----------------------------------------------------------------------
// Lo que se muestra (endpoint JSON y página inicial)
// ----------------------------------------------------------------------

/// <param name="Estado">SinDatos, Normal, Corredor o Retencion.</param>
/// <param name="Detalle">Explicación en palabras.</param>
/// <param name="Sentidos">Cuántos de los 6 sensores de cada sentido están activos, para ver si el corredor se acerca.</param>
/// <param name="EsperandoNorteSur">
/// Después de cortar el corredor a los 35 s: accesos de Norte o Sur que deben recibir
/// verde antes de que el corredor pueda volver.
/// </param>
/// <param name="CoordinacionEnA">
/// true si A acepta el comando de coordinación: el emulador sí; el Arduino, desde la Fase 6B.
/// Sin él, el corredor y la retención del Este de B se aplican solo en B.
/// </param>
public sealed record VistaCoordinacion(
    string Estado,
    string Detalle,
    VistaCorredor? Corredor,
    IReadOnlyList<VistaRetencion> Retenciones,
    IReadOnlyList<VistaSentido> Sentidos,
    IReadOnlyList<string> EsperandoNorteSur,
    bool CoordinacionEnA,
    ParametrosCoordinacion Parametros);

public sealed record VistaCorredor(string Sentido, DateTime DesdeUtc, double Segundos);

/// <param name="SegundosEsperando">Cuánto lleva esperando con vehículos (cuenta para el máximo de 20 s).</param>
public sealed record VistaRetencion(string Interseccion, string Acceso, string ViaReceptora, DateTime DesdeUtc, double? SegundosEsperando);

/// <param name="SensoresActivos">De 0 a 6.</param>
/// <param name="SegundosLlenos">Desde cuándo están los 6 activos; null si no lo están.</param>
public sealed record VistaSentido(string Sentido, string Accesos, int SensoresActivos, double? SegundosLlenos);
