using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Semaforos_Inteligentes.Web.Data;
using Semaforos_Inteligentes.Web.Entities;
using Semaforos_Inteligentes.Web.Services.Arduino;
using Semaforos_Inteligentes.Web.Services.Arduino.Protocolo;
using Semaforos_Inteligentes.Web.Services.Coordinacion;
using Semaforos_Inteligentes.Web.Services.Simulacion;

namespace Semaforos_Inteligentes.Web.Services.Parametros;

public enum GrupoParametro
{
    /// <summary>Tiempos del controlador (sección 5.4): se envían a A y a B con el comando T.</summary>
    Tiempos,

    /// <summary>Coordinación A–B (sección 7.2): las usa el servidor.</summary>
    Coordinacion,

    /// <summary>Orden de desempate: solo B (PC-14).</summary>
    Desempate,
}

/// <summary>
/// Un parámetro editable, con sus límites en milisegundos (null en el desempate) y una
/// explicación para la pantalla (en la base, la descripción habla de milisegundos).
/// </summary>
public sealed record DefinicionParametro(string Clave, string Nombre, GrupoParametro Grupo, int? MinimoMs, int? MaximoMs,
    string Explicacion = "");

/// <summary>Un parámetro para mostrar: valor guardado y quién lo cambió por última vez.</summary>
public sealed record VistaParametro(
    DefinicionParametro Definicion, string Valor, string Descripcion, DateTime? ModificadoUtc, string? ModificadoPor)
{
    /// <summary>Valor para el campo del formulario: segundos con punto decimal, o las letras del desempate.</summary>
    public string ValorFormulario => Definicion.Grupo == GrupoParametro.Desempate
        ? Valor
        : int.TryParse(Valor, out int ms) ? ServicioParametros.Segundos(ms) : Valor;
}

public sealed record ResultadoParametros(bool Ok, string Mensaje, IReadOnlyList<string> Errores);

/// <summary>
/// Parámetros editables por el administrador (Fase 7C, propuesta 7C-2). Primero valida
/// todo; después guarda los cambios en Parametros y en CambiosConfiguracion con el usuario
/// responsable (si no se puede guardar, no se aplica nada); por último los aplica:
/// <list type="bullet">
/// <item>tiempos: comando T a A y a B enseguida. Si A no está conectada, los recibe al
/// reconectar, como siempre (PC-15);</item>
/// <item>coordinación (y VMIN y EXT, que también usa): desde la próxima vuelta, sin reiniciar;</item>
/// <item>desempate: solo B, porque el firmware no tiene ese comando (PC-14).</item>
/// </list>
/// Los controladores siguen validando cada tiempo: nunca aceptan un amarillo menor de 2 s.
/// </summary>
public sealed class ServicioParametros
{
    public const string Desempate = "DESEMPATE";

    /// <summary>Los parámetros de la tabla, en el orden en que se muestran.</summary>
    public static readonly IReadOnlyList<DefinicionParametro> Definiciones = Crear();

    private readonly SemaforosContext _bd;
    private readonly IReadOnlyDictionary<string, IControladorInterseccion> _controladores;
    private readonly ServicioCoordinacion _coordinacion;
    private readonly SimuladorInterseccionB _b;
    private readonly TimeProvider _reloj;
    private readonly ILogger<ServicioParametros> _registro;

    public ServicioParametros(SemaforosContext bd, IEnumerable<IControladorInterseccion> controladores,
        ServicioCoordinacion coordinacion, SimuladorInterseccionB b, TimeProvider reloj, ILogger<ServicioParametros> registro)
    {
        _bd = bd;
        _controladores = controladores.ToDictionary(controlador => controlador.Interseccion);
        _coordinacion = coordinacion;
        _b = b;
        _reloj = reloj;
        _registro = registro;
    }

