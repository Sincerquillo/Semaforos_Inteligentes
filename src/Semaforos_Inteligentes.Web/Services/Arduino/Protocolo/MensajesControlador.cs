using Semaforos_Inteligentes.Web.Entities;

namespace Semaforos_Inteligentes.Web.Services.Arduino.Protocolo;

// Mensajes que envía un controlador de intersección (el Arduino, el emulador
// de A o el motor de B). Son los JSON de una línea de las secciones 5.5 y 5.6
// de la especificación, ya interpretados. Los accesos van siempre en el
// orden N, S, E, O y los sensores en el orden S1, S2, S3.

public abstract record MensajeControlador;

/// <summary>{"tipo":"inicio","msg":"Semaforo listo"}</summary>
public sealed record MensajeInicio(string Texto) : MensajeControlador;

/// <summary>
/// Estado completo; el controlador lo envía cada segundo y al recibir "?".
/// <paramref name="Coordinacion"/> viene de los campos "corr" y "ret" (Fase 6). El
/// firmware anterior a la Fase 6B no los envía: entonces es null, y eso significa que
/// ese controlador todavía no acepta el comando X.
/// </summary>
public sealed record MensajeEstado(
    long Ms,
    FaseControlador Fase,
    Orientacion? Activo,
    TurnoControlador Turno,
    long T,
    IReadOnlyList<ColorSemaforo> Luces,
    IReadOnlyList<IReadOnlyList<bool>> Sensores,
    IReadOnlyList<int> Ocupacion,
    IReadOnlyList<Orientacion> Fila,
    Orientacion? Emergencia,
    Orientacion? Manual,
    EstadoCoordinacion? Coordinacion = null) : MensajeControlador;

/// <summary>
/// Coordinación vigente en el controlador (Fase 6): si el servidor le pide el corredor
/// Este–Oeste ("corr":1) y qué accesos tiene retenidos ("ret":"O").
/// </summary>
public sealed record EstadoCoordinacion(bool Corredor, IReadOnlyList<Orientacion> Retenidos);

/// <summary>
/// Cambio de fase, de acceso activo o de turno. En cada AMARILLO, <paramref name="Fin"/>
/// dice por qué terminó el verde (campo "fin", desde la Fase 6B); en las demás fases es null.
/// </summary>
public sealed record MensajeFase(
    long Ms, FaseControlador Fase, Orientacion? Activo, TurnoControlador Turno, MotivoFinVerde? Fin = null) : MensajeControlador;

/// <summary>Cambio de color de un semáforo.</summary>
public sealed record MensajeLuz(long Ms, Orientacion Acceso, ColorSemaforo De, ColorSemaforo A) : MensajeControlador;

/// <summary>Cambio de un sensor (1 = S1, 2 = S2, 3 = S3), después del antirrebote.</summary>
public sealed record MensajeSensor(long Ms, Orientacion Acceso, int Sensor, bool Detecta) : MensajeControlador;

/// <summary>Respuesta a un comando: el texto del comando, si se aceptó y una explicación.</summary>
public sealed record MensajeRespuesta(string Comando, bool Ok, string Texto) : MensajeControlador;

/// <summary>Tiempos vigentes en milisegundos (respuesta a "K").</summary>
public sealed record MensajeConfiguracion(IReadOnlyDictionary<string, int> Tiempos) : MensajeControlador;
