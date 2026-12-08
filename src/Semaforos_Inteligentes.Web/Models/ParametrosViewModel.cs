using Semaforos_Inteligentes.Web.Services.Parametros;

namespace Semaforos_Inteligentes.Web.Models;

/// <summary>Pantalla de parámetros (Administración, Fase 7C).</summary>
public class ParametrosViewModel
{
    public required IReadOnlyList<VistaParametro> Parametros { get; init; }

    /// <summary>Lo que escribió el administrador, si hubo errores (para no perderlo).</summary>
    public IReadOnlyDictionary<string, string?> Escritos { get; init; } = new Dictionary<string, string?>();

    public IReadOnlyList<string> Errores { get; init; } = [];

    public string Valor(VistaParametro parametro) =>
        Escritos.TryGetValue(parametro.Definicion.Clave, out string? escrito) && escrito is not null
            ? escrito
            : parametro.ValorFormulario;
}
