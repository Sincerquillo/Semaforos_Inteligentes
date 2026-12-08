using Semaforos_Inteligentes.Web.Services.Arduino.Protocolo;

namespace Semaforos_Inteligentes.Web.Services.Arduino;

/// <summary>
/// Controlador de una intersección al que el servidor le envía comandos del protocolo:
/// el ServicioArduino para A (Arduino o emulador) y el SimuladorInterseccionB para B.
/// Así el turno manual y la coordinación tratan igual a las dos intersecciones
/// (sección 6.2: "si la orden es para B, va al simulador en lugar del puerto serial").
/// </summary>
public interface IControladorInterseccion
{
    /// <summary>"A" o "B".</summary>
    string Interseccion { get; }

    /// <summary>Envía el comando y espera la respuesta. Sin conexión, no lo envía y devuelve SinConexion.</summary>
    Task<ResultadoComando> EnviarAsync(ComandoControlador comando, CancellationToken cancelacion);
}
