namespace Semaforos_Inteligentes.Web.Services.Cuentas;

/// <summary>
/// Datos del primer administrador (PC-12). Van en los user secrets de la computadora
/// que ejecuta la aplicación, nunca en el repositorio:
/// <code>"AdminInicial": { "Usuario": "admin", "Contrasena": "..." }</code>
/// </summary>
public class OpcionesAdministradorInicial
{
    public const string Seccion = "AdminInicial";

    public string? Usuario { get; set; }
    public string? Contrasena { get; set; }
}

/// <summary>
/// Al arrancar la aplicación, si no existe ningún administrador, lo crea con los datos
/// de AdminInicial. Corre en segundo plano para no demorar el arranque; si la base de
/// datos no responde, lo anota en el registro y la aplicación sigue funcionando.
/// </summary>
public sealed class CreadorAdministradorInicial : BackgroundService
{
    private readonly IServiceScopeFactory _ambitos;
    private readonly IConfiguration _configuracion;
    private readonly ILogger<CreadorAdministradorInicial> _registro;

    public CreadorAdministradorInicial(IServiceScopeFactory ambitos, IConfiguration configuracion,
        ILogger<CreadorAdministradorInicial> registro)
    {
        _ambitos = ambitos;
        _configuracion = configuracion;
        _registro = registro;
    }

    protected override async Task ExecuteAsync(CancellationToken detener)
    {
        try
        {
            var datos = _configuracion.GetSection(OpcionesAdministradorInicial.Seccion).Get<OpcionesAdministradorInicial>()
                ?? new OpcionesAdministradorInicial();
            using var ambito = _ambitos.CreateScope();
            var cuentas = ambito.ServiceProvider.GetRequiredService<ServicioCuentas>();
            var resultado = await cuentas.CrearAdministradorInicialAsync(datos.Usuario, datos.Contrasena, detener);
            if (resultado.Exito)
            {
                _registro.LogInformation("{Mensaje}", resultado.Mensaje);   // nunca se registra la contraseña
            }
            else
            {
                _registro.LogWarning("{Mensaje} Ver docs/usuarios-y-permisos.md.", resultado.Mensaje);
            }
        }
        catch (OperationCanceledException) when (detener.IsCancellationRequested)
        {
            // La aplicación se está deteniendo.
        }
        catch (Exception ex)
        {
            _registro.LogWarning("No se pudo revisar el administrador inicial (¿la base de datos está disponible?): {Motivo}",
                ex.Message);
        }
    }
}
