namespace Semaforos_Inteligentes.Web.Services.Registro;

/// <summary>
/// Servicio en segundo plano que saca los eventos de la cola y los guarda en la base
/// por lotes (hasta 200 eventos o 1 segundo). Si la base falla, reintenta el lote 3
/// veces y, si sigue fallando, lo descarta y lo anota en el registro de la aplicación:
/// la aplicación sigue funcionando aunque la base no esté disponible.
/// </summary>
public sealed class EscritorEventos : BackgroundService
{
    public const int TamanoLote = 200;
    public const int Intentos = 3;

    private readonly ColaEventos _cola;
    private readonly IAlmacenEventos _almacen;
    private readonly ILogger<EscritorEventos> _registro;
    private readonly TimeSpan _esperaLote;
    private readonly TimeSpan _esperaReintento;

    public EscritorEventos(ColaEventos cola, IAlmacenEventos almacen, ILogger<EscritorEventos> registro)
        : this(cola, almacen, registro, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2))
    {
    }

    /// <summary>Permite usar esperas más cortas en las pruebas.</summary>
    public EscritorEventos(ColaEventos cola, IAlmacenEventos almacen, ILogger<EscritorEventos> registro,
        TimeSpan esperaLote, TimeSpan esperaReintento)
    {
        _cola = cola;
        _almacen = almacen;
        _registro = registro;
        _esperaLote = esperaLote;
        _esperaReintento = esperaReintento;
    }

    /// <summary>Lotes descartados porque la base no respondió (para mostrar y para las pruebas).</summary>
    public long LotesDescartados { get; private set; }

    protected override async Task ExecuteAsync(CancellationToken detener)
    {
        var lote = new List<RegistroEvento>(TamanoLote);
        while (await _cola.Lector.WaitToReadAsync(detener))
        {
            // Junta eventos durante un momento para guardarlos de una sola vez.
            await Task.Delay(_esperaLote, detener);
            while (lote.Count < TamanoLote && _cola.Lector.TryRead(out var evento))
            {
                lote.Add(evento);
            }
            await GuardarLoteAsync(lote, detener);
            lote.Clear();
        }
    }

    private async Task GuardarLoteAsync(IReadOnlyList<RegistroEvento> lote, CancellationToken detener)
    {
        for (int intento = 1; intento <= Intentos; intento++)
        {
            try
            {
                await _almacen.GuardarAsync(lote, detener);
                return;
            }
            catch (Exception ex) when (!detener.IsCancellationRequested)
            {
                if (intento == Intentos)
                {
                    LotesDescartados++;
                    _registro.LogError("No se pudieron guardar {Cantidad} eventos en la base de datos; se descartan. Motivo: {Motivo}",
                        lote.Count, ex.Message);
                    return;
                }
                _registro.LogWarning("No se pudieron guardar los eventos (intento {Intento} de {Intentos}): {Motivo}",
                    intento, Intentos, ex.Message);
                await Task.Delay(_esperaReintento, detener);
            }
        }
    }
}
