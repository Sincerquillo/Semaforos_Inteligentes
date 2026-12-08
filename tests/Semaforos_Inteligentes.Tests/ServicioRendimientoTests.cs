using Microsoft.EntityFrameworkCore;
using Semaforos_Inteligentes.Web.Data;
using Semaforos_Inteligentes.Web.Entities;
using Semaforos_Inteligentes.Web.Services.Rendimiento;

namespace Semaforos_Inteligentes.Tests;

// Fase 7C: las métricas de Rendimiento con eventos conocidos, sembrados a mano. Las horas
// son del 6 de diciembre de 2026 a las 10:00 de Santo Domingo (14:00 UTC).
public class ServicioRendimientoTests
{
    private static readonly DateOnly Dia = new(2026, 12, 6);

    private static DateTime T(double segundos) => new DateTime(2026, 12, 6, 14, 0, 0, DateTimeKind.Utc).AddSeconds(segundos);

    [Fact]
    public async Task CalculaLosIndicadoresYLaEsperaHastaElVerde()
    {
        using var bd = BaseConEventos();
        var servicio = new ServicioRendimiento(bd, new InicioAplicacion(new RelojFalso()), new RelojFalso());

        var r = await servicio.CalcularAsync(new FiltroRendimiento(PeriodoRendimiento.Dia, Dia, "AB"), TestContext.Current.CancellationToken);

        Assert.Equal(["A", "B"], r.Intersecciones);
        Assert.Equal(5, r.Indicadores.ActivacionesSensores);         // solo cuando un sensor empieza a detectar
        Assert.Equal(3, r.Indicadores.TurnosVerde);
        Assert.Equal(2, r.Indicadores.EsperasMedidas);               // A·Norte 8 s y B·Este 4 s
        Assert.Equal(6, r.Indicadores.EsperaMediaS!.Value, 3);
        Assert.Equal(1, r.Indicadores.EmergenciasAtendidas);
        Assert.Equal(5, r.Indicadores.TiempoHastaVerdeS!.Value, 3);
        Assert.False(r.SinDatos);

        Assert.Equal(8, r.Esperas.Single(e => e.Interseccion == "A" && e.Acceso == Orientacion.Norte).MediaS!.Value, 3);
        Assert.Equal(4, r.Esperas.Single(e => e.Interseccion == "B" && e.Acceso == Orientacion.Este).MediaS!.Value, 3);
        // Sur de A se quedó sin vehículos antes del verde; Oeste de B no tenía color conocido: no cuentan.
        Assert.Null(r.Esperas.Single(e => e.Interseccion == "A" && e.Acceso == Orientacion.Sur).MediaS);
        Assert.Null(r.Esperas.Single(e => e.Interseccion == "B" && e.Acceso == Orientacion.Oeste).MediaS);

        var finesA = r.Fines.Single(f => f.Interseccion == "A");
        Assert.Equal(2, finesA.PorMotivo[MotivoFinVerde.SinDemanda]);
        Assert.Equal(1, finesA.PorMotivo[MotivoFinVerde.Maximo]);
        Assert.Equal(1, finesA.SinDato);                              // firmware anterior a la 6B
        Assert.Equal(4, finesA.Total);
        Assert.Equal(1, r.Fines.Single(f => f.Interseccion == "B").PorMotivo[MotivoFinVerde.Coordinacion]);

        // Un día: 24 columnas de una hora; las 10:00 son la columna 10.
        Assert.Equal(24, r.Demanda.InicioColumnasUtc.Count);
        Assert.Equal(TimeSpan.FromHours(1), r.Demanda.Intervalo);
        Assert.Equal(8, r.Demanda.Filas.Count);
        Assert.Equal(2, r.Demanda.Filas.Single(f => f.Interseccion == "A" && f.Acceso == Orientacion.Norte).Activaciones[10]);
        Assert.Equal(1, r.Demanda.Filas.Single(f => f.Interseccion == "B" && f.Acceso == Orientacion.Este).Activaciones[10]);
        Assert.Equal(2, r.Demanda.Maximo);
    }

