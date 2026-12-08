namespace Semaforos_Inteligentes.Web.Services.Estado;

// Datos que devuelve el endpoint JSON del estado (y que usará el gemelo digital).
// Los nombres de colores, fases y accesos van como texto ("Verde", "Norte"...).

/// <summary>Estado de una intersección tal como lo ve el servidor.</summary>
/// <param name="Interseccion">"A" o "B".</param>
/// <param name="Origen">Real (Arduino), Emulado o Simulado.</param>
/// <param name="Conexion">Iniciando, PuertoSinConfigurar, Conectando, Conectado o SinConexion.</param>
/// <param name="Detalle">Explicación para mostrar.</param>
/// <param name="DatosActualizados">
/// true solo si está conectado y el último mensaje llegó hace menos de 3 segundos.
/// Si es false, <paramref name="Controlador"/> es null: nunca se muestran luces que podrían no ser reales.
/// </param>
/// <param name="Vehiculos">
/// Solo en B: vehículos simulados que esperan en cada acceso (N, S, E, O). En A siempre
/// es null, porque el gemelo no dibuja vehículos inventados (sección 3).
/// </param>
/// <param name="Trafico">Escenario del tráfico simulado (B, o A con el emulador); null con el Arduino.</param>
public sealed record VistaInterseccion(
    string Interseccion,
    string Origen,
    string Conexion,
    string Detalle,
    bool DatosActualizados,
    DateTime? UltimoMensajeUtc,
    VistaControlador? Controlador,
    VistaParametros Parametros,
    long LineasDescartadas,
    IReadOnlyList<int>? Vehiculos = null,
    VistaTrafico? Trafico = null);

/// <param name="Coordinacion">
/// Corredor y retenciones que informa el controlador (Fase 6). Es null si el controlador
/// no envía esos campos: un firmware anterior a la Fase 6B.
/// </param>
public sealed record VistaControlador(
    string Fase,
    string? Activo,
    string Turno,
    long TiempoEnFaseMs,
    IReadOnlyList<VistaAcceso> Accesos,
    IReadOnlyList<string> Fila,
    string? Emergencia,
    string? Manual,
    VistaCoordinacionControlador? Coordinacion = null);

/// <param name="Sensores">S1, S2 y S3 (true = detecta).</param>
/// <param name="Ocupacion">Cuántos sensores detectan (0 a 3); no es una cuenta de vehículos.</param>
public sealed record VistaAcceso(string Acceso, string Luz, IReadOnlyList<bool> Sensores, int Ocupacion);

/// <param name="Corredor">El controlador tiene pedido el corredor Este–Oeste.</param>
/// <param name="Retenidos">Accesos que no pueden recibir verde por la coordinación.</param>
public sealed record VistaCoordinacionControlador(bool Corredor, IReadOnlyList<string> Retenidos);

/// <param name="Sincronizacion">
/// Pendiente, Sincronizados, Diferentes (el controlador tiene otros valores) o
/// SinBaseDeDatos (no se pudieron leer los guardados).
/// </param>
/// <param name="Vigentes">Tiempos que informó el controlador con "K", en milisegundos.</param>
public sealed record VistaParametros(string Sincronizacion, IReadOnlyDictionary<string, int>? Vigentes);

/// <summary>Un cambio de luz para el diagrama de tiempos (Fase 7).</summary>
/// <param name="Luz">Rojo, Amarillo o Verde; null = sin datos (sin conexión o después de un reinicio).</param>
public sealed record VistaCambioLuz(DateTime Utc, string Acceso, string? Luz);

/// <summary>Historia reciente de las luces de una intersección, para el diagrama de tiempos.</summary>
/// <param name="Iniciales">La luz de cada acceso (N, S, E, O) al empezar la ventana; null = sin datos.</param>
/// <param name="DatosActualizados">Si es false, desde <paramref name="UltimoMensajeUtc"/> no hay datos.</param>
public sealed record VistaLuces(
    string Interseccion,
    DateTime DesdeUtc,
    DateTime HastaUtc,
    bool DatosActualizados,
    DateTime? UltimoMensajeUtc,
    IReadOnlyList<string?> Iniciales,
    IReadOnlyList<VistaCambioLuz> Cambios);

/// <summary>GET /api/estado/luces: la historia reciente de A y de B.</summary>
public sealed record VistaLucesRecientes(VistaLuces A, VistaLuces B);

/// <param name="Escenario">Normal, SinVehiculos, SolicitudesSimultaneas, CongestionEsteOeste o ViaReceptoraLlena.</param>
/// <param name="LlegadasPorMinuto">Intensidad: vehículos por minuto en cada acceso.</param>
public sealed record VistaTrafico(string Escenario, string Nombre, string Descripcion, double LlegadasPorMinuto, string Intensidad);
