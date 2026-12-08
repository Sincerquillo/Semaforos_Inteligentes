using System.Collections.Concurrent;
using System.Threading.Channels;
using Microsoft.Extensions.Options;
using Semaforos_Inteligentes.Web.Entities;
using Semaforos_Inteligentes.Web.Services.Arduino;
using Semaforos_Inteligentes.Web.Services.Arduino.Protocolo;
using Semaforos_Inteligentes.Web.Services.Registro;

namespace Semaforos_Inteligentes.Tests;

// Piezas falsas y ayudas para las pruebas.

/// <summary>Opciones fijas (sin archivos de configuración).</summary>
public sealed class MonitorOpciones<T>(T valor) : IOptionsMonitor<T>
{
    public T CurrentValue { get; set; } = valor;
    public T Get(string? name) => CurrentValue;
    public IDisposable? OnChange(Action<T, string?> listener) => null;
}

/// <summary>Reloj que solo avanza cuando la prueba lo pide.</summary>
public sealed class RelojFalso : TimeProvider
{
    public DateTimeOffset Ahora { get; set; } = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);
    public override DateTimeOffset GetUtcNow() => Ahora;
    public void Avanzar(TimeSpan tiempo) => Ahora += tiempo;
}

/// <summary>Guarda los eventos en memoria en lugar de la base de datos.</summary>
public sealed class AlmacenEventosFalso : IAlmacenEventos
{
    public ConcurrentQueue<RegistroEvento> Guardados { get; } = new();
    public bool Fallar { get; set; }
    public int Intentos;

    public Task GuardarAsync(IReadOnlyList<RegistroEvento> eventos, CancellationToken cancelacion)
    {
        Interlocked.Increment(ref Intentos);
        if (Fallar)
        {
            throw new InvalidOperationException("Base de datos no disponible (falsa).");
        }
        foreach (var evento in eventos)
        {
            Guardados.Enqueue(evento);
        }
        return Task.CompletedTask;
    }
}

/// <summary>
/// Devuelve tiempos fijos, o null para simular que la base no responde. Los demás
/// valores (DESEMPATE, CORACT...) salen de <paramref name="valores"/>; sin ellos, el
/// servidor usa sus valores por defecto.
/// </summary>
public sealed class ProveedorParametrosFalso(
    IReadOnlyDictionary<ParametroTiempo, int>? tiempos,
    IReadOnlyDictionary<string, string>? valores = null) : IProveedorParametros
{
    public Task<IReadOnlyDictionary<string, string>?> ObtenerValoresAsync(IReadOnlyCollection<string> claves,
        CancellationToken cancelacion)
    {
        if (tiempos is null)
        {
            return Task.FromResult<IReadOnlyDictionary<string, string>?>(null);
        }
        IReadOnlyDictionary<string, string> encontrados = (valores ?? new Dictionary<string, string>())
            .Where(par => claves.Contains(par.Key))
            .ToDictionary(par => par.Key, par => par.Value);
        return Task.FromResult<IReadOnlyDictionary<string, string>?>(encontrados);
    }

    public static readonly IReadOnlyDictionary<ParametroTiempo, int> PorDefecto = new Dictionary<ParametroTiempo, int>
    {
        [ParametroTiempo.VMIN] = 6000,
        [ParametroTiempo.VMAX] = 20000,
        [ParametroTiempo.EXT] = 2000,
        [ParametroTiempo.AMA] = 3000,
        [ParametroTiempo.DES] = 1000,
        [ParametroTiempo.MAN] = 8000,
        [ParametroTiempo.EMG] = 10000,
    };

    public Task<IReadOnlyDictionary<ParametroTiempo, int>?> ObtenerTiemposAsync(CancellationToken cancelacion) =>
        Task.FromResult(tiempos);
}

/// <summary>Fábrica de conexiones que devuelve lo que la prueba indique y cuenta cuántas creó.</summary>
public sealed class FabricaConexionesFalsa(Func<IConexionControlador?> crear) : IFabricaConexiones
{
    public int Creadas;

    public IConexionControlador? Crear(OpcionesArduino opciones, out string motivo)
    {
        Interlocked.Increment(ref Creadas);
        var conexion = crear();
        motivo = conexion is null ? "Sin puerto (prueba)." : "";
        return conexion;
    }
}

/// <summary>
/// Controlador "de guion": envía las líneas que la prueba le da y responde a cada
/// comando con lo que diga la función <c>responder</c> (o nada).
/// </summary>
public sealed class ConexionGuionada(Func<string, IEnumerable<string>>? responder = null) : IConexionControlador
{
    private readonly Channel<string> _lineas = Channel.CreateUnbounded<string>();

    public ConcurrentQueue<string> Escritas { get; } = new();
    public OrigenDatos Origen => OrigenDatos.Real;
    public string Descripcion => "controlador de prueba";

    public void Enviar(params string[] lineas)
    {
        foreach (var linea in lineas)
        {
            _lineas.Writer.TryWrite(linea);
        }
    }

    public void Cortar() => _lineas.Writer.TryComplete(new IOException("Cable desconectado (prueba)."));

    public Task AbrirAsync(CancellationToken cancelacion) => Task.CompletedTask;

    public async Task<string> LeerLineaAsync(CancellationToken cancelacion)
    {
        try
        {
            return await _lineas.Reader.ReadAsync(cancelacion);
        }
        catch (ChannelClosedException ex)
        {
            throw ex.InnerException as IOException ?? new IOException("Conexión cerrada.");
        }
    }

    public Task EscribirLineaAsync(string linea, CancellationToken cancelacion)
    {
        Escritas.Enqueue(linea);
        foreach (var respuesta in responder?.Invoke(linea) ?? [])
        {
            _lineas.Writer.TryWrite(respuesta);
        }
        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

public static class Esperar
{
    /// <summary>Espera (hasta el máximo) a que la condición se cumpla.</summary>
    public static async Task<bool> HastaAsync(Func<bool> condicion, TimeSpan maximo)
    {
        var limite = DateTime.UtcNow + maximo;
        while (DateTime.UtcNow < limite)
        {
            if (condicion())
            {
                return true;
            }
            await Task.Delay(20);
        }
        return condicion();
    }
}

/// <summary>
/// Líneas de ejemplo como las que envía el firmware anterior a la Fase 6B: el estado no
/// trae "corr" ni "ret", así que la aplicación trata a ese controlador como uno que todavía
/// no acepta el comando X. Las líneas del firmware 6B están en ProtocoloTests.
/// </summary>
public static class LineasFirmware
{
    public const string Inicio = "{\"tipo\":\"inicio\",\"msg\":\"Semaforo listo\"}";
    public const string EstadoReposo =
        "{\"tipo\":\"estado\",\"ms\":5800,\"fase\":\"REPOSO\",\"activo\":\"-\",\"turno\":\"NORMAL\",\"t\":0," +
        "\"luces\":\"RRRR\",\"sensores\":[\"000\",\"000\",\"000\",\"000\"],\"ocup\":[0,0,0,0],\"fila\":\"\",\"emerg\":\"-\",\"manual\":\"-\"}";
    public const string EstadoEjemplo =
        "{\"tipo\":\"estado\",\"ms\":12000,\"fase\":\"VERDE\",\"activo\":\"N\",\"turno\":\"NORMAL\",\"t\":3200," +
        "\"luces\":\"VRRR\",\"sensores\":[\"100\",\"000\",\"000\",\"000\"],\"ocup\":[1,0,0,0],\"fila\":\"SE\",\"emerg\":\"-\",\"manual\":\"-\"}";
}
