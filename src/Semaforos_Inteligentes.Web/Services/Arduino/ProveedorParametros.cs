using Microsoft.EntityFrameworkCore;
using Semaforos_Inteligentes.Web.Data;
using Semaforos_Inteligentes.Web.Services.Arduino.Protocolo;

namespace Semaforos_Inteligentes.Web.Services.Arduino;

/// <summary>Lee los parámetros guardados en la tabla Parametros.</summary>
public interface IProveedorParametros
{
    /// <summary>Los tiempos guardados en milisegundos, o null si no se pudieron leer (PC-15).</summary>
    Task<IReadOnlyDictionary<ParametroTiempo, int>?> ObtenerTiemposAsync(CancellationToken cancelacion);

    /// <summary>
    /// Los valores de esas claves (por ejemplo, "DESEMPATE" o "CORMAX"), o null si no se
    /// pudieron leer. Una clave que no está en la tabla no aparece en el resultado.
    /// </summary>
    Task<IReadOnlyDictionary<string, string>?> ObtenerValoresAsync(IReadOnlyCollection<string> claves, CancellationToken cancelacion);
}

/// <summary>Lee los tiempos de la tabla Parametros (claves VMIN, VMAX, EXT, AMA, DES, MAN y EMG) y otros valores.</summary>
public sealed class ProveedorParametrosEf : IProveedorParametros
{
    private static readonly TimeSpan TiempoMaximo = TimeSpan.FromSeconds(5);

    private readonly IServiceScopeFactory _ambitos;
    private readonly ILogger<ProveedorParametrosEf> _registro;

    public ProveedorParametrosEf(IServiceScopeFactory ambitos, ILogger<ProveedorParametrosEf> registro)
    {
        _ambitos = ambitos;
        _registro = registro;
    }

    public async Task<IReadOnlyDictionary<ParametroTiempo, int>?> ObtenerTiemposAsync(CancellationToken cancelacion)
    {
        var filas = await ObtenerValoresAsync(Enum.GetNames<ParametroTiempo>(), cancelacion);
        if (filas is null)
        {
            return null;
        }

        var tiempos = new Dictionary<ParametroTiempo, int>();
        foreach (var (clave, texto) in filas)
        {
            if (int.TryParse(texto, out int valor))
            {
                tiempos[Enum.Parse<ParametroTiempo>(clave)] = valor;
            }
            else
            {
                _registro.LogWarning("El parámetro {Clave} tiene un valor que no es un número: {Valor}", clave, texto);
            }
        }
        return tiempos;
    }

    public async Task<IReadOnlyDictionary<string, string>?> ObtenerValoresAsync(IReadOnlyCollection<string> claves,
        CancellationToken cancelacion)
    {
        using var limite = CancellationTokenSource.CreateLinkedTokenSource(cancelacion);
        limite.CancelAfter(TiempoMaximo);
        try
        {
            using var ambito = _ambitos.CreateScope();
            var contexto = ambito.ServiceProvider.GetRequiredService<SemaforosContext>();
            var lista = claves.ToList();
            return await contexto.Parametros.AsNoTracking()
                .Where(p => lista.Contains(p.Clave))
                .ToDictionaryAsync(p => p.Clave, p => p.Valor, limite.Token);
        }
        catch (Exception ex) when (!cancelacion.IsCancellationRequested)
        {
            _registro.LogWarning("No se pudieron leer los parámetros guardados: {Motivo}", ex.Message);
            return null;
        }
    }
}
