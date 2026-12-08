using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Semaforos_Inteligentes.Web.Entities;

namespace Semaforos_Inteligentes.Web.Data.Configuraciones;

public class ConfiguracionCambioConfiguracion : IEntityTypeConfiguration<CambioConfiguracion>
{
    public void Configure(EntityTypeBuilder<CambioConfiguracion> entidad)
    {
        entidad.ToTable(tabla =>
        {
            tabla.HasCheckConstraint("CK_CambiosConfiguracion_Categoria", Restricciones.SoloValoresDe<CategoriaCambio>("Categoria"));
            tabla.HasCheckConstraint("CK_CambiosConfiguracion_Elemento", Restricciones.NoVacio("Elemento"));
        });

        entidad.Property(c => c.Elemento).HasMaxLength(100);
        entidad.Property(c => c.ValorAnterior).HasMaxLength(200);
        entidad.Property(c => c.ValorNuevo).HasMaxLength(200);
        entidad.Property(c => c.Detalle).HasMaxLength(300);
        entidad.HasIndex(c => c.FechaUtc);
    }
}
