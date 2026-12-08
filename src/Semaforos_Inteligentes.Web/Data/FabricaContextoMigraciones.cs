using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Semaforos_Inteligentes.Web.Data;

/// <summary>
/// La usan solo las herramientas de migraciones (dotnet ef y la Consola del
/// Administrador de paquetes) para crear el contexto sin arrancar la aplicación.
/// Crear una migración o generar un script NO se conecta a ninguna base de datos;
/// por eso el servidor de esta cadena es ficticio.
/// </summary>
public class FabricaContextoMigraciones : IDesignTimeDbContextFactory<SemaforosContext>
{
    public const string CadenaFicticia =
        "Server=SERVIDOR_FICTICIO;Database=SemaforosInteligentes;Trusted_Connection=True;TrustServerCertificate=True";

    public SemaforosContext CreateDbContext(string[] args)
    {
        var opciones = new DbContextOptionsBuilder<SemaforosContext>()
            .UseSqlServer(CadenaFicticia)
            .Options;
        return new SemaforosContext(opciones);
    }
}
