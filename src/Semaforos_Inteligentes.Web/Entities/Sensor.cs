namespace Semaforos_Inteligentes.Web.Entities;

/// <summary>Sensor de presencia S1, S2 o S3 de un acceso. Tabla Sensores.</summary>
public class Sensor
{
    public int Id { get; set; }

    public int AccesoId { get; set; }
    public Acceso Acceso { get; set; } = null!;

    /// <summary>1 = S1 (junto a la línea de pare), 2 = S2 (intermedio), 3 = S3 (lejano).</summary>
    public byte Posicion { get; set; }

    /// <summary>Distancia a la intersección en la maqueta, en centímetros.</summary>
    public decimal DistanciaCm { get; set; }

    public string Ubicacion { get; set; } = "";
}
