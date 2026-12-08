using System.Text;
using Microsoft.EntityFrameworkCore;
using Semaforos_Inteligentes.Web.Data;
using Semaforos_Inteligentes.Web.Entities;
using Semaforos_Inteligentes.Web.Services.Emergencias;

namespace Semaforos_Inteligentes.Web.Services.Historial;

/// <summary>Tipos de evento del historial (sección 8.3, pantalla 5).</summary>
public enum TipoHistorial
{
    Todos,
    Senales,
    Acciones,
    Emergencias,
    Coordinacion,
    Configuracion,
    Sesiones,
}

/// <param name="Interseccion">"A", "B" o "AB" (las dos).</param>
/// <param name="Dia">Día de Santo Domingo.</param>
public sealed record FiltroHistorial(TipoHistorial Tipo, string Interseccion, DateOnly Dia);

/// <param name="Interseccion">"A", "B", "A–B" (el corredor) o "—" (configuración y sesiones).</param>
public sealed record FilaHistorial(DateTime FechaUtc, TipoHistorial Tipo, string Interseccion, string Evento, string Usuario,
    string Resultado);

/// <param name="Recortado">true si había más filas que <see cref="ServicioHistorial.Limite"/>: se muestran las más recientes.</param>
public sealed record ResultadoHistorial(FiltroHistorial Filtro, IReadOnlyList<FilaHistorial> Filas, bool Recortado);

/// <summary>
/// Historial (Fase 7C): junta los cambios de señal, las acciones manuales, las
/// emergencias, la coordinación, la configuración y las sesiones de un día, del más
/// reciente al más antiguo. Solo lee la base. La configuración y las sesiones no son de
/// una intersección: aparecen solo con «A y B».
/// </summary>
public sealed class ServicioHistorial
{
    /// <summary>Máximo de filas que se muestran (las más recientes).</summary>
    public const int Limite = 500;

    private readonly SemaforosContext _bd;

    public ServicioHistorial(SemaforosContext bd)
    {
        _bd = bd;
    }

    public static string NombreTipo(TipoHistorial tipo) => tipo switch
    {
        TipoHistorial.Todos => "Todos",
        TipoHistorial.Senales => "Cambios de señal",
        TipoHistorial.Acciones => "Acciones manuales",
        TipoHistorial.Emergencias => "Emergencias",
        TipoHistorial.Coordinacion => "Coordinación",
        TipoHistorial.Configuracion => "Configuración",
        TipoHistorial.Sesiones => "Sesiones",
        _ => tipo.ToString(),
    };

