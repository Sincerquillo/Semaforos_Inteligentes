using Semaforos_Inteligentes.Web.Entities;

namespace Semaforos_Inteligentes.Web.Services.Registro;

// Eventos que esperan en la cola para guardarse en la base de datos. La hora es la
// del servidor al recibirlos, en UTC (sección 6.3, punto 8).

/// <param name="Interseccion">"A" o "B".</param>
public abstract record RegistroEvento(string Interseccion, DateTime FechaUtc, OrigenDatos Origen);

public sealed record RegistroLuz(
    string Interseccion, DateTime FechaUtc, OrigenDatos Origen,
    Orientacion Acceso, ColorSemaforo De, ColorSemaforo A)
    : RegistroEvento(Interseccion, FechaUtc, Origen);

public sealed record RegistroSensor(
    string Interseccion, DateTime FechaUtc, OrigenDatos Origen,
    Orientacion Acceso, int Sensor, bool Detecta)
    : RegistroEvento(Interseccion, FechaUtc, Origen);

/// <param name="Fin">Solo en los amarillos: por qué terminó el verde (F0-10).</param>
public sealed record RegistroFase(
    string Interseccion, DateTime FechaUtc, OrigenDatos Origen,
    FaseControlador Fase, Orientacion? Activo, TurnoControlador Turno, MotivoFinVerde? Fin = null)
    : RegistroEvento(Interseccion, FechaUtc, Origen);

/// <summary>
/// Activación o fin del corredor, o inicio o fin de una retención (Fase 6). En las
/// retenciones, <paramref name="Acceso"/> es el acceso retenido de esa intersección; en
/// el corredor es null.
/// </summary>
public sealed record RegistroCoordinacion(
    string Interseccion, DateTime FechaUtc, OrigenDatos Origen,
    TipoEventoCoordinacion Tipo, Orientacion? Acceso, string Motivo)
    : RegistroEvento(Interseccion, FechaUtc, Origen);
