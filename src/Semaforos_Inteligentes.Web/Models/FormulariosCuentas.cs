using System.ComponentModel.DataAnnotations;
using Semaforos_Inteligentes.Web.Entities;
using Semaforos_Inteligentes.Web.Services.Cuentas;

namespace Semaforos_Inteligentes.Web.Models;

public class IniciarSesionFormulario
{
    [Required(ErrorMessage = "Escriba su nombre de usuario.")]
    [Display(Name = "Usuario")]
    public string NombreUsuario { get; set; } = "";

    [Required(ErrorMessage = "Escriba su contraseña.")]
    [DataType(DataType.Password)]
    [Display(Name = "Contraseña")]
    public string Contrasena { get; set; } = "";

    /// <summary>Página a la que se vuelve después de entrar (solo si es de este sitio).</summary>
    public string? ReturnUrl { get; set; }
}

public class CrearCuentaFormulario
{
    [Required(ErrorMessage = "Escriba el nombre de usuario.")]
    [Display(Name = "Usuario")]
    public string NombreUsuario { get; set; } = "";

    [Display(Name = "Perfil")]
    public PerfilUsuario Perfil { get; set; } = PerfilUsuario.Visualizador;

    [Required(ErrorMessage = "Escriba la contraseña.")]
    [StringLength(ServicioCuentas.LargoMaximoContrasena, MinimumLength = ServicioCuentas.LargoMinimoContrasena,
        ErrorMessage = "La contraseña debe tener entre {2} y {1} caracteres.")]
    [DataType(DataType.Password)]
    [Display(Name = "Contraseña")]
    public string Contrasena { get; set; } = "";

    [Compare(nameof(Contrasena), ErrorMessage = "Las contraseñas no coinciden.")]
    [DataType(DataType.Password)]
    [Display(Name = "Repetir la contraseña")]
    public string ConfirmarContrasena { get; set; } = "";

    [Display(Name = "Cuenta habilitada")]
    public bool Habilitado { get; set; } = true;
}

public class EditarCuentaFormulario
{
    public int Id { get; set; }

    /// <summary>Solo para mostrar: el nombre de usuario no se cambia.</summary>
    public string NombreUsuario { get; set; } = "";

    [Display(Name = "Perfil")]
    public PerfilUsuario Perfil { get; set; }

    [Display(Name = "Cuenta habilitada")]
    public bool Habilitado { get; set; }

    [StringLength(ServicioCuentas.LargoMaximoContrasena, MinimumLength = ServicioCuentas.LargoMinimoContrasena,
        ErrorMessage = "La contraseña debe tener entre {2} y {1} caracteres.")]
    [DataType(DataType.Password)]
    [Display(Name = "Nueva contraseña (déjela vacía para no cambiarla)")]
    public string? NuevaContrasena { get; set; }

    [Compare(nameof(NuevaContrasena), ErrorMessage = "Las contraseñas no coinciden.")]
    [DataType(DataType.Password)]
    [Display(Name = "Repetir la nueva contraseña")]
    public string? ConfirmarContrasena { get; set; }

    /// <summary>true si el administrador está editando su propia cuenta.</summary>
    public bool EsPropia { get; set; }
}

public class TurnoManualFormulario
{
    /// <summary>"A" (Arduino o emulador) o "B" (simulada, desde la Fase 6).</summary>
    [Required(ErrorMessage = "Elijan la intersección.")]
    [Display(Name = "Intersección")]
    public string Interseccion { get; set; } = "A";

    [Required(ErrorMessage = "Elijan el acceso.")]
    [Display(Name = "Acceso")]
    public Orientacion Acceso { get; set; } = Orientacion.Norte;

    [Required(ErrorMessage = "Escriba el motivo del turno manual.")]
    [StringLength(200, MinimumLength = 3, ErrorMessage = "El motivo debe tener entre {2} y {1} caracteres.")]
    [Display(Name = "Motivo")]
    public string Motivo { get; set; } = "";
}

/// <summary>
/// Escenario e intensidad del tráfico simulado (Fase 6, PC-07). Los campos llegan como
/// texto y los valida el controlador, para responder en español aunque alguien envíe un
/// valor inventado con una petición directa.
/// </summary>
public class TraficoFormulario
{
    /// <summary>"B"; con el emulador activo, también "A" o "AB" (las dos).</summary>
    [Required(ErrorMessage = "Elijan la intersección.")]
    [Display(Name = "Intersección")]
    public string Interseccion { get; set; } = "B";

    /// <summary>Nombre del escenario, por ejemplo "CongestionEsteOeste".</summary>
    [Required(ErrorMessage = "Elijan el escenario.")]
    [Display(Name = "Escenario")]
    public string Escenario { get; set; } = nameof(Services.Simulacion.EscenarioTrafico.Normal);

    /// <summary>Vehículos por minuto en cada acceso: 2, 4, 8 o 15.</summary>
    [Required(ErrorMessage = "Elijan la intensidad.")]
    [Display(Name = "Intensidad")]
    public string LlegadasPorMinuto { get; set; } = "4";
}
