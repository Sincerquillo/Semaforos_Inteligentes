using Microsoft.EntityFrameworkCore;
using Semaforos_Inteligentes.Web.Data;
using Semaforos_Inteligentes.Web.Models;

namespace Semaforos_Inteligentes.Web.Services.BaseDatos;

/// <summary>
/// Revisa si la aplicación llega a la base de datos y si ya se ejecutaron todos los
/// scripts de database/scripts. Solo lee: nunca crea ni modifica tablas.
/// </summary>
public class VerificadorBaseDatos
{
    private static readonly TimeSpan TiempoMaximo = TimeSpan.FromSeconds(5);

    private readonly SemaforosContext _contexto;
    private readonly ILogger<VerificadorBaseDatos> _registro;

    public VerificadorBaseDatos(SemaforosContext contexto, ILogger<VerificadorBaseDatos> registro)
    {
        _contexto = contexto;
        _registro = registro;
    }

    public async Task<EstadoBaseDatos> RevisarAsync(CancellationToken cancelacion)
    {
        // Si el servidor no responde, no se espera más de 5 segundos.
        using var limite = CancellationTokenSource.CreateLinkedTokenSource(cancelacion);
        limite.CancelAfter(TiempoMaximo);

        try
        {
            if (!await _contexto.Database.CanConnectAsync(limite.Token))
            {
                return new EstadoBaseDatos
                {
                    Mensaje = "No se pudo conectar con la base de datos. Revisen la cadena de conexión (database/README.md).",
                };
            }

            // Cada migración tiene su script; los que no figuran como aplicados faltan.
            var migraciones = _contexto.Database.GetMigrations().ToList();
            var aplicadas = (await _contexto.Database.GetAppliedMigrationsAsync(limite.Token)).ToHashSet();
            var pendientes = migraciones
                .Select((id, posicion) => (id, posicion))
                .Where(migracion => !aplicadas.Contains(migracion.id))
                .Select(migracion => ScriptsBaseDatos.NombreArchivo(migracion.posicion, migracion.id))
                .ToList();

            if (pendientes.Count > 0)
            {
                return new EstadoBaseDatos
                {
                    Conectada = true,
                    ScriptsPendientes = pendientes,
                    Mensaje = "Conectada, pero faltan scripts por ejecutar.",
                };
            }

            return new EstadoBaseDatos
            {
                Conectada = true,
                Intersecciones = await _contexto.Intersecciones.CountAsync(limite.Token),
                Accesos = await _contexto.Accesos.CountAsync(limite.Token),
                Sensores = await _contexto.Sensores.CountAsync(limite.Token),
                Parametros = await _contexto.Parametros.CountAsync(limite.Token),
                Mensaje = "Conectada y al día.",
            };
        }
        catch (Exception ex) when (!cancelacion.IsCancellationRequested)
        {
            // El detalle (que puede incluir el nombre del servidor) va solo al registro.
            _registro.LogWarning(ex, "No se pudo revisar la base de datos.");
            return new EstadoBaseDatos
            {
                Mensaje = "No se pudo revisar la base de datos. El detalle está en el registro de la aplicación.",
            };
        }
    }
}
