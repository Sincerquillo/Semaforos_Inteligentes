using Semaforos_Inteligentes.Web.Entities;

namespace Semaforos_Inteligentes.Web.Services.Arduino.Protocolo;

/// <summary>Tiempos que se pueden cambiar con el comando T (mismas claves que el firmware).</summary>
public enum ParametroTiempo
{
    VMIN,
    VMAX,
    EXT,
    AMA,
    DES,
    MAN,
    EMG,
}

/// <summary>Qué hace un comando.</summary>
public enum TipoComando
{
    PedirEstado,
    PedirConfiguracion,
    TurnoManual,
    Emergencia,
    CancelarEmergencia,
    CambiarTiempo,
    Coordinacion,
}

/// <summary>
/// Comando para un controlador. Solo se puede crear con los métodos de esta clase,
/// a partir de valores validados: el servidor nunca reenvía al puerto un texto
/// escrito por un usuario (sección 6.3, punto 11).
/// </summary>
public sealed class ComandoControlador
{
    /// <summary>
    /// Límites del comando T en milisegundos; son los mismos que acepta el firmware
    /// (propuesta F0-9). El amarillo nunca baja de 2000 ms.
    /// </summary>
    public static readonly IReadOnlyDictionary<ParametroTiempo, (int Minimo, int Maximo)> Limites =
        new Dictionary<ParametroTiempo, (int, int)>
        {
            [ParametroTiempo.VMIN] = (1000, 60000),
            [ParametroTiempo.VMAX] = (1000, 120000),
            [ParametroTiempo.EXT] = (500, 10000),
            [ParametroTiempo.AMA] = (2000, 10000),
            [ParametroTiempo.DES] = (500, 10000),
            [ParametroTiempo.MAN] = (1000, 60000),
            [ParametroTiempo.EMG] = (1000, 60000),
        };

    private ComandoControlador(TipoComando tipo, string texto)
    {
        Tipo = tipo;
        Texto = texto;
    }

    public TipoComando Tipo { get; }

    /// <summary>Texto exacto que se envía, sin el salto de línea. Por ejemplo, "M,N".</summary>
    public string Texto { get; }

    /// <summary>"?" → el controlador responde con un mensaje estado.</summary>
    public static ComandoControlador PedirEstado() => new(TipoComando.PedirEstado, "?");

    /// <summary>"K" → el controlador responde con un mensaje config.</summary>
    public static ComandoControlador PedirConfiguracion() => new(TipoComando.PedirConfiguracion, "K");

    public static ComandoControlador TurnoManual(Orientacion acceso) =>
        new(TipoComando.TurnoManual, $"M,{CodigosProtocolo.Letra(acceso)}");

    public static ComandoControlador Emergencia(Orientacion acceso) =>
        new(TipoComando.Emergencia, $"E,{CodigosProtocolo.Letra(acceso)}");

    public static ComandoControlador CancelarEmergencia() => new(TipoComando.CancelarEmergencia, "C");

    /// <exception cref="ArgumentOutOfRangeException">Si el valor está fuera de los límites.</exception>
    public static ComandoControlador CambiarTiempo(ParametroTiempo parametro, int milisegundos)
    {
        if (!Limites.TryGetValue(parametro, out var limite))
        {
            throw new ArgumentOutOfRangeException(nameof(parametro));
        }
        if (milisegundos < limite.Minimo || milisegundos > limite.Maximo)
        {
            throw new ArgumentOutOfRangeException(nameof(milisegundos),
                $"{parametro} debe estar entre {limite.Minimo} y {limite.Maximo} ms.");
        }
        return new ComandoControlador(TipoComando.CambiarTiempo, $"T,{parametro},{milisegundos}");
    }

    /// <summary>
    /// "X,c,r" (Fase 6, coordinación A–B): c = 1 pide el corredor Este–Oeste y c = 0 no;
    /// r son los accesos retenidos, en el orden N, S, E, O ("-" = ninguno). Por ejemplo,
    /// "X,1,-" o "X,0,O". El servidor lo repite cada segundo: si el controlador deja de
    /// recibirlo, vuelve solo al modo normal.
    /// </summary>
    /// <exception cref="ArgumentException">Si se pide el corredor junto con retenciones.</exception>
    public static ComandoControlador Coordinacion(bool corredor, IEnumerable<Orientacion> retenidos)
    {
        var letras = retenidos.Distinct().Order().Select(CodigosProtocolo.Letra).ToArray();
        if (corredor && letras.Length > 0)
        {
            throw new ArgumentException("El corredor no se combina con retenciones.", nameof(retenidos));
        }
        string accesos = letras.Length == 0 ? "-" : new string(letras);
        return new ComandoControlador(TipoComando.Coordinacion, $"X,{(corredor ? 1 : 0)},{accesos}");
    }

    /// <summary>¿Este mensaje es la respuesta a este comando?</summary>
    public bool EsRespuesta(MensajeControlador mensaje) => Tipo switch
    {
        TipoComando.PedirEstado => mensaje is MensajeEstado,
        TipoComando.PedirConfiguracion => mensaje is MensajeConfiguracion,
        _ => mensaje is MensajeRespuesta respuesta && respuesta.Comando == Texto,
    };

    public override string ToString() => Texto;
}
