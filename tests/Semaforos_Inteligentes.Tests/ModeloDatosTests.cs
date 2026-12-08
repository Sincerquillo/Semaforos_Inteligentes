using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Semaforos_Inteligentes.Web.Data;
using Semaforos_Inteligentes.Web.Entities;

namespace Semaforos_Inteligentes.Tests;

// Pruebas del modelo de datos y de los scripts SQL. Ninguna se conecta a una
// base de datos: usan la misma fábrica que las herramientas de migraciones.
public class ModeloDatosTests
{
    private const string MarcaInicio = "-- ===== Inicio del script generado por Entity Framework Core =====";
    private const string MarcaFin = "-- ===== Fin del script generado por Entity Framework Core =====";

    [Fact]
    public void LosDatosDeReferenciaEstanCompletos()
    {
        using var contexto = CrearContexto();

        Assert.Equal(2, DatosDeReferencia<Interseccion>(contexto).Count);
        Assert.Equal(8, DatosDeReferencia<Acceso>(contexto).Count);
        Assert.Equal(24, DatosDeReferencia<Sensor>(contexto).Count);
        Assert.Equal(12, DatosDeReferencia<Parametro>(contexto).Count);   // 8 de la Fase 3 y 4 de la coordinación (Fase 6)
        // El primer administrador no va en las migraciones: nunca hay contraseñas en el repositorio.
        Assert.Empty(DatosDeReferencia<Usuario>(contexto));
    }

    [Fact]
    public void CadaAccesoTieneSusTresSensores()
    {
        using var contexto = CrearContexto();
        var sensores = DatosDeReferencia<Sensor>(contexto);

        for (int acceso = 1; acceso <= 8; acceso++)
        {
            var posiciones = sensores
                .Where(sensor => (int)sensor["AccesoId"]! == acceso)
                .Select(sensor => (byte)sensor["Posicion"]!)
                .Order();
            Assert.Equal(new byte[] { 1, 2, 3 }, posiciones);
        }
    }

    [Fact]
    public void LosTiemposPorDefectoSonLosDelFirmware()
    {
        using var contexto = CrearContexto();
        var valores = DatosDeReferencia<Parametro>(contexto)
            .ToDictionary(parametro => (string)parametro["Clave"]!, parametro => (string)parametro["Valor"]!);

        // Sección 5.4 de la especificación y valores del firmware.
        Assert.Equal("6000", valores["VMIN"]);
        Assert.Equal("20000", valores["VMAX"]);
        Assert.Equal("2000", valores["EXT"]);
        Assert.Equal("3000", valores["AMA"]);
        Assert.Equal("1000", valores["DES"]);
        Assert.Equal("8000", valores["MAN"]);
        Assert.Equal("10000", valores["EMG"]);
        Assert.Equal("NSEO", valores["DESEMPATE"]);
    }

    [Fact]
    public void LosParametrosDeCoordinacionSonLosQueConfirmoElEquipo()
    {
        using var contexto = CrearContexto();
        var valores = DatosDeReferencia<Parametro>(contexto)
            .ToDictionary(parametro => (string)parametro["Clave"]!, parametro => (string)parametro["Valor"]!);

        // Respuestas del 2026-12-05 (Fase 6).
        Assert.Equal("4000", valores["CORACT"]);    // 6 sensores de un sentido llenos 4 s
        Assert.Equal("35000", valores["CORMAX"]);   // PC-02
        Assert.Equal("3000", valores["SATUR"]);     // vía llena: 3 sensores durante 3 s (PC-05)
        Assert.Equal("20000", valores["RETMAX"]);   // retención máxima (PC-05)
        Assert.Equal(Web.Services.Coordinacion.ParametrosCoordinacion.PorDefecto,
            Web.Services.Coordinacion.ParametrosCoordinacion.Desde(valores));
    }

    [Fact]
    public void NoHayCambiosDelModeloSinMigracion()
    {
        using var contexto = CrearContexto();

        Assert.False(contexto.Database.HasPendingModelChanges(),
            "Las entidades cambiaron y falta una migración (ver database/README.md).");
    }

    [Fact]
    public void LosScriptsSqlEstanAlDia()
    {
        using var contexto = CrearContexto();
        var migrador = contexto.GetService<IMigrator>();
        var migraciones = contexto.Database.GetMigrations().ToList();
        string carpeta = Path.Combine(CarpetaRaiz(), "database", "scripts");

        Assert.NotEmpty(migraciones);
        string desde = Migration.InitialDatabase;
        for (int i = 0; i < migraciones.Count; i++)
        {
            string archivo = Path.Combine(carpeta, ScriptsBaseDatos.NombreArchivo(i, migraciones[i]));
            Assert.True(File.Exists(archivo), $"Falta {archivo}: ejecuten database/generar-scripts.ps1.");

            string esperado = migrador.GenerateScript(desde, migraciones[i], MigrationsSqlGenerationOptions.Idempotent);
            string real = ParteGenerada(File.ReadAllText(archivo));
            Assert.True(Normalizar(esperado) == Normalizar(real),
                $"{archivo} no coincide con la migración: ejecuten database/generar-scripts.ps1.");
            desde = migraciones[i];
        }
    }

    private static SemaforosContext CrearContexto() => new FabricaContextoMigraciones().CreateDbContext([]);

    private static List<IDictionary<string, object?>> DatosDeReferencia<T>(SemaforosContext contexto)
    {
        IModel modelo = contexto.GetService<IDesignTimeModel>().Model;
        return modelo.FindEntityType(typeof(T))!.GetSeedData().ToList();
    }

    // Lo que está entre las marcas de inicio y fin (sin el encabezado ni la protección).
    private static string ParteGenerada(string script)
    {
        int inicio = script.IndexOf(MarcaInicio, StringComparison.Ordinal);
        int fin = script.IndexOf(MarcaFin, StringComparison.Ordinal);
        Assert.True(inicio >= 0 && fin > inicio, "El script no tiene las marcas de inicio y fin.");
        return script[(inicio + MarcaInicio.Length)..fin];
    }

    private static string Normalizar(string texto) => texto.Replace("\r\n", "\n").Trim();

    private static string CarpetaRaiz()
    {
        var carpeta = new DirectoryInfo(AppContext.BaseDirectory);
        while (carpeta != null && !File.Exists(Path.Combine(carpeta.FullName, "Semaforos_Inteligentes.slnx")))
        {
            carpeta = carpeta.Parent;
        }
        return carpeta?.FullName ?? throw new InvalidOperationException("No se encontró la carpeta raíz del proyecto.");
    }
}