    private static List<DefinicionParametro> Crear()
    {
        var lista = new List<DefinicionParametro>();
        var tiempos = new (ParametroTiempo Parametro, string Nombre, string Explicacion)[]
        {
            (ParametroTiempo.VMIN, "Verde mínimo", "Lo menos que dura un verde normal."),
            (ParametroTiempo.VMAX, "Verde máximo", "Lo más que dura un verde normal, aunque sigan llegando vehículos."),
            (ParametroTiempo.EXT, "Extensión sin detección", "Después del mínimo, el verde termina si pasa este tiempo sin detección."),
            (ParametroTiempo.AMA, "Amarillo", "Duración del amarillo. Nunca menos de 2 s."),
            (ParametroTiempo.DES, "Despeje (todo en rojo)", "Todo en rojo entre un verde y el siguiente."),
            (ParametroTiempo.MAN, "Turno manual", "Duración del verde de un turno manual."),
            (ParametroTiempo.EMG, "Verde de emergencia", "Duración del verde de una emergencia."),
        };
        foreach (var (parametro, nombre, explicacion) in tiempos)
        {
            var (minimo, maximo) = ComandoControlador.Limites[parametro];
            lista.Add(new DefinicionParametro(parametro.ToString(), nombre, GrupoParametro.Tiempos, minimo, maximo, explicacion));
        }
        // Los mismos límites con que ParametrosCoordinacion.Desde acepta un valor guardado.
        lista.Add(new("CORACT", "Activación del corredor", GrupoParametro.Coordinacion, 500, 600_000,
            "Los 6 sensores de un sentido llenos este tiempo activan el corredor Este–Oeste."));
        lista.Add(new("CORMAX", "Duración máxima del corredor", GrupoParametro.Coordinacion, 500, 600_000,
            "Lo más que dura el corredor si esperan vehículos en Norte o Sur (PC-02)."));
        lista.Add(new("SATUR", "Vía receptora llena", GrupoParametro.Coordinacion, 500, 600_000,
            "Con sus 3 sensores activos este tiempo, la vía que recibe está llena (PC-05)."));
        lista.Add(new("RETMAX", "Retención máxima", GrupoParametro.Coordinacion, 500, 600_000,
            "Lo más que espera en rojo un acceso retenido que tiene vehículos (PC-05)."));
        lista.Add(new(Desempate, "Orden de desempate", GrupoParametro.Desempate, null, null,
            "Letras N, S, E y O en el orden en que entran a la fila los accesos que piden paso a la vez."));
        return lista;
    }

    /// <summary>Milisegundos como segundos con punto decimal: 6000 → "6", 500 → "0.5".</summary>
    public static string Segundos(int ms) => (ms / 1000.0).ToString("0.###", CultureInfo.InvariantCulture);

    /// <summary>Para mostrar: «6 s», «0.5 s» o las letras del desempate.</summary>
    public static string Texto(DefinicionParametro definicion, string valor) =>
        definicion.Grupo != GrupoParametro.Desempate && int.TryParse(valor, out int ms) ? $"{Segundos(ms)} s" : valor;

    public async Task<IReadOnlyList<VistaParametro>> ListarAsync(CancellationToken cancelacion)
    {
        var filas = await _bd.Parametros.AsNoTracking()
            .Select(p => new { p.Clave, p.Valor, p.Descripcion, p.FechaModificacionUtc, Usuario = p.ModificadoPor == null ? null : p.ModificadoPor.NombreUsuario })
            .ToDictionaryAsync(p => p.Clave, cancelacion);
        var lista = new List<VistaParametro>();
        foreach (var definicion in Definiciones)
        {
            if (filas.TryGetValue(definicion.Clave, out var fila))
            {
                lista.Add(new VistaParametro(definicion, fila.Valor, fila.Descripcion, fila.FechaModificacionUtc, fila.Usuario));
            }
        }
        return lista;
    }

