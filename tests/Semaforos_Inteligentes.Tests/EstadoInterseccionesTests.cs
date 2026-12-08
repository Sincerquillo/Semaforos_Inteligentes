using Semaforos_Inteligentes.Web.Entities;
using Semaforos_Inteligentes.Web.Services.Arduino.Protocolo;
using Semaforos_Inteligentes.Web.Services.Estado;

namespace Semaforos_Inteligentes.Tests;

// El gemelo digital solo muestra lo que reporta el controlador, y nunca luces que
// podrían no ser reales (sección 3 de la especificación).
public class EstadoInterseccionesTests
{
    private static MensajeEstado EstadoEjemplo() =>
        (MensajeEstado)LectorMensajes.Interpretar(LineasFirmware.EstadoEjemplo, out _)!;

    private static (EstadoIntersecciones Estado, RelojFalso Reloj) Conectado()
    {
        var reloj = new RelojFalso();
        var estado = new EstadoIntersecciones(reloj);
        estado.MarcarConectando(OrigenDatos.Real, "COM4 a 115200 baudios");
        estado.MarcarConectado("COM4 a 115200 baudios");
        return (estado, reloj);
    }

    [Fact]
    public void AlArrancarNoHayDatosNiLuces()
    {
        var vista = new EstadoIntersecciones(new RelojFalso()).ObtenerA();

        Assert.Equal("Iniciando", vista.Conexion);
        Assert.False(vista.DatosActualizados);
        Assert.Null(vista.Controlador);
    }

    [Fact]
    public void ConDatosRecientesSeMuestraLoQueReportaElControlador()
    {
        var (estado, _) = Conectado();

        Assert.True(estado.Aplicar(EstadoEjemplo()));   // primer mensaje de la conexión
        var vista = estado.ObtenerA();

        Assert.True(vista.DatosActualizados);
        Assert.Equal("Real", vista.Origen);
        Assert.Equal("Verde", vista.Controlador!.Fase);
        Assert.Equal("Norte", vista.Controlador.Activo);
        Assert.Equal("Verde", vista.Controlador.Accesos[0].Luz);
        Assert.Equal(new[] { true, false, false }, vista.Controlador.Accesos[0].Sensores);
        Assert.Equal(new[] { "Sur", "Este" }, vista.Controlador.Fila);
    }

    [Fact]
    public void SiPasanMasDeTresSegundosSinMensajesNoSeMuestranLuces()
    {
        var (estado, reloj) = Conectado();
        estado.Aplicar(EstadoEjemplo());

        reloj.Avanzar(TimeSpan.FromSeconds(4));
        var vista = estado.ObtenerA();

        Assert.False(vista.DatosActualizados);
        Assert.Null(vista.Controlador);
        Assert.Contains("no actualizados", vista.Detalle);
    }

    [Fact]
    public void LosCambiosDeLuzSensorYFaseSeAplicanEnseguida()
    {
        var (estado, _) = Conectado();
        estado.Aplicar(EstadoEjemplo());

        estado.Aplicar(new MensajeLuz(12500, Orientacion.Norte, ColorSemaforo.Verde, ColorSemaforo.Amarillo));
        estado.Aplicar(new MensajeFase(12500, FaseControlador.Amarillo, Orientacion.Norte, TurnoControlador.Normal));
        estado.Aplicar(new MensajeSensor(12600, Orientacion.Este, 2, true));
        var controlador = estado.ObtenerA().Controlador!;

        Assert.Equal("Amarillo", controlador.Accesos[0].Luz);
        Assert.Equal("Amarillo", controlador.Fase);
        Assert.True(controlador.Accesos[2].Sensores[1]);
        Assert.Equal(1, controlador.Accesos[2].Ocupacion);
    }

    [Fact]
    public void AlPerderLaConexionSeDejaDeMostrarElEstado()
    {
        var (estado, _) = Conectado();
        estado.Aplicar(EstadoEjemplo());

        estado.MarcarSinConexion(EstadoConexion.SinConexion, "Se desconectó el USB.");
        var vista = estado.ObtenerA();

        Assert.Equal("SinConexion", vista.Conexion);
        Assert.Null(vista.Controlador);
        Assert.False(estado.ControladorListo);
    }

    [Fact]
    public void DespuesDeUnReinicioNoSeSuponeElEstadoAnterior()
    {
        var (estado, _) = Conectado();
        estado.Aplicar(EstadoEjemplo());

        estado.Aplicar(new MensajeInicio("Semaforo listo"));

        Assert.Null(estado.ObtenerA().Controlador);
    }
}
