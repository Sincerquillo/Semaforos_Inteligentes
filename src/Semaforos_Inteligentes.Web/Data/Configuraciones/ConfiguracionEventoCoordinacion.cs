using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Semaforos_Inteligentes.Web.Entities;

namespace Semaforos_Inteligentes.Web.Data.Configuraciones;

public class ConfiguracionEventoCoordinacion : IEntityTypeConfiguration<EventoCoordinacion>
{
    public void Configure(EntityTypeBuilder<EventoCoordinacion> entidad)
    {
        entidad.ToTable(tabla =>
        {
            tabla.HasCheckConstraint("CK_EventosCoordinacion_Tipo", Restricciones.SoloValoresDe<TipoEventoCoordinacion>("Tipo"));
            tabla.HasCheckConstraint("CK_EventosCoordinacion_Origen", Restricciones.SoloValoresDe<OrigenDatos>("Origen"));
            tabla.HasCheckConstraint("CK_EventosCoordinacion_Motivo", Restricciones.NoVacio("Motivo"));
        });

        entidad.Property(e => e.Motivo).HasMaxLength(300);
        entidad.HasIndex(e => e.FechaUtc);
    }
}
