using Semaforos_Inteligentes.Web.Entities;
using Semaforos_Inteligentes.Web.Services.Arduino.Protocolo;

namespace Semaforos_Inteligentes.Tests;

// Pruebas del protocolo serial (secciones 5.5 y 5.6 de la especificación).
public class ProtocoloTests
{
    /// <summary>Líneas exactamente como las envía el firmware.</summary>
    public static TheoryData<string> LineasDelFirmware => new()
    {
        LineasFirmware.Inicio,
        LineasFirmware.EstadoEjemplo,
        LineasFirmware.EstadoReposo,
        "{\"tipo\":\"fase\",\"ms\":20150,\"fase\":\"VERDE\",\"activo\":\"N\",\"turno\":\"NORMAL\"}",
        "{\"tipo\":\"fase\",\"ms\":5800,\"fase\":\"REPOSO\",\"activo\":\"-\",\"turno\":\"NORMAL\"}",
        "{\"tipo\":\"luz\",\"ms\":26150,\"acceso\":\"N\",\"de\":\"V\",\"a\":\"A\"}",
        "{\"tipo\":\"sensor\",\"ms\":15230,\"acceso\":\"N\",\"sensor\":1,\"valor\":1}",
        "{\"tipo\":\"resp\",\"cmd\":\"M,E\",\"ok\":true,\"msg\":\"Turno manual aceptado\"}",
        "{\"tipo\":\"resp\",\"cmd\":\"M,X\",\"ok\":false,\"msg\":\"Formato: M,<N|S|E|O>\"}",
        "{\"tipo\":\"config\",\"VMIN\":6000,\"VMAX\":20000,\"EXT\":2000,\"AMA\":3000,\"DES\":1000,\"MAN\":8000,\"EMG\":10000}",
    };

    [Theory]
    [MemberData(nameof(LineasDelFirmware))]
    public void CadaLineaDelFirmwareSeLeeYSeEscribeIgual(string linea)
    {
        var mensaje = LectorMensajes.Interpretar(linea, out string? error);

        Assert.NotNull(mensaje);
        Assert.Null(error);
        Assert.Equal(linea, EscritorMensajes.AJson(mensaje));
    }

