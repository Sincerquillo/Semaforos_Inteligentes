namespace Semaforos_Inteligentes.Web.Entities;

/// <summary>
/// Cambio de un sensor (empezó o dejó de detectar). Tabla EventosSensor.
/// Viene del mensaje "sensor"; no se guarda cada lectura.
/// </summary>
public class EventoSensor
{
    public long Id { get; set; }

    public int SensorId { get; set; }
    public Sensor Sensor { get; set; } = null!;

    /// <summary>true = empezó a detectar un vehículo; false = dejó de detectarlo.</summary>
    public bool Detecta { get; set; }

    /// <summary>Hora del servidor al recibir el cambio, en UTC.</summary>
    public DateTime FechaUtc { get; set; }

    public OrigenDatos Origen { get; set; }
}
