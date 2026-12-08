using Microsoft.Extensions.Options;
using Semaforos_Inteligentes.Web.Entities;
using Semaforos_Inteligentes.Web.Services.Arduino;

namespace Semaforos_Inteligentes.Web.Services.Simulacion;

/// <summary>
/// Escenarios de prueba del tráfico simulado (sección 7.1). Se aplican siempre a la
/// intersección B y, solo mientras el emulador está activo, a la A. Nunca afectan al
/// Arduino: en la maqueta, los escenarios se arman con los carritos.
/// El escenario «Ambulancia» (Fase 7B) no está en esta lista porque no cambia el tráfico:
/// crea una solicitud de emergencia en B y exige el permiso de crear emergencias (PC-04).
/// Lo atiende AccionesController con <see cref="EscenariosTrafico.Ambulancia"/>.
/// </summary>
public enum EscenarioTrafico
{
    Normal,
    SinVehiculos,
    SolicitudesSimultaneas,
    CongestionEsteOeste,
    ViaReceptoraLlena,
}

/// <param name="LlegadasPorMinuto">Intensidad: vehículos por minuto en cada acceso, en promedio.</param>
public sealed record ConfiguracionTrafico(EscenarioTrafico Escenario, double LlegadasPorMinuto);

/// <summary>Configuración de la sección "Simulacion" de appsettings.json.</summary>
public class OpcionesSimulacion
{
    public const string Seccion = "Simulacion";

    /// <summary>Intensidad del tráfico de B al arrancar (escenario «Tránsito normal»).</summary>
    public double LlegadasPorMinutoB { get; set; } = 4;
}

public static class EscenariosTrafico
{
    /// <summary>
    /// Valor del formulario del escenario «Ambulancia» (7B-4): crea una solicitud de
    /// emergencia real en B, a nombre de quien lo elige. Solo el administrador.
    /// </summary>
    public const string Ambulancia = "Ambulancia";

    /// <summary>Intensidades que se pueden elegir: vehículos por minuto en cada acceso.</summary>
    public static readonly IReadOnlyList<(double Valor, string Nombre)> Intensidades =
        [(2, "Baja"), (4, "Media"), (8, "Alta"), (15, "Muy alta")];

    /// <summary>Llegadas a Este y Oeste en «Congestión Este–Oeste» (por minuto).</summary>
    public const double LlegadasCongestion = 30;

    /// <summary>Llegadas a la vía receptora en «Vía receptora llena» (por minuto).</summary>
    public const double LlegadasViaLlena = 60;

    public static string Nombre(EscenarioTrafico escenario) => escenario switch
    {
        EscenarioTrafico.Normal => "Tránsito normal",
        EscenarioTrafico.SinVehiculos => "Sin vehículos",
        EscenarioTrafico.SolicitudesSimultaneas => "Solicitudes simultáneas",
        EscenarioTrafico.CongestionEsteOeste => "Congestión Este–Oeste",
        EscenarioTrafico.ViaReceptoraLlena => "Vía receptora llena",
        _ => escenario.ToString(),
    };

    public static string Descripcion(EscenarioTrafico escenario, string interseccion) => escenario switch
    {
        EscenarioTrafico.Normal => "Llegan vehículos al azar a los cuatro accesos.",
        EscenarioTrafico.SinVehiculos => "Se sacan todos los vehículos y no llegan más: todo queda en rojo.",
        EscenarioTrafico.SolicitudesSimultaneas => "Llegan 2 vehículos a cada acceso a la vez; se atienden con la fila y el desempate.",
        EscenarioTrafico.CongestionEsteOeste => "Este y Oeste se llenan y siguen llegando muchos vehículos.",
        EscenarioTrafico.ViaReceptoraLlena =>
            $"El acceso {Nombre(AccesoReceptor(interseccion))} de {interseccion} (la vía receptora) se llena y sigue lleno.",
        _ => "",
    };

    /// <summary>Por ejemplo, «media (4 vehículos por minuto)».</summary>
    public static string NombreIntensidad(double llegadasPorMinuto) =>
        Intensidades.FirstOrDefault(i => i.Valor == llegadasPorMinuto).Nombre is { } nombre
            ? $"{nombre.ToLowerInvariant()} ({llegadasPorMinuto:0.#} vehículos por minuto)"
            : $"{llegadasPorMinuto:0.#} vehículos por minuto";