    public async Task<ResultadoHistorial> ConsultarAsync(FiltroHistorial filtro, CancellationToken cancelacion)
    {
        var (desde, hasta) = HoraLocal.Dia(filtro.Dia);
        var codigos = filtro.Interseccion switch
        {
            "A" => new[] { "A" },
            "B" => new[] { "B" },
            _ => new[] { "A", "B" },
        };
        bool ambas = codigos.Length == 2;
        bool Incluye(TipoHistorial tipo) => filtro.Tipo == TipoHistorial.Todos || filtro.Tipo == tipo;
        const int porFuente = Limite + 1;
        var filas = new List<FilaHistorial>();

        if (Incluye(TipoHistorial.Senales))
        {
            var cambios = await _bd.CambiosSemaforo.AsNoTracking()
                .Where(c => c.FechaUtc >= desde && c.FechaUtc < hasta && codigos.Contains(c.Acceso.Interseccion.Codigo))
                .OrderByDescending(c => c.FechaUtc).ThenByDescending(c => c.Id).Take(porFuente)
                .Select(c => new { c.FechaUtc, c.Acceso.Interseccion.Codigo, c.Acceso.Orientacion, c.ColorAnterior, c.ColorNuevo, c.Origen })
                .ToListAsync(cancelacion);
            filas.AddRange(cambios.Select(c => new FilaHistorial(c.FechaUtc, TipoHistorial.Senales, c.Codigo,
                $"{ServicioEmergencias.Nombre(c.Orientacion)}: {Color(c.ColorAnterior)} → {Color(c.ColorNuevo)}", "—", Origen(c.Origen))));
        }

        if (Incluye(TipoHistorial.Acciones))
        {
            var acciones = await _bd.AccionesManuales.AsNoTracking()
                .Where(a => a.FechaUtc >= desde && a.FechaUtc < hasta && codigos.Contains(a.Acceso.Interseccion.Codigo))
                .OrderByDescending(a => a.FechaUtc).ThenByDescending(a => a.Id).Take(porFuente)
                .Select(a => new { a.FechaUtc, a.Acceso.Interseccion.Codigo, a.Acceso.Orientacion, a.Motivo, a.Resultado, a.DetalleResultado, a.Usuario.NombreUsuario })
                .ToListAsync(cancelacion);
            filas.AddRange(acciones.Select(a => new FilaHistorial(a.FechaUtc, TipoHistorial.Acciones, a.Codigo,
                $"Turno manual para {ServicioEmergencias.Nombre(a.Orientacion)}: «{a.Motivo}»", a.NombreUsuario,
                $"{Resultado(a.Resultado)}{(string.IsNullOrWhiteSpace(a.DetalleResultado) ? "" : $": {a.DetalleResultado}")}")));
        }

        if (Incluye(TipoHistorial.Emergencias))
        {
            var solicitudes = await _bd.SolicitudesEmergencia.AsNoTracking()
                .Where(s => s.FechaRecepcionUtc >= desde && s.FechaRecepcionUtc < hasta && codigos.Contains(s.Acceso.Interseccion.Codigo))
                .OrderByDescending(s => s.FechaRecepcionUtc).ThenByDescending(s => s.Id).Take(porFuente)
                .Select(s => new
                {
                    s.Id, s.FechaRecepcionUtc, s.Acceso.Interseccion.Codigo, s.Acceso.Orientacion, s.TipoVehiculo, s.Descripcion,
                    s.Estado, s.FechaVerdeUtc, s.FechaCierreUtc, s.Solicitante.NombreUsuario,
                    CerradaPor = s.CerradaPor == null ? null : s.CerradaPor.NombreUsuario,
                })
                .ToListAsync(cancelacion);
            filas.AddRange(solicitudes.Select(s =>
            {
                string estado = s.Estado == EstadoSolicitudEmergencia.Atendida && s.FechaCierreUtc is null
                    ? "En verde"
                    : ServicioEmergencias.NombreEstado(s.Estado);
                string verde = s.FechaVerdeUtc is { } v ? $"; verde a los {(v - s.FechaRecepcionUtc).TotalSeconds:0} s" : "";
                string quien = s.CerradaPor is null ? "" : $"; por {s.CerradaPor}";
                return new FilaHistorial(s.FechaRecepcionUtc, TipoHistorial.Emergencias, s.Codigo,
                    $"Solicitud #{s.Id}: {ServicioEmergencias.NombreVehiculo(s.TipoVehiculo)} en {ServicioEmergencias.Nombre(s.Orientacion)}. {s.Descripcion}",
                    s.NombreUsuario, estado + verde + quien);
            }));
        }

        if (Incluye(TipoHistorial.Coordinacion))
        {
            // El corredor (sin acceso) es de A y de B a la vez.
            var eventos = await _bd.EventosCoordinacion.AsNoTracking()
                .Where(e => e.FechaUtc >= desde && e.FechaUtc < hasta
                    && (e.AccesoId == null || codigos.Contains(e.Acceso!.Interseccion.Codigo)))
                .OrderByDescending(e => e.FechaUtc).ThenByDescending(e => e.Id).Take(porFuente)
                .Select(e => new
                {
                    e.FechaUtc, e.Tipo, e.Motivo, e.Origen,
                    Codigo = e.Acceso == null ? null : e.Acceso.Interseccion.Codigo,
                    Orientacion = e.Acceso == null ? (Orientacion?)null : e.Acceso.Orientacion,
                })
                .ToListAsync(cancelacion);
            filas.AddRange(eventos.Select(e => new FilaHistorial(e.FechaUtc, TipoHistorial.Coordinacion, e.Codigo ?? "A–B",
                $"{TipoCoordinacion(e.Tipo)}{(e.Orientacion is { } o ? $" ({ServicioEmergencias.Nombre(o)} de {e.Codigo})" : "")}: {e.Motivo}",
                "—", Origen(e.Origen))));
        }

        if (ambas && Incluye(TipoHistorial.Configuracion))
        {
            var cambios = await _bd.CambiosConfiguracion.AsNoTracking()
                .Where(c => c.FechaUtc >= desde && c.FechaUtc < hasta)
                .OrderByDescending(c => c.FechaUtc).ThenByDescending(c => c.Id).Take(porFuente)
                .Select(c => new { c.FechaUtc, c.Categoria, c.Elemento, c.ValorAnterior, c.ValorNuevo, c.Detalle, c.Usuario.NombreUsuario })
                .ToListAsync(cancelacion);
            filas.AddRange(cambios.Select(c => new FilaHistorial(c.FechaUtc, TipoHistorial.Configuracion, "—",
                $"{Categoria(c.Categoria)}: {c.Elemento}{(c.ValorAnterior is null && c.ValorNuevo is null ? "" : $" ({c.ValorAnterior ?? "—"} → {c.ValorNuevo ?? "—"})")}",
                c.NombreUsuario, c.Detalle ?? "")));
        }

        if (ambas && Incluye(TipoHistorial.Sesiones))
        {
            var sesiones = await _bd.EventosSesion.AsNoTracking()
                .Where(e => e.FechaUtc >= desde && e.FechaUtc < hasta)
                .OrderByDescending(e => e.FechaUtc).ThenByDescending(e => e.Id).Take(porFuente)
                .Select(e => new { e.FechaUtc, e.Tipo, e.Usuario.NombreUsuario })
                .ToListAsync(cancelacion);
            filas.AddRange(sesiones.Select(e => new FilaHistorial(e.FechaUtc, TipoHistorial.Sesiones, "—",
                e.Tipo == TipoEventoSesion.Inicio ? "Inicio de sesión" : "Cierre de sesión", e.NombreUsuario, "")));
        }

        var ordenadas = filas.OrderByDescending(f => f.FechaUtc).ToList();
        return new ResultadoHistorial(filtro, ordenadas.Take(Limite).ToList(), ordenadas.Count > Limite);
    }

