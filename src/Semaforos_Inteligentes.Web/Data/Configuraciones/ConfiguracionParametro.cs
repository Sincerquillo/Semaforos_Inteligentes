using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Semaforos_Inteligentes.Web.Entities;

namespace Semaforos_Inteligentes.Web.Data.Configuraciones;

public class ConfiguracionParametro : IEntityTypeConfiguration<Parametro>
{
    public void Configure(EntityTypeBuilder<Parametro> entidad)
    {
        entidad.ToTable(tabla =>
            tabla.HasCheckConstraint("CK_Parametros_Valor", Restricciones.NoVacio("Valor")));

        entidad.HasKey(p => p.Clave);
        entidad.Property(p => p.Clave).HasMaxLength(20);
        entidad.Property(p => p.Valor).HasMaxLength(50);
        entidad.Property(p => p.Descripcion).HasMaxLength(200);

        entidad.HasData(DatosDeReferencia());
    }

    /// <summary>
    /// Valores por defecto: los mismos del firmware (sección 5.4 de la especificación),
    /// el orden de desempate N → S → E → O y los de la coordinación A–B que confirmó el
    /// equipo el 2026-12-05 (Fase 6).
    /// </summary>
    public static object[] DatosDeReferencia() => new object[]
    {
        new { Clave = "VMIN", Valor = "6000", Descripcion = "Verde mínimo, en milisegundos" },
        new { Clave = "VMAX", Valor = "20000", Descripcion = "Verde máximo, en milisegundos" },
        new { Clave = "EXT", Valor = "2000", Descripcion = "Fin del verde tras este tiempo sin detección, en milisegundos" },
        new { Clave = "AMA", Valor = "3000", Descripcion = "Amarillo, en milisegundos (nunca menos de 2000)" },
        new { Clave = "DES", Valor = "1000", Descripcion = "Despeje con todo en rojo, en milisegundos" },
        new { Clave = "MAN", Valor = "8000", Descripcion = "Duración del turno manual, en milisegundos" },
        new { Clave = "EMG", Valor = "10000", Descripcion = "Duración del verde de emergencia, en milisegundos" },
        new { Clave = "DESEMPATE", Valor = "NSEO", Descripcion = "Orden de desempate de los accesos" },
        new { Clave = "CORACT", Valor = "4000", Descripcion = "Corredor: tiempo con los 6 sensores de un sentido llenos para activarlo, en milisegundos" },
        new { Clave = "CORMAX", Valor = "35000", Descripcion = "Corredor: duración máxima si esperan vehículos en Norte o Sur, en milisegundos (PC-02)" },
        new { Clave = "SATUR", Valor = "3000", Descripcion = "Tiempo con los 3 sensores activos para considerar llena una vía, en milisegundos (PC-05)" },
        new { Clave = "RETMAX", Valor = "20000", Descripcion = "Retención máxima de un acceso por vía receptora llena, en milisegundos (PC-05)" },
    };
}
