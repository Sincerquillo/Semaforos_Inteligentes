using System.Text;
using System.Text.Json;

namespace Semaforos_Inteligentes.Web.Services.Arduino.Protocolo;

/// <summary>
/// Convierte un mensaje en la línea JSON que enviaría el Arduino, con el mismo
/// orden de campos y sin espacios. Lo usa el emulador para "hablar" igual que la placa.
/// </summary>
public static class EscritorMensajes
{
    /// <summary>Orden de los tiempos en el mensaje config, igual que en el firmware.</summary>
    public static readonly IReadOnlyList<string> OrdenTiempos = ["VMIN", "VMAX", "EXT", "AMA", "DES", "MAN", "EMG"];

    public static string AJson(MensajeControlador mensaje) => mensaje switch
    {
        MensajeInicio m => $"{{\"tipo\":\"inicio\",\"msg\":{Cadena(m.Texto)}}}",
        MensajeEstado m => Estado(m),
        MensajeFase m => $"{{\"tipo\":\"fase\",\"ms\":{m.Ms},\"fase\":\"{CodigosProtocolo.Nombre(m.Fase)}\"," +
                         $"\"activo\":\"{Acceso(m.Activo)}\",\"turno\":\"{CodigosProtocolo.Nombre(m.Turno)}\"" +
                         (m.Fin is { } fin ? $",\"fin\":\"{CodigosProtocolo.Nombre(fin)}\"" : "") + "}",
        MensajeLuz m => $"{{\"tipo\":\"luz\",\"ms\":{m.Ms},\"acceso\":\"{CodigosProtocolo.Letra(m.Acceso)}\"," +
                        $"\"de\":\"{CodigosProtocolo.Letra(m.De)}\",\"a\":\"{CodigosProtocolo.Letra(m.A)}\"}}",
        MensajeSensor m => $"{{\"tipo\":\"sensor\",\"ms\":{m.Ms},\"acceso\":\"{CodigosProtocolo.Letra(m.Acceso)}\"," +
                           $"\"sensor\":{m.Sensor},\"valor\":{(m.Detecta ? 1 : 0)}}}",
        MensajeRespuesta m => $"{{\"tipo\":\"resp\",\"cmd\":{Cadena(m.Comando)},\"ok\":{(m.Ok ? "true" : "false")}," +
                              $"\"msg\":{Cadena(m.Texto)}}}",
        MensajeConfiguracion m => Configuracion(m),
        _ => throw new ArgumentException("Mensaje desconocido.", nameof(mensaje)),
    };

    private static string Estado(MensajeEstado m)
    {
        var json = new StringBuilder();
        json.Append($"{{\"tipo\":\"estado\",\"ms\":{m.Ms},\"fase\":\"{CodigosProtocolo.Nombre(m.Fase)}\",");
        json.Append($"\"activo\":\"{Acceso(m.Activo)}\",\"turno\":\"{CodigosProtocolo.Nombre(m.Turno)}\",\"t\":{m.T},");
        json.Append($"\"luces\":\"{string.Concat(m.Luces.Select(CodigosProtocolo.Letra))}\",");
        json.Append("\"sensores\":[");
        json.Append(string.Join(",", m.Sensores.Select(acceso => $"\"{string.Concat(acceso.Select(bit => bit ? '1' : '0'))}\"")));
        json.Append($"],\"ocup\":[{string.Join(",", m.Ocupacion)}],");
        json.Append($"\"fila\":\"{string.Concat(m.Fila.Select(CodigosProtocolo.Letra))}\",");
        json.Append($"\"emerg\":\"{Acceso(m.Emergencia)}\",\"manual\":\"{Acceso(m.Manual)}\"");
        if (m.Coordinacion is { } coordinacion)
        {
            // Fase 6: el motor en C# los envía siempre; el firmware, desde la Fase 6B.
            json.Append($",\"corr\":{(coordinacion.Corredor ? 1 : 0)},");
            json.Append($"\"ret\":\"{string.Concat(coordinacion.Retenidos.Select(CodigosProtocolo.Letra))}\"");
        }
        json.Append('}');
        return json.ToString();
    }

    private static string Configuracion(MensajeConfiguracion m)
    {
        var claves = OrdenTiempos.Where(m.Tiempos.ContainsKey).Concat(m.Tiempos.Keys.Except(OrdenTiempos));
        return "{\"tipo\":\"config\"" + string.Concat(claves.Select(clave => $",{Cadena(clave)}:{m.Tiempos[clave]}")) + "}";
    }

    private static string Acceso(Entities.Orientacion? acceso) =>
        acceso is null ? "-" : CodigosProtocolo.Letra(acceso.Value).ToString();

    // Escapa solo lo imprescindible (comillas, barras y caracteres de control),
    // para que "<" y ">" salgan igual que en el firmware.
    private static readonly JsonSerializerOptions OpcionesCadena =
        new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static string Cadena(string texto) => JsonSerializer.Serialize(texto, OpcionesCadena);
}
