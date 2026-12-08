using Semaforos_Inteligentes.Web.Data;
using Semaforos_Inteligentes.Web.Entities;

namespace Semaforos_Inteligentes.Web.Services.Simulacion;

/// <summary>
/// Cambio del escenario y la intensidad del tráfico simulado (PC-07: administrador y
/// operador; el permiso lo comprueba el controlador web). Primero lo registra en
/// CambiosConfiguracion con el usuario responsable y después lo aplica: si no se puede
/// registrar, no se aplica.
/// </summary>
public sealed class ServicioTrafico
{
    private readonly SemaforosContext _bd;
    private readonly ControlTrafico _control;
    private readonly TimeProvider _reloj;

    public ServicioTrafico(SemaforosContext bd, ControlTrafico control, TimeProvider reloj)
    {
        _bd = bd;
        _control = control;
        _reloj = reloj;
    }

    /// <param name="intersecciones">"B" y, solo con el emulador activo, "A".</param>
    public async Task CambiarAsync(int usuarioId, IReadOnlyList<string> intersecciones, ConfiguracionTrafico nueva,
        CancellationToken cancelacion)
    {
        var ahora = _reloj.GetUtcNow().UtcDateTime;
        foreach (var interseccion in intersecciones)
        {
            _bd.CambiosConfiguracion.Add(new CambioConfiguracion
            {
                Categoria = CategoriaCambio.Simulacion,
                Elemento = $"Tráfico simulado de {interseccion}",
                ValorAnterior = Texto(_control.Obtener(interseccion).Configuracion),
                ValorNuevo = Texto(nueva),
                Detalle = interseccion == "A"
                    ? "Escenario del emulador de la intersección A"
                    : "Escenario de la intersección B (PC-07)",
                UsuarioId = usuarioId,
                FechaUtc = ahora,
            });
        }
        await _bd.SaveChangesAsync(cancelacion);

        foreach (var interseccion in intersecciones)
        {
            _control.Cambiar(interseccion, nueva);
        }
    }

    /// <summary>Por ejemplo, «Congestión Este–Oeste, intensidad media (4 vehículos por minuto)».</summary>
    public static string Texto(ConfiguracionTrafico configuracion) =>
        $"{EscenariosTrafico.Nombre(configuracion.Escenario)}, intensidad {EscenariosTrafico.NombreIntensidad(configuracion.LlegadasPorMinuto)}";
}
