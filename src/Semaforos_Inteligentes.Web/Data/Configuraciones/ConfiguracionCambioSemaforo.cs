using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Semaforos_Inteligentes.Web.Entities;

namespace Semaforos_Inteligentes.Web.Data.Configuraciones;

public class ConfiguracionCambioSemaforo : IEntityTypeConfiguration<CambioSemaforo>
{
    public void Configure(EntityTypeBuilder<CambioSemaforo> entidad)
    {
        entidad.ToTable(tabla =>
        {
            tabla.HasCheckConstraint("CK_CambiosSemaforo_ColorAnterior", Restricciones.SoloValoresDe<ColorSemaforo>("ColorAnterior"));
            tabla.HasCheckConstraint("CK_CambiosSemaforo_ColorNuevo", Restricciones.SoloValoresDe<ColorSemaforo>("ColorNuevo"));
            tabla.HasCheckConstraint("CK_CambiosSemaforo_ColorDistinto", "[ColorAnterior] <> [ColorNuevo]");
            tabla.HasCheckConstraint("CK_CambiosSemaforo_Origen", Restricciones.SoloValoresDe<OrigenDatos>("Origen"));
        });

        entidad.HasIndex(c => c.FechaUtc);
    }
}
