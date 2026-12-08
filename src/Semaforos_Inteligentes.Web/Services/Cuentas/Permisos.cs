using Microsoft.AspNetCore.Authorization;
using Semaforos_Inteligentes.Web.Entities;

namespace Semaforos_Inteligentes.Web.Services.Cuentas;

/// <summary>Un permiso y los perfiles que lo tienen.</summary>
public sealed record DefinicionPermiso(string Nombre, string Descripcion, IReadOnlyList<PerfilUsuario> Perfiles);

/// <summary>
/// Única tabla de permisos por perfil (sección 8.1 de la especificación). De aquí salen
/// las políticas que el servidor comprueba en cada acción y la tabla que se muestra en
/// Administración. Ocultar un botón no basta: cada acción exige su política.
/// </summary>
public static class Permisos
{
    public const string VerMapa = nameof(VerMapa);
    public const string VerEmergencias = nameof(VerEmergencias);
    public const string VerRendimiento = nameof(VerRendimiento);
    public const string VerHistorial = nameof(VerHistorial);
    public const string Administrar = nameof(Administrar);
    public const string PedirTurnoManual = nameof(PedirTurnoManual);
    public const string CrearEmergencia = nameof(CrearEmergencia);
    public const string RechazarEmergencia = nameof(RechazarEmergencia);
    public const string CancelarEmergencia = nameof(CancelarEmergencia);
    public const string ControlarSimulacion = nameof(ControlarSimulacion);

    private const PerfilUsuario Administrador = PerfilUsuario.Administrador;
    private const PerfilUsuario Operador = PerfilUsuario.Operador;
    private const PerfilUsuario Visualizador = PerfilUsuario.Visualizador;
    private const PerfilUsuario Solicitante = PerfilUsuario.SolicitanteEmergencia;

    public static readonly IReadOnlyList<DefinicionPermiso> Todos =
    [
        new(VerMapa, "Ver el mapa en vivo", [Administrador, Operador, Visualizador, Solicitante]),
        new(VerEmergencias, "Ver la pantalla de emergencias", [Administrador, Operador, Solicitante]),
        new(VerRendimiento, "Ver el rendimiento", [Administrador, Operador, Visualizador]),
        new(VerHistorial, "Ver el historial", [Administrador, Operador, Visualizador]),
        new(Administrar, "Administrar cuentas, perfiles y parámetros", [Administrador]),
        new(PedirTurnoManual, "Pedir turnos manuales (en A y en B)", [Administrador, Operador]),
        new(CrearEmergencia, "Crear solicitudes de emergencia", [Administrador, Solicitante]),
        new(RechazarEmergencia, "Rechazar solicitudes de emergencia pendientes (PC-04)", [Administrador, Operador]),
        // 7B-3: el solicitante cancela solo las suyas; el servicio lo comprueba en cada solicitud.
        new(CancelarEmergencia, "Cancelar solicitudes de emergencia (el solicitante, las suyas; el administrador, todas)", [Administrador, Solicitante]),
        new(ControlarSimulacion, "Cambiar el escenario y la intensidad del tráfico simulado de B (PC-07)", [Administrador, Operador]),
    ];

    /// <summary>Registra una política de autorización por permiso: exige uno de sus perfiles.</summary>
    public static void Registrar(AuthorizationOptions opciones)
    {
        foreach (var permiso in Todos)
        {
            opciones.AddPolicy(permiso.Nombre, politica =>
                politica.RequireRole(permiso.Perfiles.Select(perfil => perfil.ToString())));
        }
    }

    /// <summary>Nombre del perfil para mostrar.</summary>
    public static string NombrePerfil(PerfilUsuario perfil) => perfil switch
    {
        PerfilUsuario.Administrador => "Administrador",
        PerfilUsuario.Operador => "Operador",
        PerfilUsuario.Visualizador => "Visualizador",
        PerfilUsuario.SolicitanteEmergencia => "Solicitante de emergencia",
        _ => perfil.ToString(),
    };
}
