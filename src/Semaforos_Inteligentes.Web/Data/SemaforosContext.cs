using Microsoft.EntityFrameworkCore;
using Semaforos_Inteligentes.Web.Entities;

namespace Semaforos_Inteligentes.Web.Data;

/// <summary>
/// Contexto de Entity Framework Core: une las entidades con las tablas de SQL Server.
/// Las reglas de cada tabla (largos, índices, restricciones y datos de referencia)
/// están en la carpeta Data/Configuraciones.
/// </summary>
public class SemaforosContext : DbContext
{
    public SemaforosContext(DbContextOptions<SemaforosContext> opciones)
        : base(opciones)
    {
    }

    // Cuentas
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<EventoSesion> EventosSesion => Set<EventoSesion>();

    // Datos de referencia
    public DbSet<Interseccion> Intersecciones => Set<Interseccion>();
    public DbSet<Acceso> Accesos => Set<Acceso>();
    public DbSet<Sensor> Sensores => Set<Sensor>();

    // Eventos de los controladores
    public DbSet<CambioSemaforo> CambiosSemaforo => Set<CambioSemaforo>();
    public DbSet<EventoSensor> EventosSensor => Set<EventoSensor>();
    public DbSet<EventoFase> EventosFase => Set<EventoFase>();
    public DbSet<EventoCoordinacion> EventosCoordinacion => Set<EventoCoordinacion>();

    // Acciones de los usuarios
    public DbSet<AccionManual> AccionesManuales => Set<AccionManual>();
    public DbSet<SolicitudEmergencia> SolicitudesEmergencia => Set<SolicitudEmergencia>();

    // Configuración
    public DbSet<Parametro> Parametros => Set<Parametro>();
    public DbSet<CambioConfiguracion> CambiosConfiguracion => Set<CambioConfiguracion>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configuracion)
    {
        // Las enumeraciones se guardan como texto ("Rojo", "Verde"...), que se lee mejor en SQL.
        configuracion.Properties<Enum>().HaveConversion<string>().HaveMaxLength(30);

        // Fechas con precisión de milisegundos: datetime2(3). Siempre se guardan en UTC.
        configuracion.Properties<DateTime>().HavePrecision(3);
    }

    protected override void OnModelCreating(ModelBuilder modelo)
    {
        modelo.ApplyConfigurationsFromAssembly(typeof(SemaforosContext).Assembly);

        // Ningún borrado se propaga en cascada: los datos de referencia y el historial
        // no se borran solos, y SQL Server no admite varias rutas de cascada. Por
        // ejemplo, una cuenta con historial no se puede eliminar; se deshabilita.
        foreach (var relacion in modelo.Model.GetEntityTypes().SelectMany(entidad => entidad.GetForeignKeys()))
        {
            relacion.DeleteBehavior = DeleteBehavior.Restrict;
        }
    }
}
