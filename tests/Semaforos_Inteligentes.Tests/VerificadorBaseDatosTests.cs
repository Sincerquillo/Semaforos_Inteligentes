using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Semaforos_Inteligentes.Web.Data;
using Semaforos_Inteligentes.Web.Services.BaseDatos;

namespace Semaforos_Inteligentes.Tests;

// Antes se probaba desde la página de inicio; desde la Fase 5 esa página exige sesión
// (y las pruebas usan una base en memoria), así que el verificador se prueba aparte.
public class VerificadorBaseDatosTests
{
    [Fact]
    public async Task SinServidorLoDiceSinMostrarLaCadenaDeConexion()
    {
        // 127.0.0.1, puerto 1: ahí no hay ningún SQL Server, así que la conexión falla enseguida.
        var opciones = new DbContextOptionsBuilder<SemaforosContext>().UseSqlServer(FabricaAplicacion.CadenaSinServidor).Options;
        using var bd = new SemaforosContext(opciones);
        var verificador = new VerificadorBaseDatos(bd, NullLogger<VerificadorBaseDatos>.Instance);

        var estado = await verificador.RevisarAsync(TestContext.Current.CancellationToken);

        Assert.False(estado.Conectada);
        Assert.StartsWith("No se pudo", estado.Mensaje);
        Assert.DoesNotContain("127.0.0.1", estado.Mensaje);
        Assert.Empty(estado.ScriptsPendientes);
    }
}
