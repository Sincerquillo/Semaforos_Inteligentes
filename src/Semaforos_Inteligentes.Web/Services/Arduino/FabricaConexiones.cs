using Semaforos_Inteligentes.Web.Services.Simulacion;

namespace Semaforos_Inteligentes.Web.Services.Arduino;

/// <summary>Elige entre el emulador y el puerto USB según la configuración.</summary>
public sealed class FabricaConexiones : IFabricaConexiones
{
    private readonly ControlTrafico? _trafico;

    /// <param name="trafico">Escenarios de tráfico que se aplican al emulador (Fase 6).</param>
    public FabricaConexiones(ControlTrafico? trafico = null)
    {
        _trafico = trafico;
    }

    public IConexionControlador? Crear(OpcionesArduino opciones, out string motivo)
    {
        if (opciones.UsarEmulador)
        {
            motivo = "";
            return new ConexionEmulada(opciones.EmuladorLlegadasPorMinuto, control: _trafico);
        }
        if (string.IsNullOrWhiteSpace(opciones.Puerto))
        {
            motivo = "No hay puerto configurado. Pongan el puerto COM del Arduino en los user secrets (Arduino:Puerto).";
            return null;
        }
        motivo = "";
        return new ConexionSerie(opciones.Puerto.Trim(), opciones.Baudios);
    }
}
