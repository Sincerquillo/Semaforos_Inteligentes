using Semaforos_Inteligentes.Web.Entities;

namespace Semaforos_Inteligentes.Web.Services.Arduino;

/// <summary>
/// Canal de texto con un controlador: se escriben comandos y se leen mensajes, una
/// línea a la vez. Hay dos implementaciones: el puerto USB real (ConexionSerie) y el
/// emulador de la intersección A (ConexionEmulada).
/// </summary>
public interface IConexionControlador : IAsyncDisposable
{
    /// <summary>Real (Arduino) o Emulado.</summary>
    OrigenDatos Origen { get; }

    /// <summary>Para mostrar: por ejemplo, "COM4 a 115200 baudios" o "Emulador de la intersección A".</summary>
    string Descripcion { get; }

    Task AbrirAsync(CancellationToken cancelacion);

    /// <summary>Lee la siguiente línea, sin el salto de línea. Lanza IOException si la conexión se cerró.</summary>
    Task<string> LeerLineaAsync(CancellationToken cancelacion);

    /// <summary>Escribe una línea (se le agrega el salto de línea).</summary>
    Task EscribirLineaAsync(string linea, CancellationToken cancelacion);
}

/// <summary>Crea la conexión que corresponde a la configuración.</summary>
public interface IFabricaConexiones
{
    /// <summary>
    /// Devuelve la conexión, o null si con esta configuración no se puede crear ninguna
    /// (por ejemplo, el puerto está vacío). En ese caso, <paramref name="motivo"/> explica por qué.
    /// </summary>
    IConexionControlador? Crear(OpcionesArduino opciones, out string motivo);
}
