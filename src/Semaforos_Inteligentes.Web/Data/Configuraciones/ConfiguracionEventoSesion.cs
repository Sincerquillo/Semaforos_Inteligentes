using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Semaforos_Inteligentes.Web.Entities;

namespace Semaforos_Inteligentes.Web.Data.Configuraciones;

public class ConfiguracionEventoSesion : IEntityTypeConfiguration<EventoSesion>
{
    public void Configure(EntityTypeBuilder<EventoSesion> entidad)
    {
        entidad.ToTable(tabla =>
            tabla.HasCheckConstraint("CK_EventosSesion_Tipo", Restricciones.SoloValoresDe<TipoEventoSesion>("Tipo")));

        entidad.HasIndex(e => e.FechaUtc);
    }
}
