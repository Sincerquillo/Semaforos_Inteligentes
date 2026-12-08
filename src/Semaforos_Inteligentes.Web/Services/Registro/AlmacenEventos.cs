using Microsoft.EntityFrameworkCore;
using Semaforos_Inteligentes.Web.Data;
using Semaforos_Inteligentes.Web.Entities;

namespace Semaforos_Inteligentes.Web.Services.Registro;

/// <summary>Guarda un lote de eventos. En las pruebas se reemplaza por uno falso.</summary>
public interface IAlmacenEventos
{
    Task GuardarAsync(IReadOnlyList<RegistroEvento> eventos, CancellationToken cancelacion);
}

/// <summary>
/// Identificadores de intersecciones, accesos y sensores, leídos una vez de la base
/// para convertir los eventos en filas.
/// </summary>
public sealed record CatalogoReferencias(
    IReadOnlyDictionary<string, int> Intersecciones,
    IReadOnlyDictionary<(string Interseccion, Orientacion Acceso), int> Accesos,
    IReadOnlyDictionary<(int AccesoId, int Posicion), int> Sensores)
{
    public static async Task<CatalogoReferencias> CargarAsync(SemaforosContext contexto, CancellationToken cancelacion)
    {
        var intersecciones = await contexto.Intersecciones.AsNoTracking()
            .ToDictionaryAsync(i => i.Codigo, i => i.Id, cancelacion);
        var accesos = await contexto.Accesos.AsNoTracking()
            .Select(a => new { a.Id, a.Interseccion.Codigo, a.Orientacion })
            .ToListAsync(cancelacion);
        var sensores = await contexto.Sensores.AsNoTracking()
            .Select(s => new { s.Id, s.AccesoId, s.Posicion })
            .ToListAsync(cancelacion);

        return new CatalogoReferencias(
            intersecciones,
            accesos.ToDictionary(a => (a.Codigo, a.Orientacion), a => a.Id),
            sensores.ToDictionary(s => (s.AccesoId, (int)s.Posicion), s => s.Id));
    }

    /// <summary>Convierte un evento en la fila que se guarda (CambioSemaforo, EventoSensor, EventoFase o EventoCoordinacion).</summary>
    public object AFila(RegistroEvento evento) => evento switch
    {
        RegistroLuz luz => new CambioSemaforo
        {
            AccesoId = Accesos[(luz.Interseccion, luz.Acceso)],
            ColorAnterior = luz.De,
            ColorNuevo = luz.A,
            FechaUtc = luz.FechaUtc,
            Origen = luz.Origen,
        },
        RegistroSensor sensor => new EventoSensor
        {
            SensorId = Sensores[(Accesos[(sensor.Interseccion, sensor.Acceso)], sensor.Sensor)],
            Detecta = sensor.Detecta,
            FechaUtc = sensor.FechaUtc,
            Origen = sensor.Origen,
        },
        RegistroFase fase => new EventoFase
        {
            InterseccionId = Intersecciones[fase.Interseccion],
            Fase = fase.Fase,
            AccesoActivoId = fase.Activo is null ? null : Accesos[(fase.Interseccion, fase.Activo.Value)],
            Turno = fase.Turno,
            MotivoFin = fase.Fin,
            FechaUtc = fase.FechaUtc,
            Origen = fase.Origen,
        },
        RegistroCoordinacion coordinacion => new EventoCoordinacion
        {
            Tipo = coordinacion.Tipo,
            AccesoId = coordinacion.Acceso is null ? null : Accesos[(coordinacion.Interseccion, coordinacion.Acceso.Value)],
            Motivo = coordinacion.Motivo.Length <= 300 ? coordinacion.Motivo : coordinacion.Motivo[..300],
            FechaUtc = coordinacion.FechaUtc,
            Origen = coordinacion.Origen,
        },
        _ => throw new ArgumentException("Evento desconocido.", nameof(evento)),
    };
}

/// <summary>Guarda los eventos con Entity Framework Core en SQL Server.</summary>
public sealed class AlmacenEventosEf : IAlmacenEventos
{
    private readonly IServiceScopeFactory _ambitos;
    private CatalogoReferencias? _catalogo;

    public AlmacenEventosEf(IServiceScopeFactory ambitos)
    {
        _ambitos = ambitos;
    }

    public async Task GuardarAsync(IReadOnlyList<RegistroEvento> eventos, CancellationToken cancelacion)
    {
        // El DbContext es "scoped": se crea uno nuevo para cada lote (sección 6.3, punto 7).
        using var ambito = _ambitos.CreateScope();
        var contexto = ambito.ServiceProvider.GetRequiredService<SemaforosContext>();
        _catalogo ??= await CatalogoReferencias.CargarAsync(contexto, cancelacion);
        foreach (var evento in eventos)
        {
            contexto.Add(_catalogo.AFila(evento));
        }
        await contexto.SaveChangesAsync(cancelacion);
    }
}
