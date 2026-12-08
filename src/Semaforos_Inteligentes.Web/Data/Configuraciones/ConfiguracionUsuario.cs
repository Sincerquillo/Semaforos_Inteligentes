using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Semaforos_Inteligentes.Web.Entities;

namespace Semaforos_Inteligentes.Web.Data.Configuraciones;

public class ConfiguracionUsuario : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> entidad)
    {
        entidad.ToTable(tabla =>
        {
            tabla.HasCheckConstraint("CK_Usuarios_Perfil", Restricciones.SoloValoresDe<PerfilUsuario>("Perfil"));
            tabla.HasCheckConstraint("CK_Usuarios_NombreUsuario", Restricciones.NoVacio("NombreUsuario"));
        });

        entidad.Property(u => u.NombreUsuario).HasMaxLength(50);
        entidad.HasIndex(u => u.NombreUsuario).IsUnique();

        entidad.Property(u => u.HashContrasena).HasMaxLength(200);

        // No hay usuarios en los datos de referencia: el primer administrador se
        // crea aparte, sin poner contraseñas en el repositorio (PC-12).
    }
}