    /// <summary>
    /// Las filas como CSV (separado por comas, con comillas cuando hace falta), con la hora
    /// de Santo Domingo. Para copiarlo o descargarlo, como en el prototipo.
    /// </summary>
    public static string Csv(IEnumerable<FilaHistorial> filas)
    {
        var texto = new StringBuilder();
        texto.Append("Hora,Intersección,Tipo,Evento,Usuario,Resultado\r\n");
        foreach (var fila in filas)
        {
            texto.Append(string.Join(',', new[]
            {
                HoraLocal.FechaHoraOrdenable(fila.FechaUtc), fila.Interseccion, NombreTipo(fila.Tipo), fila.Evento, fila.Usuario, fila.Resultado,
            }.Select(Campo)));
            texto.Append("\r\n");
        }
        return texto.ToString();
    }

    private static string Campo(string valor)
    {
        // Evita que una hoja de cálculo lea como fórmula un texto escrito por un usuario.
        if (valor.Length > 0 && "=+-@".Contains(valor[0]))
        {
            valor = "'" + valor;
        }
        return valor.IndexOfAny([',', '"', '\r', '\n']) >= 0 ? $"\"{valor.Replace("\"", "\"\"")}\"" : valor;
    }

    private static string Color(ColorSemaforo color) => color switch
    {
        ColorSemaforo.Rojo => "rojo",
        ColorSemaforo.Amarillo => "amarillo",
        _ => "verde",
    };

    private static string Origen(OrigenDatos origen) => origen switch
    {
        OrigenDatos.Real => "Real (maqueta)",
        OrigenDatos.Emulado => "Emulado",
        _ => "Simulado",
    };

    private static string Resultado(ResultadoAccion resultado) => resultado switch
    {
        ResultadoAccion.Aceptada => "Aceptada",
        ResultadoAccion.Rechazada => "Rechazada",
        _ => "Sin respuesta",
    };

    private static string TipoCoordinacion(TipoEventoCoordinacion tipo) => tipo switch
    {
        TipoEventoCoordinacion.CorredorActivado => "Corredor activado",
        TipoEventoCoordinacion.CorredorDesactivado => "Corredor terminado",
        TipoEventoCoordinacion.RetencionIniciada => "Retención iniciada",
        _ => "Retención terminada",
    };

    private static string Categoria(CategoriaCambio categoria) => categoria switch
    {
        CategoriaCambio.Parametro => "Parámetro",
        CategoriaCambio.Usuario => "Cuenta",
        _ => "Simulación",
    };
}
