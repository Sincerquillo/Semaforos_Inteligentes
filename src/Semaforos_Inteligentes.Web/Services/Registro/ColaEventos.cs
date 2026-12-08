using System.Threading.Channels;

namespace Semaforos_Inteligentes.Web.Services.Registro;

/// <summary>
/// Cola de eventos por guardar. Quien recibe los mensajes del controlador agrega
/// eventos sin esperar a la base de datos, y el EscritorEventos los guarda por lotes.
/// Si la base no responde y la cola se llena, se descartan los más viejos.
/// </summary>
public sealed class ColaEventos
{
    public const int Capacidad = 10_000;

    private readonly Channel<RegistroEvento> _canal = Channel.CreateBounded<RegistroEvento>(
        new BoundedChannelOptions(Capacidad)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
        });

    public void Agregar(RegistroEvento evento) => _canal.Writer.TryWrite(evento);

    public ChannelReader<RegistroEvento> Lector => _canal.Reader;
}
