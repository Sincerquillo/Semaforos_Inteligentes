using Microsoft.Extensions.Configuration;
using Semaforos_Inteligentes.Web.Services.Arduino;

namespace Semaforos_Inteligentes.Tests;

// Pruebas de la configuración de la conexión con el Arduino.
public class OpcionesArduinoTests
{
    [Fact]
    public void LosValoresPorDefectoCoincidenConElFirmware()
    {
        var opciones = new OpcionesArduino();

        Assert.Equal("", opciones.Puerto);
        Assert.Equal(115200, opciones.Baudios);
        Assert.False(opciones.UsarEmulador);
    }

    [Fact]
    public void SeLeenDeLaSeccionArduino()
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Arduino:Puerto"] = "COM4",
                ["Arduino:Baudios"] = "9600",
                ["Arduino:UsarEmulador"] = "true",
            })
            .Build();

        var opciones = configuracion.GetSection(OpcionesArduino.Seccion).Get<OpcionesArduino>();

        Assert.NotNull(opciones);
        Assert.Equal("COM4", opciones.Puerto);
        Assert.Equal(9600, opciones.Baudios);
        Assert.True(opciones.UsarEmulador);
    }
}
