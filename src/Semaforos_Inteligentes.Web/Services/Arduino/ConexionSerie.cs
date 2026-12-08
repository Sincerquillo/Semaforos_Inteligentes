using System.IO.Ports;
using System.Text;
using Semaforos_Inteligentes.Web.Entities;

namespace Semaforos_Inteligentes.Web.Services.Arduino;

/// <summary>
/// Conexión con el Arduino por el puerto USB (COM). Solo la abre el ServicioArduino:
/// un programa a la vez puede usar el puerto, así que el Monitor Serie del Arduino IDE
/// debe estar cerrado y, para subir firmware, hay que detener la aplicación.
/// </summary>
public sealed class ConexionSerie : IConexionControlador
{
    private readonly string _puerto;
    private readonly int _baudios;
    private SerialPort? _serie;

    public ConexionSerie(string puerto, int baudios)
    {
        _puerto = puerto;
        _baudios = baudios;
    }

    public OrigenDatos Origen => OrigenDatos.Real;

    public string Descripcion => $"{_puerto} a {_baudios} baudios";

    public async Task AbrirAsync(CancellationToken cancelacion)
    {
        cancelacion.ThrowIfCancellationRequested();

        var serie = new SerialPort(_puerto, _baudios)
        {
            NewLine = "\n",
            Encoding = Encoding.ASCII,
            DtrEnable = true,
            RtsEnable = false,
            ReadTimeout = 5000,
            WriteTimeout = 2000,
            Handshake = Handshake.None
        };

        serie.Open();
        _serie = serie;

        // Pequeña pausa tras abrir para dar margen al reinicio del Mega con CH340
        // sin bloquear el hilo principal.
        await Task.Delay(500, cancelacion);
    }

    public async Task<string> LeerLineaAsync(CancellationToken cancelacion)
    {
        var serie = _serie ?? throw new InvalidOperationException("El puerto no está abierto.");

        while (!cancelacion.IsCancellationRequested)
        {
            // Si no llegó una línea completa en ReadTimeout (lo normal mientras el Mega
            // se reinicia y hace la prueba de luces), se vuelve a intentar mientras no
            // haya cancelación ni caída del puerto.
            //
            // El TimeoutException se atrapa DENTRO de la tarea. Si saliera de la lambda
            // hacia Task.Run, el depurador de Visual Studio ("Solo mi código") lo
            // mostraría como "no controlada por el usuario" y se detendría, aunque el
            // código lo maneja. Mientras el depurador está detenido corre el tiempo real,
            // y el ServicioArduino puede creer que el Arduino dejó de hablar (10 s) y
            // reconectar, lo que vuelve a reiniciar la placa.
            // Cualquier otra excepción (puerto cerrado, USB desconectado) sigue saliendo,
            // para que el servicio marque "Sin conexión" y reconecte.
            string? linea = await Task.Run<string?>(() =>
            {
                try
                {
                    return serie.ReadLine();
                }
                catch (TimeoutException)
                {
                    return null;
                }
            }, cancelacion);

            if (linea is not null)
            {
                return linea.TrimEnd('\r');
            }
        }

        throw new OperationCanceledException(cancelacion);
    }

    public async Task EscribirLineaAsync(string linea, CancellationToken cancelacion)
    {
        var serie = _serie ?? throw new InvalidOperationException("El puerto no está abierto.");
        cancelacion.ThrowIfCancellationRequested();

        await Task.Run(() => serie.WriteLine(linea), cancelacion);
    }

    public ValueTask DisposeAsync()
    {
        var serie = _serie;
        _serie = null;

        if (serie is not null)
        {
            try
            {
                if (serie.IsOpen)
                {
                    serie.DiscardInBuffer();
                    serie.DiscardOutBuffer();
                    serie.Close();
                }
            }
            catch (Exception)
            {
                // Si el USB se desconectó o el driver CH340 ya cerró el handle, ignoramos.
            }
            finally
            {
                serie.Dispose();
            }
        }

        return ValueTask.CompletedTask;
    }
}