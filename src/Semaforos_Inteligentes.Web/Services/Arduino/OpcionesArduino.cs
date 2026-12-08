namespace Semaforos_Inteligentes.Web.Services.Arduino;

/// <summary>
/// Configuración de la conexión con el Arduino. Se lee de la sección "Arduino"
/// de appsettings.json y de los user secrets de cada computadora.
/// </summary>
public class OpcionesArduino
{
    /// <summary>Nombre de la sección en appsettings.json.</summary>
    public const string Seccion = "Arduino";

    /// <summary>
    /// Puerto COM del Arduino, por ejemplo "COM4". Vacío = sin configurar.
    /// Como cambia de una computadora a otra, cada una lo pone en sus user secrets (PC-19).
    /// </summary>
    public string Puerto { get; set; } = "";

    /// <summary>Velocidad del puerto serie. Debe coincidir con la del firmware (115200).</summary>
    public int Baudios { get; set; } = 115200;

    /// <summary>
    /// true = usar el emulador de la intersección A en lugar del Arduino (PC-16). Es una
    /// herramienta de desarrollo y demostración: mientras está activo, la página lo avisa
    /// y los datos se guardan como "Emulado".
    /// </summary>
    public bool UsarEmulador { get; set; } = false;

    /// <summary>Vehículos que llegan, en promedio, a cada acceso por minuto en el emulador.</summary>
    public double EmuladorLlegadasPorMinuto { get; set; } = 4;

    /// <summary>Espera antes de volver a intentar la conexión, en milisegundos.</summary>
    public int IntervaloReconexionMs { get; set; } = 3000;

    /// <summary>Tiempo máximo de espera de la respuesta a un comando, en milisegundos.</summary>
    public int EsperaRespuestaMs { get; set; } = 2000;

    /// <summary>
    /// Si el controlador no envía nada durante este tiempo (en milisegundos), se da la
    /// conexión por perdida y se vuelve a conectar. Incluye el reinicio de la placa al
    /// abrir el puerto (prueba de luces), que dura unos 6 segundos.
    /// </summary>
    public int SilencioMaximoMs { get; set; } = 10000;
}
