using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Semaforos_Inteligentes.Web.Entities;

namespace Semaforos_Inteligentes.Web.Data.Configuraciones;

public class ConfiguracionAcceso : IEntityTypeConfiguration<Acceso>
{
    public void Configure(EntityTypeBuilder<Acceso> entidad)
    {
        entidad.ToTable(tabla =>
            tabla.HasCheckConstraint("CK_Accesos_Orientacion", Restricciones.SoloValoresDe<Orientacion>("Orientacion")));

        entidad.Property(a => a.Id).ValueGeneratedNever();

        // Cada intersección tiene un solo acceso por orientación.
        entidad.HasIndex(a => new { a.InterseccionId, a.Orientacion }).IsUnique();

        entidad.HasData(DatosDeReferencia());
    }

    /// <summary>
    /// 8 accesos: 1 a 4 son N, S, E y O de la intersección A; 5 a 8, los de la B.
    /// </summary>
    public static object[] DatosDeReferencia()
    {
        var accesos = new List<object>();
        int id = 1;
        foreach (int interseccion in new[] { ConfiguracionInterseccion.IdInterseccionA, ConfiguracionInterseccion.IdInterseccionB })
        {
            foreach (Orientacion orientacion in Enum.GetValues<Orientacion>())
            {
                accesos.Add(new { Id = id, InterseccionId = interseccion, Orientacion = orientacion });
                id++;
            }
        }
        return accesos.ToArray();
    }
}