    [Fact]
    public async Task ConSoloBSeVenSoloLosDatosDeB()
    {
        using var bd = BaseConEventos();
        var servicio = new ServicioRendimiento(bd, new InicioAplicacion(new RelojFalso()), new RelojFalso());

        var r = await servicio.CalcularAsync(new FiltroRendimiento(PeriodoRendimiento.Dia, Dia, "B"), TestContext.Current.CancellationToken);

        Assert.Equal(["B"], r.Intersecciones);
        Assert.Equal(2, r.Indicadores.ActivacionesSensores);
        Assert.Equal(2, r.Indicadores.TurnosVerde);
        Assert.Equal(0, r.Indicadores.EmergenciasAtendidas);          // la atendida era de A
        Assert.Single(r.Fines);
        Assert.Equal(4, r.Esperas.Count);
        Assert.Equal(4, r.Demanda.Filas.Count);
    }

    [Fact]
    public async Task LaSesionEmpiezaCuandoArrancaLaAplicacion()
    {
        using var bd = BaseConEventos();
        var reloj = new RelojFalso { Ahora = T(15) };
        var inicio = new InicioAplicacion(reloj);                     // la aplicación arrancó a los 15 s
        reloj.Ahora = T(3600);
        var servicio = new ServicioRendimiento(bd, inicio, reloj);

        var r = await servicio.CalcularAsync(new FiltroRendimiento(PeriodoRendimiento.Sesion, Dia, "AB"), TestContext.Current.CancellationToken);

        Assert.Equal(T(15), r.DesdeUtc);
        Assert.Equal(T(3600), r.HastaUtc);
        Assert.Equal(1, r.Indicadores.ActivacionesSensores);         // solo la del Sur de A, a los 20 s
        Assert.Equal(1, r.Indicadores.TurnosVerde);
        Assert.Equal(0, r.Indicadores.EsperasMedidas);               // la espera del Norte empezó antes de la sesión
        Assert.Null(r.Indicadores.EsperaMediaS);
        // Casi una hora: columnas de 5 minutos, desde las 10:00 de Santo Domingo.
        Assert.Equal(TimeSpan.FromMinutes(5), r.Demanda.Intervalo);
        Assert.Equal(T(0), r.Demanda.InicioColumnasUtc[0]);
        Assert.Equal(12, r.Demanda.InicioColumnasUtc.Count);
    }

    [Fact]
    public async Task SinEventosNoHayDatosQueMostrar()
    {
        using var bd = Base();
        var servicio = new ServicioRendimiento(bd, new InicioAplicacion(new RelojFalso()), new RelojFalso());

        var r = await servicio.CalcularAsync(new FiltroRendimiento(PeriodoRendimiento.Dia, Dia, "AB"), TestContext.Current.CancellationToken);

        Assert.True(r.SinDatos);
        Assert.Equal(0, r.Demanda.Maximo);
        Assert.Null(r.Indicadores.TiempoHastaVerdeS);
    }

    // ------------------------------------------------------------------

    private static SemaforosContext Base()
    {
        var opciones = new DbContextOptionsBuilder<SemaforosContext>().UseInMemoryDatabase("Rendimiento-" + Guid.NewGuid()).Options;
        var bd = new SemaforosContext(opciones);
        bd.Database.EnsureCreated();   // intersecciones, accesos y sensores de referencia
        return bd;
    }