    [Fact]
    public void ElEstadoSeInterpretaCampoPorCampo()
    {
        var estado = Assert.IsType<MensajeEstado>(LectorMensajes.Interpretar(LineasFirmware.EstadoEjemplo, out _));

        Assert.Equal(12000, estado.Ms);
        Assert.Equal(FaseControlador.Verde, estado.Fase);
        Assert.Equal(Orientacion.Norte, estado.Activo);
        Assert.Equal(TurnoControlador.Normal, estado.Turno);
        Assert.Equal(3200, estado.T);
        Assert.Equal(new[] { ColorSemaforo.Verde, ColorSemaforo.Rojo, ColorSemaforo.Rojo, ColorSemaforo.Rojo }, estado.Luces);
        Assert.Equal(new[] { true, false, false }, estado.Sensores[0]);
        Assert.Equal(new[] { 1, 0, 0, 0 }, estado.Ocupacion);
        Assert.Equal(new[] { Orientacion.Sur, Orientacion.Este }, estado.Fila);
        Assert.Null(estado.Emergencia);
        Assert.Null(estado.Manual);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Semaforo listo")]
    [InlineData("{\"tipo\":\"luz\",\"ms\":1")]
    [InlineData("{\"tipo\":\"otro\"}")]
    [InlineData("{\"tipo\":\"luz\",\"ms\":1,\"acceso\":\"X\",\"de\":\"V\",\"a\":\"A\"}")]
    [InlineData("{\"tipo\":\"sensor\",\"ms\":1,\"acceso\":\"N\",\"sensor\":4,\"valor\":1}")]
    [InlineData("{\"tipo\":\"fase\",\"ms\":1,\"fase\":\"ROJO\",\"activo\":\"-\",\"turno\":\"NORMAL\"}")]
    [InlineData("{\"tipo\":\"estado\",\"ms\":1,\"fase\":\"REPOSO\",\"activo\":\"-\",\"turno\":\"NORMAL\",\"t\":0,\"luces\":\"RRR\",\"sensores\":[\"000\",\"000\",\"000\",\"000\"],\"ocup\":[0,0,0,0],\"fila\":\"\",\"emerg\":\"-\",\"manual\":\"-\"}")]
    public void LasLineasInvalidasSeDescartan(string linea)
    {
        Assert.Null(LectorMensajes.Interpretar(linea, out string? error));
        Assert.False(string.IsNullOrEmpty(error));
    }

    [Fact]
    public void LosComandosTienenElTextoExactoDelProtocolo()
    {
        Assert.Equal("?", ComandoControlador.PedirEstado().Texto);
        Assert.Equal("K", ComandoControlador.PedirConfiguracion().Texto);
        Assert.Equal("M,N", ComandoControlador.TurnoManual(Orientacion.Norte).Texto);
        Assert.Equal("E,O", ComandoControlador.Emergencia(Orientacion.Oeste).Texto);
        Assert.Equal("C", ComandoControlador.CancelarEmergencia().Texto);
        Assert.Equal("T,VMAX,15000", ComandoControlador.CambiarTiempo(ParametroTiempo.VMAX, 15000).Texto);
        // Fase 6: coordinación (corredor y retención).
        Assert.Equal("X,1,-", ComandoControlador.Coordinacion(true, []).Texto);
        Assert.Equal("X,0,-", ComandoControlador.Coordinacion(false, []).Texto);
        Assert.Equal("X,0,O", ComandoControlador.Coordinacion(false, [Orientacion.Oeste]).Texto);
        Assert.Equal("X,0,NO", ComandoControlador.Coordinacion(false, [Orientacion.Oeste, Orientacion.Norte]).Texto);
    }

    [Fact]
    public void ElComandoXNoCombinaElCorredorConRetenciones()
    {
        Assert.Throws<ArgumentException>(() => ComandoControlador.Coordinacion(true, [Orientacion.Este]));
    }

    // ------------------------------------------------------------------
    // Fase 6: campos de coordinación (el firmware los agrega en la Fase 6B)
    // ------------------------------------------------------------------

    private const string EstadoConCorredor =
        "{\"tipo\":\"estado\",\"ms\":12000,\"fase\":\"VERDE\",\"activo\":\"-\",\"turno\":\"CORREDOR\",\"t\":3200," +
        "\"luces\":\"RRVV\",\"sensores\":[\"000\",\"000\",\"111\",\"110\"],\"ocup\":[0,0,3,2],\"fila\":\"\",\"emerg\":\"-\",\"manual\":\"-\"," +
        "\"corr\":1,\"ret\":\"\"}";

    private const string EstadoConRetencion =
        "{\"tipo\":\"estado\",\"ms\":5800,\"fase\":\"REPOSO\",\"activo\":\"-\",\"turno\":\"NORMAL\",\"t\":0," +
        "\"luces\":\"RRRR\",\"sensores\":[\"000\",\"000\",\"000\",\"100\"],\"ocup\":[0,0,0,1],\"fila\":\"O\",\"emerg\":\"-\",\"manual\":\"-\"," +
        "\"corr\":0,\"ret\":\"O\"}";

    /// <summary>Líneas con la coordinación y el motivo del fin del verde, como las envían el firmware 6B y el motor en C#.</summary>
    public static TheoryData<string> LineasConCoordinacion => new()
    {
        EstadoConCorredor,
        EstadoConRetencion,
        "{\"tipo\":\"fase\",\"ms\":15800,\"fase\":\"VERDE\",\"activo\":\"-\",\"turno\":\"CORREDOR\"}",
        "{\"tipo\":\"fase\",\"ms\":20150,\"fase\":\"AMARILLO\",\"activo\":\"-\",\"turno\":\"CORREDOR\",\"fin\":\"COORDINACION\"}",
        "{\"tipo\":\"fase\",\"ms\":16150,\"fase\":\"AMARILLO\",\"activo\":\"N\",\"turno\":\"NORMAL\",\"fin\":\"SIN_DEMANDA\"}",
        "{\"tipo\":\"resp\",\"cmd\":\"X,1,-\",\"ok\":true,\"msg\":\"Coordinacion aplicada\"}",
        "{\"tipo\":\"resp\",\"cmd\":\"X,1,O\",\"ok\":false,\"msg\":\"El corredor no se combina con retenciones\"}",
        "{\"tipo\":\"resp\",\"cmd\":\"M,O\",\"ok\":false,\"msg\":\"Acceso O retenido por coordinacion\"}",
    };

    [Theory]
    [InlineData("SIN_DEMANDA", MotivoFinVerde.SinDemanda)]
    [InlineData("MAXIMO", MotivoFinVerde.Maximo)]
    [InlineData("MANUAL", MotivoFinVerde.Manual)]
    [InlineData("EMERGENCIA", MotivoFinVerde.Emergencia)]
    [InlineData("COORDINACION", MotivoFinVerde.Coordinacion)]
    public void ElMotivoDelFinDelVerdeSeInterpreta(string nombre, MotivoFinVerde motivo)
    {
        string linea = $"{{\"tipo\":\"fase\",\"ms\":16150,\"fase\":\"AMARILLO\",\"activo\":\"N\",\"turno\":\"NORMAL\",\"fin\":\"{nombre}\"}}";

        var fase = Assert.IsType<MensajeFase>(LectorMensajes.Interpretar(linea, out _));

        Assert.Equal(motivo, fase.Fin);
        Assert.Equal(linea, EscritorMensajes.AJson(fase));
    }

    [Fact]
    public void UnAmarilloSinFinSeAcepta()
    {
        // Firmware anterior a la Fase 6B: el amarillo todavía no traía "fin".
        var fase = Assert.IsType<MensajeFase>(LectorMensajes.Interpretar(
            "{\"tipo\":\"fase\",\"ms\":16150,\"fase\":\"AMARILLO\",\"activo\":\"N\",\"turno\":\"NORMAL\"}", out _));

        Assert.Null(fase.Fin);
    }

    [Fact]
    public void UnMotivoDeFinDesconocidoSeDescarta()
    {
        Assert.Null(LectorMensajes.Interpretar(
            "{\"tipo\":\"fase\",\"ms\":16150,\"fase\":\"AMARILLO\",\"activo\":\"N\",\"turno\":\"NORMAL\",\"fin\":\"OTRO\"}", out string? error));
        Assert.False(string.IsNullOrEmpty(error));
    }

    [Theory]
    [MemberData(nameof(LineasConCoordinacion))]
    public void LasLineasConCoordinacionSeLeenYSeEscribenIgual(string linea)
    {
        var mensaje = LectorMensajes.Interpretar(linea, out string? error);

        Assert.NotNull(mensaje);
        Assert.Null(error);
        Assert.Equal(linea, EscritorMensajes.AJson(mensaje));
    }

    [Fact]
    public void LaCoordinacionDelEstadoSeInterpreta()
    {
        var retencion = Assert.IsType<MensajeEstado>(LectorMensajes.Interpretar(EstadoConRetencion, out _));
        var corredor = Assert.IsType<MensajeEstado>(LectorMensajes.Interpretar(EstadoConCorredor, out _));

        Assert.False(retencion.Coordinacion!.Corredor);
        Assert.Equal(new[] { Orientacion.Oeste }, retencion.Coordinacion.Retenidos);
        Assert.True(corredor.Coordinacion!.Corredor);
        Assert.Equal(TurnoControlador.Corredor, corredor.Turno);
        Assert.Null(corredor.Activo);   // en el corredor, Este y Oeste: "activo" es "-"
    }

    [Fact]
    public void UnEstadoSinCoordinacionSeAcepta()
    {
        // Firmware anterior a la Fase 6B (por ejemplo, si todavía no se cargó el nuevo).
        var estado = Assert.IsType<MensajeEstado>(LectorMensajes.Interpretar(LineasFirmware.EstadoEjemplo, out _));

        Assert.Null(estado.Coordinacion);   // = ese controlador todavía no acepta el comando X
    }

    [Theory]
    [InlineData("\"corr\":1")]                 // corr sin ret
    [InlineData("\"ret\":\"O\"")]              // ret sin corr
    [InlineData("\"corr\":2,\"ret\":\"\"")]
    [InlineData("\"corr\":0,\"ret\":\"OO\"")]
    [InlineData("\"corr\":0,\"ret\":\"X\"")]
    public void UnaCoordinacionMalFormadaSeDescarta(string campos)
    {
        string linea = LineasFirmware.EstadoReposo[..^1] + "," + campos + "}";

        Assert.Null(LectorMensajes.Interpretar(linea, out string? error));
        Assert.False(string.IsNullOrEmpty(error));
    }

    [Theory]
    [InlineData(ParametroTiempo.AMA, 1999)]
    [InlineData(ParametroTiempo.DES, 0)]
    [InlineData(ParametroTiempo.VMAX, 120001)]
    public void ElComandoTRechazaValoresFueraDeLosLimites(ParametroTiempo parametro, int valor)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ComandoControlador.CambiarTiempo(parametro, valor));
    }

    [Fact]
    public void CadaComandoReconoceSuRespuesta()
    {
        var manual = ComandoControlador.TurnoManual(Orientacion.Este);

        Assert.True(manual.EsRespuesta(new MensajeRespuesta("M,E", false, "Sin vehiculos detectados en E")));
        Assert.False(manual.EsRespuesta(new MensajeRespuesta("M,N", true, "Turno manual aceptado")));
        Assert.True(ComandoControlador.PedirConfiguracion().EsRespuesta(new MensajeConfiguracion(new Dictionary<string, int>())));
        Assert.False(ComandoControlador.PedirConfiguracion().EsRespuesta(new MensajeInicio("Semaforo listo")));
    }
}
