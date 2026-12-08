using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Semaforos_Inteligentes.Web.Entities;

namespace Semaforos_Inteligentes.Web.Data.Configuraciones;

public class ConfiguracionSolicitudEmergencia : IEntityTypeConfiguration<SolicitudEmergencia>
{
    public void Configure(EntityTypeBuilder<SolicitudEmergencia> entidad)
    {
        entidad.ToTable(tabla =>
        {
            tabla.HasCheckConstraint("CK_SolicitudesEmergencia_TipoVehiculo", Restricciones.SoloValoresDe<TipoVehiculoEmergencia>("TipoVehiculo"));
            tabla.HasCheckConstraint("CK_SolicitudesEmergencia_Estado", Restricciones.SoloValoresDe<EstadoSolicitudEmergencia>("Estado"));
            tabla.HasCheckConstraint("CK_SolicitudesEmergencia_Origen", Restricciones.SoloValoresDe<OrigenDatos>("Origen"));
            tabla.HasCheckConstraint("CK_SolicitudesEmergencia_Descripcion", Restricciones.NoVacio("Descripcion"));
            // Los tiempos no pueden ser anteriores a la recepción.
            tabla.HasCheckConstraint("CK_SolicitudesEmergencia_FechaVerde",
                "[FechaVerdeUtc] IS NULL OR [FechaVerdeUtc] >= [FechaRecepcionUtc]");
            tabla.HasCheckConstraint("CK_SolicitudesEmergencia_FechaCierre",
                "[FechaCierreUtc] IS NULL OR [FechaCierreUtc] >= [FechaRecepcionUtc]");
        });

        entidad.Property(s => s.Descripcion).HasMaxLength(300);
        entidad.Property(s => s.AccionEjecutada).HasMaxLength(200);
        entidad.HasIndex(s => s.FechaRecepcionUtc);

        // Dos relaciones con Usuarios: quien la solicitó y quien la cerró.
        entidad.HasOne(s => s.Solicitante).WithMany().HasForeignKey(s => s.SolicitanteId);
        entidad.HasOne(s => s.CerradaPor).WithMany().HasForeignKey(s => s.CerradaPorId);
    }
}
