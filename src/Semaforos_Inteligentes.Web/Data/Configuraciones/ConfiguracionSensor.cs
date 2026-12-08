using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Semaforos_Inteligentes.Web.Entities;

namespace Semaforos_Inteligentes.Web.Data.Configuraciones;

public class ConfiguracionSensor : IEntityTypeConfiguration<Sensor>
{
    public void Configure(EntityTypeBuilder<Sensor> entidad)
    {
        entidad.ToTable(tabla =>
        {
            tabla.HasCheckConstraint("CK_Sensores_Posicion", "[Posicion] BETWEEN 1 AND 3");
            tabla.HasCheckConstraint("CK_Sensores_DistanciaCm", "[DistanciaCm] > 0");
        });

        entidad.Property(s => s.Id).ValueGeneratedNever();

        // Cada acceso tiene un solo S1, un solo S2 y un solo S3.
        entidad.HasIndex(s => new { s.AccesoId, s.Posicion }).IsUnique();

        entidad.Property(s => s.DistanciaCm).HasPrecision(4, 1);
        entidad.Property(s => s.Ubicacion).HasMaxLength(50);

        entidad.HasData(DatosDeReferencia());
    }

    /// <summary>
    /// 24 sensores: S1, S2 y S3 de cada uno de los 8 accesos (sección 4.2 de la
    /// especificación). El sensor S{p} del acceso {a} tiene el Id (a - 1) * 3 + p.
    /// </summary>
    public static object[] DatosDeReferencia()
    {
        var posiciones = new (byte Posicion, decimal DistanciaCm, string Ubicacion)[]
        {
            (1, 3m, "Junto a la línea de pare"),
            (2, 9m, "Zona intermedia"),
            (3, 15m, "Zona lejana"),
        };

        var sensores = new List<object>();
        for (int acceso = 1; acceso <= 8; acceso++)
        {
            foreach (var (posicion, distancia, ubicacion) in posiciones)
            {
                sensores.Add(new
                {
                    Id = (acceso - 1) * 3 + posicion,
                    AccesoId = acceso,
                    Posicion = posicion,
                    DistanciaCm = distancia,
                    Ubicacion = ubicacion,
                });
            }
        }
        return sensores.ToArray();
    }
}