    private static SemaforosContext BaseConEventos()
    {
        var bd = Base();
        int Acceso(string interseccion, Orientacion orientacion) =>
            bd.Accesos.Single(a => a.Interseccion.Codigo == interseccion && a.Orientacion == orientacion).Id;
        int Sensor(string interseccion, Orientacion orientacion, int posicion) =>
            bd.Sensores.Single(s => s.Acceso.Interseccion.Codigo == interseccion && s.Acceso.Orientacion == orientacion && s.Posicion == posicion).Id;
        void Luz(string i, Orientacion o, ColorSemaforo de, ColorSemaforo a, double s) =>
            bd.CambiosSemaforo.Add(new CambioSemaforo { AccesoId = Acceso(i, o), ColorAnterior = de, ColorNuevo = a, FechaUtc = T(s), Origen = OrigenDatos.Simulado });
        void Detector(string i, Orientacion o, int posicion, bool detecta, double s) =>
            bd.EventosSensor.Add(new EventoSensor { SensorId = Sensor(i, o, posicion), Detecta = detecta, FechaUtc = T(s), Origen = OrigenDatos.Simulado });
        void Amarillo(string i, MotivoFinVerde? motivo) =>
            bd.EventosFase.Add(new EventoFase
            {
                InterseccionId = bd.Intersecciones.Single(x => x.Codigo == i).Id, Fase = FaseControlador.Amarillo,
                Turno = TurnoControlador.Normal, MotivoFin = motivo, FechaUtc = T(30), Origen = OrigenDatos.Simulado,
            });

        // A·Norte: en rojo desde el inicio; pide paso a los 10 s y recibe verde a los 18 s → 8 s.
        Luz("A", Orientacion.Norte, ColorSemaforo.Amarillo, ColorSemaforo.Rojo, 0);
        Detector("A", Orientacion.Norte, 1, true, 10);
        Detector("A", Orientacion.Norte, 2, true, 12);
        Luz("A", Orientacion.Norte, ColorSemaforo.Rojo, ColorSemaforo.Verde, 18);
        Detector("A", Orientacion.Norte, 1, false, 30);
        Detector("A", Orientacion.Norte, 2, false, 30);
        // A·Sur: pide paso a los 20 s y se va a los 25 s sin recibir verde → no cuenta.
        Luz("A", Orientacion.Sur, ColorSemaforo.Verde, ColorSemaforo.Amarillo, 0);
        Luz("A", Orientacion.Sur, ColorSemaforo.Amarillo, ColorSemaforo.Rojo, 3);
        Detector("A", Orientacion.Sur, 1, true, 20);
        Detector("A", Orientacion.Sur, 1, false, 25);
        // B·Este: pide paso a los 5 s y recibe verde a los 9 s → 4 s.
        Luz("B", Orientacion.Este, ColorSemaforo.Amarillo, ColorSemaforo.Rojo, 0);
        Detector("B", Orientacion.Este, 3, true, 5);
        Luz("B", Orientacion.Este, ColorSemaforo.Rojo, ColorSemaforo.Verde, 9);
        // B·Oeste: sin un cambio de luz antes, su color no se conoce → no se mide.
        Detector("B", Orientacion.Oeste, 1, true, 1);
        Luz("B", Orientacion.Oeste, ColorSemaforo.Rojo, ColorSemaforo.Verde, 7);

        Amarillo("A", MotivoFinVerde.SinDemanda);
        Amarillo("A", MotivoFinVerde.SinDemanda);
        Amarillo("A", MotivoFinVerde.Maximo);
        Amarillo("A", null);
        Amarillo("B", MotivoFinVerde.Coordinacion);
        bd.EventosFase.Add(new EventoFase
        {
            InterseccionId = bd.Intersecciones.Single(x => x.Codigo == "A").Id, Fase = FaseControlador.Verde,
            Turno = TurnoControlador.Normal, FechaUtc = T(40), Origen = OrigenDatos.Simulado,
        });

        bd.SolicitudesEmergencia.Add(new SolicitudEmergencia
        {
            SolicitanteId = 1, TipoVehiculo = TipoVehiculoEmergencia.Ambulancia, Descripcion = "Prueba", AccesoId = Acceso("A", Orientacion.Norte),
            Estado = EstadoSolicitudEmergencia.Atendida, FechaRecepcionUtc = T(100), FechaVerdeUtc = T(105), FechaCierreUtc = T(115),
            Origen = OrigenDatos.Real,
        });
        bd.SolicitudesEmergencia.Add(new SolicitudEmergencia
        {
            SolicitanteId = 1, TipoVehiculo = TipoVehiculoEmergencia.Policia, Descripcion = "Pendiente", AccesoId = Acceso("B", Orientacion.Sur),
            Estado = EstadoSolicitudEmergencia.Pendiente, FechaRecepcionUtc = T(200), Origen = OrigenDatos.Simulado,
        });
        bd.SaveChanges();
        return bd;
    }
}
