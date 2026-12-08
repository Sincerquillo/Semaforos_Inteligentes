using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Semaforos_Inteligentes.Web.Entities;

namespace Semaforos_Inteligentes.Web.Data.Configuraciones;

public class ConfiguracionAccionManual : IEntityTypeConfiguration<AccionManual>
{
    public void Configure(EntityTypeBuilder<AccionManual> entidad)
    {
        entidad.ToTable(tabla =>
        {
            tabla.HasCheckConstraint("CK_AccionesManuales_Resultado", Restricciones.SoloValoresDe<ResultadoAccion>("Resultado"));
            tabla.HasCheckConstraint("CK_AccionesManuales_Origen", Restricciones.SoloValoresDe<OrigenDatos>("Origen"));
            tabla.HasCheckConstraint("CK_AccionesManuales_Motivo", Restricciones.NoVacio("Motivo"));
        });

        entidad.Property(a => a.Motivo).HasMaxLength(200);
        entidad.Property(a => a.EstadoPrevio).HasMaxLength(500);
        entidad.Property(a => a.DetalleResultado).HasMaxLength(200);
        entidad.HasIndex(a => a.FechaUtc);
    }
}
