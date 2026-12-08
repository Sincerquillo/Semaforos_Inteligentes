using Semaforos_Inteligentes.Web.Entities;

namespace Semaforos_Inteligentes.Web.Services.Simulacion;

/// <summary>
/// Tráfico simulado sencillo para la intersección B y para el emulador de A: los
/// vehículos llegan al azar a cada acceso, esperan en fila mientras el semáforo no
/// está en verde y cruzan de a uno cuando está en verde.
///
/// Los sensores se ocupan según la fila: S1 con 1 vehículo o más, S2 con 2 o más
/// y S3 con 3 o más. Es una aproximación: no cuenta vehículos reales.
/// </summary>
public sealed class GeneradorTrafico
{
    /// <summary>Tiempo que tarda en cruzar cada vehículo cuando hay verde.</summary>
    public const int MsPorVehiculo = 2000;

    /// <summary>El primer vehículo tarda esto en arrancar al ponerse el verde.</summary>
    public const int MsArranque = 1000;

    public const int MaximoEnFila = 6;

    private readonly Random _azar;
    private readonly double[] _llegadasPorSegundo = new double[4];
    private readonly int[] _enFila = new int[4];
    private readonly long[] _proximaSalida = new long[4];
    private long _ultimaVez = -1;

    /// <param name="llegadasPorMinuto">Vehículos que llegan, en promedio, a cada acceso por minuto. 0 = ninguno.</param>
    /// <param name="semilla">Para repetir la misma secuencia en las pruebas.</param>
    public GeneradorTrafico(double llegadasPorMinuto, int? semilla = null)
    {
        foreach (var acceso in Enum.GetValues<Orientacion>())
        {
            CambiarLlegadas(acceso, llegadasPorMinuto);
        }
        _azar = semilla is null ? new Random() : new Random(semilla.Value);
    }

    public int VehiculosEnFila(Orientacion acceso) => _enFila[(int)acceso];

    /// <summary>Vehículos esperando en cada acceso, en el orden N, S, E, O.</summary>
    public IReadOnlyList<int> Vehiculos => _enFila.ToArray();

    /// <summary>Vehículos por minuto que llegan al acceso, en promedio (0 = ninguno).</summary>
    public void CambiarLlegadas(Orientacion acceso, double llegadasPorMinuto)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(llegadasPorMinuto);
        _llegadasPorSegundo[(int)acceso] = llegadasPorMinuto / 60.0;
    }

    /// <summary>Agrega un vehículo a un acceso (por ejemplo, para preparar un escenario).</summary>
    public void AgregarVehiculo(Orientacion acceso)
    {
        int a = (int)acceso;
        _enFila[a] = Math.Min(MaximoEnFila, _enFila[a] + 1);
    }

    /// <summary>Deja al menos esa cantidad de vehículos esperando en el acceso.</summary>
    public void Llenar(Orientacion acceso, int cantidad)
    {
        int a = (int)acceso;
        _enFila[a] = Math.Max(_enFila[a], Math.Min(MaximoEnFila, cantidad));
    }

    /// <summary>Saca todos los vehículos (escenario «Sin vehículos»).</summary>
    public void Vaciar()
    {
        Array.Clear(_enFila);
        Array.Clear(_proximaSalida);
    }

    /// <summary>¿Hay un vehículo sobre el sensor (1 = S1, 2 = S2, 3 = S3) del acceso?</summary>
    public bool HayVehiculo(Orientacion acceso, int sensor) => _enFila[(int)acceso] >= sensor;

    /// <summary>Avanza la simulación hasta "ahora" (milisegundos), según el color de cada semáforo (N, S, E, O).</summary>
    public void Avanzar(long ahora, IReadOnlyList<ColorSemaforo> luces)
    {
        if (_ultimaVez < 0)
        {
            _ultimaVez = ahora;
            return;
        }
        double segundos = (ahora - _ultimaVez) / 1000.0;
        _ultimaVez = ahora;

        for (int a = 0; a < 4; a++)
        {
            // Llegadas al azar (probabilidad proporcional al tiempo transcurrido).
            if (_enFila[a] < MaximoEnFila && _azar.NextDouble() < _llegadasPorSegundo[a] * segundos)
            {
                _enFila[a]++;
            }

            // Salidas: solo con verde, de a una.
            if (luces[a] != ColorSemaforo.Verde || _enFila[a] == 0)
            {
                _proximaSalida[a] = 0;
            }
            else if (_proximaSalida[a] == 0)
            {
                _proximaSalida[a] = ahora + MsArranque;
            }
            else if (ahora >= _proximaSalida[a])
            {
                _enFila[a]--;
                _proximaSalida[a] = _enFila[a] > 0 ? ahora + MsPorVehiculo : 0;
            }
        }
    }
}
