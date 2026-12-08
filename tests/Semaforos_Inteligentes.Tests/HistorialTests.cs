using System.Net;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Semaforos_Inteligentes.Web.Entities;
using Semaforos_Inteligentes.Web.Services.Historial;

namespace Semaforos_Inteligentes.Tests;

// Fase 7C: pantalla Historial con la aplicación completa (base en memoria). Los eventos se
// siembran en la base con la hora actual, que es «hoy» en Santo Domingo.
public class HistorialTests
{
    [Theory]
    [InlineData("admin", true)]
    [InlineData("operador", true)]
    [InlineData("visor", true)]
    [InlineData("solicitante", false)]
    public async Task ElHistorialLoVenLosPerfilesQueCorresponde(string usuario, bool loVe)
    {
        await using var fabrica = new FabricaAplicacion();
        using var cliente = await fabrica.ClienteConSesionAsync(usuario);

        string mapa = await Sesion.PaginaAsync(cliente, "/");
        var respuesta = await cliente.GetAsync("/Historial", TestContext.Current.CancellationToken);

        Assert.Equal(loVe, mapa.Contains("id=\"menu-historial\""));
        Assert.Equal(loVe ? HttpStatusCode.OK : HttpStatusCode.Redirect, respuesta.StatusCode);
    }

    [Fact]
    public async Task MuestraLosEventosDeHoyDelMasRecienteAlMasAntiguo()
    {
        await using var fabrica = new FabricaAplicacion();
        using var cliente = await fabrica.ClienteConSesionAsync("operador");
        Sembrar(fabrica);

        string pagina = await Sesion.PaginaAsync(cliente, "/Historial");

        Assert.Contains("id=\"tabla-historial\"", pagina);
        Assert.Contains("Norte: rojo → verde", pagina);
        Assert.Contains("Turno manual para Este: «Prueba del historial»", pagina);
        Assert.Contains("Solicitud #1: Bomberos en Sur. Incendio en la esquina", pagina);
        Assert.Contains("Corredor activado: Los 6 sensores", pagina);
        Assert.Contains("Parámetro: VMAX (Verde máximo) (20 s → 25 s)", pagina);
        Assert.Contains("Inicio de sesión", pagina);   // el operador acaba de entrar
        // Lo más reciente primero: el cambio de luz (hace 10 s) va antes que el turno manual (hace 50 s).
        Assert.True(pagina.IndexOf("Norte: rojo → verde", StringComparison.Ordinal)
            < pagina.IndexOf("Turno manual para Este", StringComparison.Ordinal));
    }

    [Fact]
    public async Task LosFiltrosDeTipoEInterseccionLimitanLasFilas()
    {
        await using var fabrica = new FabricaAplicacion();
        using var cliente = await fabrica.ClienteConSesionAsync("visor");
        Sembrar(fabrica);

        string emergencias = await Sesion.PaginaAsync(cliente, "/Historial?tipo=Emergencias");
        string deB = await Sesion.PaginaAsync(cliente, "/Historial?interseccion=B");

        Assert.Contains("Solicitud #1", emergencias);
        Assert.DoesNotContain("Turno manual para", emergencias);
        Assert.DoesNotContain("Norte: rojo → verde", emergencias);

        Assert.Contains("Turno manual para Este", deB);              // la acción manual fue en B
        Assert.Contains("Corredor activado", deB);                    // el corredor es de A y de B
        Assert.DoesNotContain("Norte: rojo → verde", deB);           // el cambio de luz fue en A
        Assert.DoesNotContain("VMAX (Verde máximo)", deB);           // la configuración solo con «A y B»
        Assert.Contains("aparecen con «A y B»", deB);
    }

    [Fact]
    public async Task OtroDiaNoTieneLosEventosDeHoyYLosFiltrosInventadosSeIgnoran()
    {
        await using var fabrica = new FabricaAplicacion();
        using var cliente = await fabrica.ClienteConSesionAsync("admin");
        Sembrar(fabrica);

        string ayer = await Sesion.PaginaAsync(cliente, $"/Historial?dia={DateTime.UtcNow.AddDays(-3):yyyy-MM-dd}");
        string inventado = await Sesion.PaginaAsync(cliente, "/Historial?tipo=Lluvia&interseccion=C&dia=ayer");

        Assert.Contains("No hay eventos de ese tipo ese día.", ayer);
        Assert.Contains("Norte: rojo → verde", inventado);           // tipo «Todos», A y B, hoy
    }

