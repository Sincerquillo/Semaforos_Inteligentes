using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Semaforos_Inteligentes.Web.Entities;

namespace Semaforos_Inteligentes.Web.Data.Configuraciones;

public class ConfiguracionInterseccion : IEntityTypeConfiguration<Interseccion>
{
    // Identificadores fijos de los datos de referencia.
    public const int IdInterseccionA = 1;
    public const int IdInterseccionB = 2;

    public void Configure(EntityTypeBuilder<Interseccion> entidad)
    {
        entidad.ToTable(tabla =>
            tabla.HasCheckConstraint("CK_Intersecciones_Tipo", Restricciones.SoloValoresDe<TipoInterseccion>("Tipo")));

        // Los identificadores los fijan los datos de referencia (no son autonuméricos).
        entidad.Property(i => i.Id).ValueGeneratedNever();

        entidad.Property(i => i.Codigo).HasMaxLength(1);
        entidad.HasIndex(i => i.Codigo).IsUnique();

        entidad.Property(i => i.Nombre).HasMaxLength(100);

        entidad.HasData(
            new { Id = IdInterseccionA, Codigo = "A", Nombre = "Intersección A (maqueta)", Tipo = TipoInterseccion.Fisica },
            new { Id = IdInterseccionB, Codigo = "B", Nombre = "Intersección B (virtual)", Tipo = TipoInterseccion.Virtual });
    }
}
