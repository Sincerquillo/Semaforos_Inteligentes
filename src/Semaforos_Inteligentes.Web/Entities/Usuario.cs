namespace Semaforos_Inteligentes.Web.Entities;

/// <summary>Cuenta de usuario. Tabla Usuarios.</summary>
public class Usuario
{
    public int Id { get; set; }

    /// <summary>Nombre para iniciar sesión. Único.</summary>
    public string NombreUsuario { get; set; } = "";

    /// <summary>
    /// Hash de la contraseña, generado con PasswordHasher de ASP.NET Core.
    /// La contraseña nunca se guarda.
    /// </summary>
    public string HashContrasena { get; set; } = "";

    public PerfilUsuario Perfil { get; set; }

    /// <summary>false = cuenta deshabilitada: no puede iniciar sesión.</summary>
    public bool Habilitado { get; set; } = true;
}