    /// <param name="valores">Clave → lo que escribió el administrador (segundos, o las letras del desempate).</param>
    public async Task<ResultadoParametros> CambiarAsync(int usuarioId, IReadOnlyDictionary<string, string?> valores,
        CancellationToken cancelacion)
    {
        var guardados = await _bd.Parametros.ToDictionaryAsync(p => p.Clave, cancelacion);
        var nuevos = new Dictionary<string, string>();
        var errores = new List<string>();

        foreach (var definicion in Definiciones)
        {
            if (!valores.TryGetValue(definicion.Clave, out string? texto) || !guardados.ContainsKey(definicion.Clave))
            {
                continue;   // no vino en el formulario: no cambia
            }
            string? valor = Validar(definicion, texto, errores);
            if (valor is not null && valor != guardados[definicion.Clave].Valor)
            {
                nuevos[definicion.Clave] = valor;
            }
        }

        // VMIN y VMAX se comprueban juntos, con los valores que quedarían.
        int Vigente(string clave) => int.Parse(nuevos.GetValueOrDefault(clave) ?? guardados[clave].Valor, CultureInfo.InvariantCulture);
        if (errores.Count == 0 && guardados.ContainsKey("VMIN") && guardados.ContainsKey("VMAX") && Vigente("VMIN") > Vigente("VMAX"))
        {
            errores.Add("El verde mínimo (VMIN) no puede ser mayor que el verde máximo (VMAX).");
        }
        if (errores.Count > 0)
        {
            return new ResultadoParametros(false, "No se guardó ningún cambio: corrijan los valores marcados.", errores);
        }
        if (nuevos.Count == 0)
        {
            return new ResultadoParametros(true, "No había cambios: todos los valores ya eran esos.", []);
        }

        // 1. Se guarda todo con el usuario responsable. Si la base falla, no se aplica nada.
        var ahora = _reloj.GetUtcNow().UtcDateTime;
        var registros = new List<CambioConfiguracion>();
        foreach (var (clave, valor) in nuevos)
        {
            var definicion = Definiciones.Single(d => d.Clave == clave);
            var parametro = guardados[clave];
            var cambio = new CambioConfiguracion
            {
                Categoria = CategoriaCambio.Parametro,
                Elemento = $"{clave} ({definicion.Nombre})",
                ValorAnterior = Texto(definicion, parametro.Valor),
                ValorNuevo = Texto(definicion, valor),
                Detalle = "Guardado; aplicándose.",
                UsuarioId = usuarioId,
                FechaUtc = ahora,
            };
            registros.Add(cambio);
            _bd.CambiosConfiguracion.Add(cambio);
            parametro.Valor = valor;
            parametro.FechaModificacionUtc = ahora;
            parametro.ModificadoPorId = usuarioId;
        }
        await _bd.SaveChangesAsync(cancelacion);

        // 2. Se aplica.
        var aplicado = new Dictionary<string, string>();
        var tiempos = nuevos.Keys.Where(c => Enum.TryParse<ParametroTiempo>(c, out _)).ToList();
        if (tiempos.Count > 0)
        {
            string a = await EnviarTiemposAsync("A", tiempos, nuevos, cancelacion);
            string b = await EnviarTiemposAsync("B", tiempos, nuevos, cancelacion);
            foreach (var clave in tiempos)
            {
                aplicado[clave] = $"A: {a} B: {b}";
            }
        }
        if (nuevos.Keys.Any(c => ParametrosCoordinacion.Claves.Contains(c)))
        {
            var actuales = guardados.ToDictionary(p => p.Key, p => p.Value.Valor);
            _coordinacion.ActualizarParametros(ParametrosCoordinacion.Desde(actuales));
            foreach (var clave in nuevos.Keys.Where(c => Definiciones.Single(d => d.Clave == c).Grupo == GrupoParametro.Coordinacion))
            {
                aplicado[clave] = "Coordinación: desde la próxima vuelta (250 ms).";
            }
        }
        if (nuevos.TryGetValue(Desempate, out string? orden))
        {
            aplicado[Desempate] = _b.CambiarDesempate(orden)
                ? "B: aplicado. A no tiene ese comando (PC-14)."
                : "B: se usará cuando arranque. A no tiene ese comando (PC-14).";
        }

        // 3. Se anota el resultado en cada cambio (si la base falla aquí, el cambio ya quedó registrado).
        foreach (var cambio in registros)
        {
            string clave = cambio.Elemento[..cambio.Elemento.IndexOf(' ')];
            cambio.Detalle = Recortar(aplicado.GetValueOrDefault(clave) ?? "Guardado.");
        }
        try
        {
            await _bd.SaveChangesAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            _registro.LogWarning("No se pudo anotar el resultado de los parámetros aplicados: {Motivo}", ex.Message);
        }

        string resumen = string.Join(" ", nuevos.Keys.Select(clave =>
            $"{clave} = {Texto(Definiciones.Single(d => d.Clave == clave), nuevos[clave])} ({aplicado.GetValueOrDefault(clave, "guardado")})"));
        _registro.LogInformation("Parámetros cambiados por el usuario {Usuario}: {Resumen}", usuarioId, resumen);
        string cuantos = nuevos.Count == 1 ? "Se guardó 1 cambio." : $"Se guardaron {nuevos.Count} cambios.";
        return new ResultadoParametros(true, $"{cuantos} {resumen}", []);
    }

