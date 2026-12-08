using Microsoft.Extensions.Logging.Abstractions;
using Semaforos_Inteligentes.Web.Entities;
using Semaforos_Inteligentes.Web.Services.Arduino.Protocolo;
using Semaforos_Inteligentes.Web.Services.Registro;

namespace Semaforos_Inteligentes.Tests;

// Pruebas de la cola de eventos, del escritor y de la conversión a filas.
public class RegistroEventosTests
{
    private static readonly DateTime Fecha = new(2026, 11, 29, 16, 0, 0, DateTimeKind.Utc);

    private static EscritorEventos Escritor(ColaEventos cola, AlmacenEventosFalso almacen) =>
        new(cola, almacen, NullLogger<EscritorEventos>.Instance, TimeSpan.FromMilliseconds(20), TimeSpan.FromMilliseconds(20));

    [Fact]
    public async Task LosEventosDeLaColaLleganAlAlmacen()
    {
        var cola = new ColaEventos();
        var almacen = new AlmacenEventosFalso();
        var escritor = Escritor(cola, almacen);
        await escritor.StartAsync(TestContext.Current.CancellationToken);

        cola.Agregar(new RegistroLuz("A", Fecha, OrigenDatos.Real, Orientacion.Norte, ColorSemaforo.Rojo, ColorSemaforo.Verde));
        cola.Agregar(new RegistroSensor("A", Fecha, OrigenDatos.Real, Orientacion.Sur, 2, true));
        cola.Agregar(new RegistroFase("A", Fecha, OrigenDatos.Real, FaseControlador.Verde, Orientacion.Norte, TurnoControlador.Normal));

        Assert.True(await Esperar.HastaAsync(() => almacen.Guardados.Count == 3, TimeSpan.FromSeconds(5)));
        await escritor.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task SiLaBaseFallaSeReintentaTresVecesYLuegoSeDescarta()
    {
        var cola = new ColaEventos();
        var almacen = new AlmacenEventosFalso { Fallar = true };
        var escritor = Escritor(cola, almacen);
        await escritor.StartAsync(TestContext.Current.CancellationToken);

        cola.Agregar(new RegistroLuz("A", Fecha, OrigenDatos.Real, Orientacion.Este, ColorSemaforo.Verde, ColorSemaforo.Amarillo));

        Assert.True(await Esperar.HastaAsync(() => escritor.LotesDescartados == 1, TimeSpan.FromSeconds(5)));
        Assert.Equal(EscritorEventos.Intentos, almacen.Intentos);
        await escritor.StopAsync(CancellationToken.None);
    }

    [Fact]
    public void CadaEventoSeConvierteEnSuFila()
    {
        // Mismos identificadores que los datos de referencia de la base (accesos 1 a 8, sensores 1 a 24).
        var accesos = new Dictionary<(string, Orientacion), int>();
        var sensores = new Dictionary<(int, int), int>();
        int id = 1;
        foreach (var interseccion in new[] { "A", "B" })
        {
            foreach (var acceso in CodigosProtocolo.Accesos)
            {
                accesos[(interseccion, acceso)] = id;
                for (int posicion = 1; posicion <= 3; posicion++)
                {
                    sensores[(id, posicion)] = (id - 1) * 3 + posicion;
                }
                id++;
            }
        }
        var catalogo = new CatalogoReferencias(new Dictionary<string, int> { ["A"] = 1, ["B"] = 2 }, accesos, sensores);

        var luz = Assert.IsType<CambioSemaforo>(catalogo.AFila(
            new RegistroLuz("A", Fecha, OrigenDatos.Emulado, Orientacion.Norte, ColorSemaforo.Rojo, ColorSemaforo.Verde)));
        Assert.Equal(1, luz.AccesoId);
        Assert.Equal(ColorSemaforo.Verde, luz.ColorNuevo);
        Assert.Equal(OrigenDatos.Emulado, luz.Origen);
        Assert.Equal(Fecha, luz.FechaUtc);

        var sensor = Assert.IsType<EventoSensor>(catalogo.AFila(
            new RegistroSensor("A", Fecha, OrigenDatos.Real, Orientacion.Sur, 2, true)));
        Assert.Equal(5, sensor.SensorId);   // acceso 2 (Sur de A), S2
        Assert.True(sensor.Detecta);

        var fase = Assert.IsType<EventoFase>(catalogo.AFila(
            new RegistroFase("A", Fecha, OrigenDatos.Real, FaseControlador.Reposo, null, TurnoControlador.Normal)));
        Assert.Equal(1, fase.InterseccionId);
        Assert.Null(fase.AccesoActivoId);
    }
}
