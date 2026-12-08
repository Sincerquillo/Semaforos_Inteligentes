using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Semaforos_Inteligentes.Web.Entities;

namespace Semaforos_Inteligentes.Web.Data.Configuraciones;

public class ConfiguracionEventoFase : IEntityTypeConfiguration<EventoFase>
{
    public void Configure(EntityTypeBuilder<EventoFase> entidad)
    {
        entidad.ToTable(tabla =>
        {
            tabla.HasCheckConstraint("CK_EventosFase_Fase", Restricciones.SoloValoresDe<FaseControlador>("Fase"));
            tabla.HasCheckConstraint("CK_EventosFase_Turno", Restricciones.SoloValoresDe<TurnoControlador>("Turno"));
            tabla.HasCheckConstraint("CK_EventosFase_Origen", Restricciones.SoloValoresDe<OrigenDatos>("Origen"));
            // Una columna que acepta nulos: el CHECK solo revisa los valores que no son null.
            tabla.HasCheckConstraint("CK_EventosFase_MotivoFin", Restricciones.SoloValoresDe<MotivoFinVerde>("MotivoFin"));
        });

        entidad.HasIndex(e => e.FechaUtc);
    }
}