    /// <summary>Devuelve el valor a guardar (milisegundos o letras), o null con el error anotado.</summary>
    private static string? Validar(DefinicionParametro definicion, string? texto, List<string> errores)
    {
        texto = (texto ?? "").Trim();
        if (definicion.Grupo == GrupoParametro.Desempate)
        {
            string orden = texto.ToUpperInvariant();
            if (orden.Length == 4 && orden.All("NSEO".Contains) && orden.Distinct().Count() == 4)
            {
                return orden;
            }
            errores.Add($"{definicion.Nombre}: escriban las letras N, S, E y O, una vez cada una (por ejemplo, NSEO).");
            return null;
        }

        string normalizado = texto.Replace(',', '.');
        if (!decimal.TryParse(normalizado, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal segundos)
            || decimal.Round(segundos * 1000) != segundos * 1000)
        {
            errores.Add($"{definicion.Nombre} ({definicion.Clave}): escriban los segundos con un número, por ejemplo 6 o 0.5.");
            return null;
        }
        int ms = (int)Math.Min(int.MaxValue, segundos * 1000);
        if (ms < definicion.MinimoMs || ms > definicion.MaximoMs)
        {
            errores.Add($"{definicion.Nombre} ({definicion.Clave}): debe estar entre {Segundos(definicion.MinimoMs!.Value)} y "
                + $"{Segundos(definicion.MaximoMs!.Value)} s.");
            return null;
        }
        return ms.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Envía los tiempos cambiados con el comando T. Dos pasadas, como al reconectar: VMIN y
    /// VMAX se comprueban entre sí en el controlador. Después pide "K" para mostrar los vigentes.
    /// </summary>
    private async Task<string> EnviarTiemposAsync(string interseccion, IReadOnlyList<string> claves,
        IReadOnlyDictionary<string, string> nuevos, CancellationToken cancelacion)
    {
        if (!_controladores.TryGetValue(interseccion, out var controlador))
        {
            return "no disponible.";
        }
        var pendientes = claves.ToList();
        string ultimoRechazo = "";
        for (int pasada = 0; pasada < 2 && pendientes.Count > 0; pasada++)
        {
            var rechazados = new List<string>();
            foreach (var clave in pendientes)
            {
                var comando = ComandoControlador.CambiarTiempo(Enum.Parse<ParametroTiempo>(clave), int.Parse(nuevos[clave], CultureInfo.InvariantCulture));
                var resultado = await controlador.EnviarAsync(comando, cancelacion);
                switch (resultado.Estado)
                {
                    case EstadoResultado.SinConexion:
                        return interseccion == "A"
                            ? "sin conexión; los recibe al reconectarse."
                            : "sin conexión; los usará al arrancar.";
                    case EstadoResultado.Aceptado:
                        break;
                    default:
                        rechazados.Add(clave);
                        ultimoRechazo = resultado.Estado == EstadoResultado.SinRespuesta ? "no respondió a tiempo" : resultado.Mensaje;
                        break;
                }
            }
            pendientes = rechazados;
        }
        await controlador.EnviarAsync(ComandoControlador.PedirConfiguracion(), cancelacion);
        return pendientes.Count == 0
            ? "aplicado."
            : $"no aceptó {string.Join(", ", pendientes)} ({ultimoRechazo}).";
    }

    private static string Recortar(string texto) => texto.Length <= 300 ? texto : texto[..300];
}