    [Fact]
    public async Task ElCsvTieneLasMismasFilasConEncabezado()
    {
        await using var fabrica = new FabricaAplicacion();
        using var cliente = await fabrica.ClienteConSesionAsync("operador");
        Sembrar(fabrica);

        var respuesta = await cliente.GetAsync("/Historial/Csv?tipo=Acciones", TestContext.Current.CancellationToken);
        byte[] bytes = await respuesta.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken);
        string csv = Encoding.UTF8.GetString(bytes);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal("text/csv", respuesta.Content.Headers.ContentType?.MediaType);
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes[..3]);   // UTF-8 con BOM, para Excel
        string[] lineas = csv.TrimStart('﻿').Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("Hora,Intersección,Tipo,Evento,Usuario,Resultado", lineas[0]);
        Assert.Equal(2, lineas.Length);
        Assert.Contains(",B,Acciones manuales,Turno manual para Este: «Prueba del historial»,operador,\"Aceptada: Turno manual aceptado, sin cambios\"", lineas[1]);
    }

    [Fact]
    public void ElCsvProtegeLasComasLasComillasYLasFormulas()
    {
        var filas = new[]
        {
            new FilaHistorial(new DateTime(2026, 12, 6, 14, 0, 0, DateTimeKind.Utc), TipoHistorial.Acciones, "A",
                "Dijo \"hola\", y siguió", "=SUMA(A1)", "Aceptada"),
        };

        string csv = ServicioHistorial.Csv(filas);

        Assert.Equal("Hora,Intersección,Tipo,Evento,Usuario,Resultado\r\n"
            + "2026-12-06 10:00:00,A,Acciones manuales,\"Dijo \"\"hola\"\", y siguió\",'=SUMA(A1),Aceptada\r\n", csv);
    }

    // ------------------------------------------------------------------

    /// <summary>Un evento de cada tipo, con la hora de hoy (segundos antes de ahora, para no cruzar la medianoche).</summary>
    private static void Sembrar(FabricaAplicacion fabrica)
    {
        int admin = fabrica.IdDe("admin");
        int operador = fabrica.IdDe("operador");
        var ahora = DateTime.UtcNow;
        DateTime Hace(int segundos) => ahora.AddSeconds(-segundos);
        fabrica.EnBase(bd =>
        {
            int Acceso(string interseccion, Orientacion orientacion) =>
                bd.Accesos.Single(a => a.Interseccion.Codigo == interseccion && a.Orientacion == orientacion).Id;
            bd.CambiosSemaforo.Add(new CambioSemaforo
            {
                AccesoId = Acceso("A", Orientacion.Norte), ColorAnterior = ColorSemaforo.Rojo, ColorNuevo = ColorSemaforo.Verde,
                FechaUtc = Hace(10), Origen = OrigenDatos.Real,
            });
            bd.AccionesManuales.Add(new AccionManual
            {
                UsuarioId = operador, AccesoId = Acceso("B", Orientacion.Este), Motivo = "Prueba del historial", EstadoPrevio = "-",
                Resultado = ResultadoAccion.Aceptada, DetalleResultado = "Turno manual aceptado, sin cambios",
                FechaUtc = Hace(50), Origen = OrigenDatos.Simulado,
            });
            bd.SolicitudesEmergencia.Add(new SolicitudEmergencia
            {
                SolicitanteId = admin, TipoVehiculo = TipoVehiculoEmergencia.Bomberos, Descripcion = "Incendio en la esquina",
                AccesoId = Acceso("A", Orientacion.Sur), Estado = EstadoSolicitudEmergencia.Atendida,
                FechaRecepcionUtc = Hace(40), FechaVerdeUtc = Hace(34),
                FechaCierreUtc = Hace(24), Origen = OrigenDatos.Real,
            });
            bd.EventosCoordinacion.Add(new EventoCoordinacion
            {
                Tipo = TipoEventoCoordinacion.CorredorActivado, Motivo = "Los 6 sensores hacia el este llenos 4 s.",
                FechaUtc = Hace(30), Origen = OrigenDatos.Emulado,
            });
            bd.CambiosConfiguracion.Add(new CambioConfiguracion
            {
                Categoria = CategoriaCambio.Parametro, Elemento = "VMAX (Verde máximo)", ValorAnterior = "20 s", ValorNuevo = "25 s",
                Detalle = "A: aplicado. B: aplicado.", UsuarioId = admin, FechaUtc = Hace(20),
            });
            return bd.SaveChanges();
        });
    }
}
