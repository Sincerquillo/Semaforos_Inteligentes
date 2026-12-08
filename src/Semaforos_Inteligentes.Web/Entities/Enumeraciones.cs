namespace Semaforos_Inteligentes.Web.Entities;

// Valores posibles de algunas columnas. En la base de datos se guardan como
// texto (por ejemplo "Rojo" o "Verde") y cada columna tiene una restricción
// CHECK que solo acepta estos valores.

/// <summary>Perfil de un usuario (especificación, sección 8.1).</summary>
public enum PerfilUsuario
{
    Administrador,
    Operador,
    Visualizador,
    SolicitanteEmergencia,
}

/// <summary>Física (maqueta con Arduino) o virtual (simulada por el servidor).</summary>
public enum TipoInterseccion
{
    Fisica,
    Virtual,
}

/// <summary>Orientación de un acceso de la intersección.</summary>
public enum Orientacion
{
    Norte,
    Sur,
    Este,
    Oeste,
}

public enum ColorSemaforo
{
    Rojo,
    Amarillo,
    Verde,
}

/// <summary>
/// De dónde vienen los datos: Real = Arduino de la maqueta, Emulado = emulador
/// de la intersección A, Simulado = intersección B.
/// </summary>
public enum OrigenDatos
{
    Real,
    Emulado,
    Simulado,
}

/// <summary>Fases del controlador (especificación, sección 5.6).</summary>
public enum FaseControlador
{
    Reposo,
    Verde,
    Amarillo,
    Despeje,
}

/// <summary>
/// Turno del verde (especificación, sección 5.6). Corredor = Este y Oeste en verde a
/// la vez por la coordinación A–B (Fase 6, PC-01).
/// </summary>
public enum TurnoControlador
{
    Normal,
    Manual,
    Emergencia,
    Corredor,
}

/// <summary>
/// Por qué terminó un verde (F0-10, Fase 6B). El controlador lo informa en el mensaje
/// "fase" de cada amarillo (campo "fin") y alimenta el gráfico «cómo terminó cada verde».
/// </summary>
public enum MotivoFinVerde
{
    /// <summary>Pasó EXT sin detección (después del verde mínimo).</summary>
    SinDemanda,
    /// <summary>Llegó al verde máximo (VMAX).</summary>
    Maximo,
    /// <summary>Lo cortó un turno manual pedido para otro acceso, o terminó el turno manual.</summary>
    Manual,
    /// <summary>Lo cortó una emergencia, o terminó o se canceló el verde de emergencia.</summary>
    Emergencia,
    /// <summary>Lo cortó el corredor Este–Oeste, o el servidor dejó de pedir el corredor.</summary>
    Coordinacion,
}

/// <summary>Resultado de una orden manual.</summary>
public enum ResultadoAccion
{
    Aceptada,
    Rechazada,
    SinRespuesta,
}

public enum TipoVehiculoEmergencia
{
    Ambulancia,
    Bomberos,
    Policia,
}

/// <summary>Estados de una solicitud de emergencia (especificación, sección 8.5).</summary>
public enum EstadoSolicitudEmergencia
{
    Pendiente,
    Atendida,
    Rechazada,
    Cancelada,
}

/// <summary>Eventos de la coordinación A–B (especificación, sección 7.2).</summary>
public enum TipoEventoCoordinacion
{
    CorredorActivado,
    CorredorDesactivado,
    RetencionIniciada,
    RetencionFinalizada,
}

public enum TipoEventoSesion
{
    Inicio,
    Cierre,
}

/// <summary>
/// Qué tipo de configuración cambió. Simulacion = escenario o intensidad del tráfico
/// simulado (Fase 6, PC-07).
/// </summary>
public enum CategoriaCambio
{
    Parametro,
    Usuario,
    Simulacion,
}
