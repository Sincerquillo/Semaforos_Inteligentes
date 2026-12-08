using System.Text.Json;
using Semaforos_Inteligentes.Web.Entities;

namespace Semaforos_Inteligentes.Web.Services.Arduino.Protocolo;

/// <summary>Interpreta las líneas JSON que envía el controlador.</summary>
public static class LectorMensajes
{
    /// <summary>
    /// Devuelve el mensaje de una línea, o null si la línea está incompleta, no es
    /// JSON o no es un mensaje válido. En ese caso, <paramref name="error"/> dice por qué.
    /// </summary>
    public static MensajeControlador? Interpretar(string linea, out string? error)
    {
        error = null;
        try
        {
            using var documento = JsonDocument.Parse(linea);
            var raiz = documento.RootElement;
            string tipo = Texto(raiz, "tipo");
            return tipo switch
            {
                "inicio" => new MensajeInicio(Texto(raiz, "msg")),
                "estado" => LeerEstado(raiz),
                "fase" => new MensajeFase(
                    Numero(raiz, "ms"),
                    CodigosProtocolo.Fase(Texto(raiz, "fase")),
                    CodigosProtocolo.AccesoOpcional(Texto(raiz, "activo")),
                    CodigosProtocolo.Turno(Texto(raiz, "turno")),
                    // "fin" llega solo en los amarillos y desde la Fase 6B: es opcional.
                    raiz.TryGetProperty("fin", out var fin) ? CodigosProtocolo.MotivoFin(fin.GetString() ?? "") : null),
                "luz" => new MensajeLuz(
                    Numero(raiz, "ms"),
                    CodigosProtocolo.Acceso(CodigosProtocolo.UnSoloCaracter(Texto(raiz, "acceso"))),
                    CodigosProtocolo.Color(CodigosProtocolo.UnSoloCaracter(Texto(raiz, "de"))),
                    CodigosProtocolo.Color(CodigosProtocolo.UnSoloCaracter(Texto(raiz, "a")))),
                "sensor" => LeerSensor(raiz),
                "resp" => new MensajeRespuesta(Texto(raiz, "cmd"), raiz.GetProperty("ok").GetBoolean(), Texto(raiz, "msg")),
                "config" => LeerConfiguracion(raiz),
                _ => throw new FormatException($"Tipo de mensaje desconocido: '{tipo}'."),
            };
        }
        catch (Exception ex) when (ex is JsonException or FormatException or KeyNotFoundException
                                       or InvalidOperationException or IndexOutOfRangeException)
        {
            error = ex.Message;
            return null;
        }
    }

    private static MensajeEstado LeerEstado(JsonElement raiz)
    {
        string luces = Texto(raiz, "luces");
        if (luces.Length != 4)
        {
            throw new FormatException("El campo luces debe tener 4 letras.");
        }

        var sensores = new List<IReadOnlyList<bool>>();
        foreach (var acceso in raiz.GetProperty("sensores").EnumerateArray())
        {
            string bits = acceso.GetString() ?? "";
            if (bits.Length != 3 || bits.Any(bit => bit is not ('0' or '1')))
            {
                throw new FormatException("Cada acceso de sensores debe tener 3 dígitos 0 o 1.");
            }
            sensores.Add(bits.Select(bit => bit == '1').ToArray());
        }

        var ocupacion = raiz.GetProperty("ocup").EnumerateArray().Select(valor => valor.GetInt32()).ToArray();
        if (sensores.Count != 4 || ocupacion.Length != 4 || ocupacion.Any(valor => valor is < 0 or > 3))
        {
            throw new FormatException("sensores y ocup deben tener 4 accesos (ocupación de 0 a 3).");
        }

        return new MensajeEstado(
            Numero(raiz, "ms"),
            CodigosProtocolo.Fase(Texto(raiz, "fase")),
            CodigosProtocolo.AccesoOpcional(Texto(raiz, "activo")),
            CodigosProtocolo.Turno(Texto(raiz, "turno")),
            Numero(raiz, "t"),
            luces.Select(CodigosProtocolo.Color).ToArray(),
            sensores,
            ocupacion,
            Texto(raiz, "fila").Select(CodigosProtocolo.Acceso).ToArray(),
            CodigosProtocolo.AccesoOpcional(Texto(raiz, "emerg")),
            CodigosProtocolo.AccesoOpcional(Texto(raiz, "manual")),
            LeerCoordinacion(raiz));
    }

    /// <summary>
    /// Campos "corr" y "ret" de la Fase 6. Van juntos; si no vienen (firmware anterior a
    /// la Fase 6B), devuelve null.
    /// </summary>
    private static EstadoCoordinacion? LeerCoordinacion(JsonElement raiz)
    {
        bool tieneCorredor = raiz.TryGetProperty("corr", out var corredor);
        bool tieneRetenidos = raiz.TryGetProperty("ret", out var retenidos);
        if (!tieneCorredor && !tieneRetenidos)
        {
            return null;
        }
        if (!tieneCorredor || !tieneRetenidos)
        {
            throw new FormatException("Los campos corr y ret van juntos.");
        }

        int valor = corredor.GetInt32();
        var accesos = (retenidos.GetString() ?? "").Select(CodigosProtocolo.Acceso).ToArray();
        if (valor is not (0 or 1) || accesos.Distinct().Count() != accesos.Length)
        {
            throw new FormatException("corr debe ser 0 o 1, y ret no puede repetir accesos.");
        }
        return new EstadoCoordinacion(valor == 1, accesos);
    }

    private static MensajeSensor LeerSensor(JsonElement raiz)
    {
        long sensor = Numero(raiz, "sensor");
        long valor = Numero(raiz, "valor");
        if (sensor is < 1 or > 3 || valor is not (0 or 1))
        {
            throw new FormatException("sensor debe ser 1, 2 o 3 y valor, 0 o 1.");
        }
        return new MensajeSensor(
            Numero(raiz, "ms"),
            CodigosProtocolo.Acceso(CodigosProtocolo.UnSoloCaracter(Texto(raiz, "acceso"))),
            (int)sensor,
            valor == 1);
    }

    private static MensajeConfiguracion LeerConfiguracion(JsonElement raiz)
    {
        var tiempos = new Dictionary<string, int>();
        foreach (var propiedad in raiz.EnumerateObject())
        {
            if (propiedad.Name != "tipo")
            {
                tiempos[propiedad.Name] = propiedad.Value.GetInt32();
            }
        }
        return new MensajeConfiguracion(tiempos);
    }

    private static string Texto(JsonElement raiz, string nombre) =>
        raiz.GetProperty(nombre).GetString() ?? throw new FormatException($"El campo {nombre} está vacío.");

    private static long Numero(JsonElement raiz, string nombre) => raiz.GetProperty(nombre).GetInt64();
}
