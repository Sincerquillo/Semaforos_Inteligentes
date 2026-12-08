using Semaforos_Inteligentes.Web.Entities;

namespace Semaforos_Inteligentes.Web.Services.Arduino.Protocolo;

/// <summary>
/// Traducción entre los códigos del protocolo ("N", "V", "VERDE"...) y las
/// enumeraciones del programa. Lanza FormatException si un código no es válido.
/// </summary>
public static class CodigosProtocolo
{
    /// <summary>Orden de los accesos en los mensajes: N, S, E, O.</summary>
    public static readonly IReadOnlyList<Orientacion> Accesos =
        [Orientacion.Norte, Orientacion.Sur, Orientacion.Este, Orientacion.Oeste];

    public static char Letra(Orientacion acceso) => acceso switch
    {
        Orientacion.Norte => 'N',
        Orientacion.Sur => 'S',
        Orientacion.Este => 'E',
        Orientacion.Oeste => 'O',
        _ => throw new ArgumentOutOfRangeException(nameof(acceso)),
    };

    public static Orientacion Acceso(char letra) => letra switch
    {
        'N' => Orientacion.Norte,
        'S' => Orientacion.Sur,
        'E' => Orientacion.Este,
        'O' => Orientacion.Oeste,
        _ => throw new FormatException($"Acceso desconocido: '{letra}'."),
    };

    /// <summary>"-" significa "ningún acceso".</summary>
    public static Orientacion? AccesoOpcional(string texto) =>
        texto == "-" ? null : Acceso(UnSoloCaracter(texto));

    public static char Letra(ColorSemaforo color) => color switch
    {
        ColorSemaforo.Rojo => 'R',
        ColorSemaforo.Amarillo => 'A',
        ColorSemaforo.Verde => 'V',
        _ => throw new ArgumentOutOfRangeException(nameof(color)),
    };

    public static ColorSemaforo Color(char letra) => letra switch
    {
        'R' => ColorSemaforo.Rojo,
        'A' => ColorSemaforo.Amarillo,
        'V' => ColorSemaforo.Verde,
        _ => throw new FormatException($"Color desconocido: '{letra}'."),
    };

    public static string Nombre(FaseControlador fase) => fase switch
    {
        FaseControlador.Reposo => "REPOSO",
        FaseControlador.Verde => "VERDE",
        FaseControlador.Amarillo => "AMARILLO",
        FaseControlador.Despeje => "DESPEJE",
        _ => throw new ArgumentOutOfRangeException(nameof(fase)),
    };

    public static FaseControlador Fase(string nombre) => nombre switch
    {
        "REPOSO" => FaseControlador.Reposo,
        "VERDE" => FaseControlador.Verde,
        "AMARILLO" => FaseControlador.Amarillo,
        "DESPEJE" => FaseControlador.Despeje,
        _ => throw new FormatException($"Fase desconocida: '{nombre}'."),
    };

    public static string Nombre(TurnoControlador turno) => turno switch
    {
        TurnoControlador.Normal => "NORMAL",
        TurnoControlador.Manual => "MANUAL",
        TurnoControlador.Emergencia => "EMERGENCIA",
        TurnoControlador.Corredor => "CORREDOR",
        _ => throw new ArgumentOutOfRangeException(nameof(turno)),
    };

    public static TurnoControlador Turno(string nombre) => nombre switch
    {
        "NORMAL" => TurnoControlador.Normal,
        "MANUAL" => TurnoControlador.Manual,
        "EMERGENCIA" => TurnoControlador.Emergencia,
        "CORREDOR" => TurnoControlador.Corredor,
        _ => throw new FormatException($"Turno desconocido: '{nombre}'."),
    };

    public static string Nombre(MotivoFinVerde motivo) => motivo switch
    {
        MotivoFinVerde.SinDemanda => "SIN_DEMANDA",
        MotivoFinVerde.Maximo => "MAXIMO",
        MotivoFinVerde.Manual => "MANUAL",
        MotivoFinVerde.Emergencia => "EMERGENCIA",
        MotivoFinVerde.Coordinacion => "COORDINACION",
        _ => throw new ArgumentOutOfRangeException(nameof(motivo)),
    };

    /// <summary>"-" significa "sin motivo".</summary>
    public static MotivoFinVerde? MotivoFin(string nombre) => nombre switch
    {
        "-" => null,
        "SIN_DEMANDA" => MotivoFinVerde.SinDemanda,
        "MAXIMO" => MotivoFinVerde.Maximo,
        "MANUAL" => MotivoFinVerde.Manual,
        "EMERGENCIA" => MotivoFinVerde.Emergencia,
        "COORDINACION" => MotivoFinVerde.Coordinacion,
        _ => throw new FormatException($"Motivo de fin de verde desconocido: '{nombre}'."),
    };

    public static char UnSoloCaracter(string texto) =>
        texto.Length == 1 ? texto[0] : throw new FormatException($"Se esperaba un solo carácter y llegó '{texto}'.");
}
