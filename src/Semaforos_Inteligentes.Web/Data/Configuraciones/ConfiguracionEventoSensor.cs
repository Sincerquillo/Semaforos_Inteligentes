using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Semaforos_Inteligentes.Web.Entities;

namespace Semaforos_Inteligentes.Web.Data.Configuraciones;

public class ConfiguracionEventoSensor : IEntityTypeConfiguration<EventoSensor>
{
    public void Configure(EntityTypeBuilder<EventoSensor> entidad)
    {
        entidad.ToTable(tabla =>
            tabla.HasCheckConstraint("CK_EventosSensor_Origen", Restricciones.SoloValoresDe<OrigenDatos>("Origen")));

        entidad.HasIndex(e => e.FechaUtc);
    }
}