    public static bool EsIntensidadValida(double llegadasPorMinuto) => Intensidades.Any(i => i.Valor == llegadasPorMinuto);

    /// <summary>
    /// Acceso de cada intersección que recibe lo que llega de la otra por la vía
    /// compartida (PC-06: B está al este de A): el Oeste de B y el Este de A.
    /// </summary>
    public static Orientacion AccesoReceptor(string interseccion) =>
        interseccion == "B" ? Orientacion.Oeste : Orientacion.Este;

    public static string Nombre(Orientacion acceso) => acceso switch
    {
        Orientacion.Norte => "Norte",
        Orientacion.Sur => "Sur",
        Orientacion.Este => "Este",
        _ => "Oeste",
    };

    /// <summary>Aplica el escenario al generador: llegadas por acceso y, si corresponde, el arreglo inicial.</summary>
    public static void Aplicar(GeneradorTrafico generador, ConfiguracionTrafico configuracion, string interseccion)
    {
        double llegadas = configuracion.LlegadasPorMinuto;
        foreach (var acceso in Enum.GetValues<Orientacion>())
        {
            generador.CambiarLlegadas(acceso, llegadas);
        }

        switch (configuracion.Escenario)
        {
            case EscenarioTrafico.SinVehiculos:
                foreach (var acceso in Enum.GetValues<Orientacion>())
                {
                    generador.CambiarLlegadas(acceso, 0);
                }
                generador.Vaciar();
                break;

            case EscenarioTrafico.SolicitudesSimultaneas:
                generador.Vaciar();
                foreach (var acceso in Enum.GetValues<Orientacion>())
                {
                    generador.Llenar(acceso, 2);
                }
                break;

            case EscenarioTrafico.CongestionEsteOeste:
                foreach (var acceso in new[] { Orientacion.Este, Orientacion.Oeste })
                {
                    generador.CambiarLlegadas(acceso, LlegadasCongestion);
                    generador.Llenar(acceso, 4);
                }
                break;

            case EscenarioTrafico.ViaReceptoraLlena:
                var receptor = AccesoReceptor(interseccion);
                generador.CambiarLlegadas(receptor, LlegadasViaLlena);
                generador.Llenar(receptor, GeneradorTrafico.MaximoEnFila);
                break;
        }
    }
}

/// <summary>
/// Escenario e intensidad vigentes del tráfico simulado de cada intersección. Lo
/// cambian el administrador y el operador (PC-07); el simulador de B y el emulador de
/// A lo leen en cada vuelta y aplican los cambios. Cada cambio aumenta la versión.
/// </summary>
public sealed class ControlTrafico
{
    private readonly object _candado = new();
    private readonly IOptionsMonitor<OpcionesArduino> _arduino;
    private ConfiguracionTrafico _b;
    private ConfiguracionTrafico? _a;   // null = la del arranque del emulador (EmuladorLlegadasPorMinuto)
    private int _versionA;
    private int _versionB;

    public ControlTrafico(IOptionsMonitor<OpcionesArduino> arduino, IOptionsMonitor<OpcionesSimulacion> simulacion)
    {
        _arduino = arduino;
        _b = new ConfiguracionTrafico(EscenarioTrafico.Normal, Math.Max(0, simulacion.CurrentValue.LlegadasPorMinutoB));
    }

    /// <summary>Configuración vigente y su versión (0 = la del arranque, sin cambios).</summary>
    public (ConfiguracionTrafico Configuracion, int Version) Obtener(string interseccion)
    {
        lock (_candado)
        {
            return interseccion == "B"
                ? (_b, _versionB)
                : (_a ?? new ConfiguracionTrafico(EscenarioTrafico.Normal, _arduino.CurrentValue.EmuladorLlegadasPorMinuto), _versionA);
        }
    }

    /// <summary>Cambia la configuración y devuelve la anterior.</summary>
    public ConfiguracionTrafico Cambiar(string interseccion, ConfiguracionTrafico nueva)
    {
        lock (_candado)
        {
            var anterior = Obtener(interseccion).Configuracion;
            if (interseccion == "B")
            {
                _b = nueva;
                _versionB++;
            }
            else
            {
                _a = nueva;
                _versionA++;
            }
            return anterior;
        }
    }
}
