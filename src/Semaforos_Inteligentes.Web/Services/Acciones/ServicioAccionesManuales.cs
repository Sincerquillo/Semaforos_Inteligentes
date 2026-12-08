using Microsoft.EntityFrameworkCore;
using Semaforos_Inteligentes.Web.Data;
using Semaforos_Inteligentes.Web.Entities;
using Semaforos_Inteligentes.Web.Services.Arduino;
using Semaforos_Inteligentes.Web.Services.Arduino.Protocolo;
using Semaforos_Inteligentes.Web.Services.Estado;

namespace Semaforos_Inteligentes.Web.Services.Acciones;

public sealed record ResultadoAccionManual(ResultadoAccion Resultado, string Detalle);

/// <summary>
/// Turno manual pedido por un usuario (sección 8.4), en la intersección A o en la B. El
/// permiso lo comprueba el controlador web antes de llamar aquí. Este servicio:
/// <list type="number">
/// <item>registra la orden en AccionesManuales (usuario, acceso, motivo, estado previo y hora);</item>
/// <item>envía el comando "M,X" al controlador de esa intersección (Arduino o emulador
/// para A, el simulador para B) y espera su respuesta;</item>
/// <item>guarda el resultado.</item>
/// </list>
/// Si la orden no se puede registrar, no se envía: toda orden manual queda en el historial.
/// La seguridad de las luces (verde mínimo, amarillo, despeje, 5 s entre órdenes) la
/// garantiza el controlador.
/// </summary>
public sealed class ServicioAccionesManuales
{
    private readonly SemaforosContext _bd;
    private readonly IReadOnlyDictionary<string, IControladorInterseccion> _controladores;
    private readonly EstadoIntersecciones _estado;
    private readonly TimeProvider _reloj;

    public ServicioAccionesManuales(SemaforosContext bd, IEnumerable<IControladorInterseccion> controladores,
        EstadoIntersecciones estado, TimeProvider reloj)
    {
        _bd = bd;
        _controladores = controladores.ToDictionary(controlador => controlador.Interseccion);
        _estado = estado;
        _reloj = reloj;
    }

    /// <param name="interseccion">"A" o "B".</param>
    public async Task<ResultadoAccionManual> PedirTurnoManualAsync(int usuarioId, string interseccion, Orientacion acceso,
        string motivo, CancellationToken cancelacion)
    {
        if (!_controladores.TryGetValue(interseccion, out var controlador))
        {
            throw new ArgumentOutOfRangeException(nameof(interseccion), "La intersección debe ser A o B.");
        }
        var vista = interseccion == "B" ? _estado.ObtenerB() : _estado.ObtenerA();
        int accesoId = await _bd.Accesos
            .Where(a => a.Interseccion.Codigo == interseccion && a.Orientacion == acceso)
            .Select(a => a.Id)
            .SingleAsync(cancelacion);

        var accion = new AccionManual
        {
            UsuarioId = usuarioId,
            AccesoId = accesoId,
            Motivo = motivo.Trim(),
            EstadoPrevio = DescribirEstado(vista),
            Resultado = ResultadoAccion.SinRespuesta,
            DetalleResultado = "Orden registrada; esperando la respuesta del controlador.",
            FechaUtc = _reloj.GetUtcNow().UtcDateTime,
            Origen = interseccion == "B" ? OrigenDatos.Simulado
                : vista.Origen == nameof(OrigenDatos.Emulado) ? OrigenDatos.Emulado : OrigenDatos.Real,
        };
        _bd.AccionesManuales.Add(accion);
        await _bd.SaveChangesAsync(cancelacion);

        var respuesta = await controlador.EnviarAsync(ComandoControlador.TurnoManual(acceso), cancelacion);
        (accion.Resultado, accion.DetalleResultado) = respuesta.Estado switch
        {
            EstadoResultado.Aceptado => (ResultadoAccion.Aceptada, Recortar(respuesta.Mensaje)),
            EstadoResultado.Rechazado => (ResultadoAccion.Rechazada, Recortar(respuesta.Mensaje)),
            EstadoResultado.SinRespuesta => (ResultadoAccion.SinRespuesta, "El controlador no respondió a tiempo."),
            _ => (ResultadoAccion.Rechazada, "No hay conexión con el controlador: la orden no se envió."),
        };
        // El resultado se guarda aunque quien la pidió cierre la página.
        await _bd.SaveChangesAsync(CancellationToken.None);
        return new ResultadoAccionManual(accion.Resultado, accion.DetalleResultado);
    }

    /// <summary>Resumen del estado de la intersección cuando se pidió la orden (8.4, punto 4).</summary>
    public static string DescribirEstado(VistaInterseccion vista)
    {
        if (vista.Controlador is not { } c)
        {
            return Recortar($"Sin datos actualizados ({vista.Conexion}).", 500);
        }
        string luces = string.Join(", ", c.Accesos.Select(a => $"{a.Acceso} {a.Luz}"));
        string fila = c.Fila.Count == 0 ? "vacía" : string.Join(" ", c.Fila);
        string coordinacion = c.Coordinacion switch
        {
            { Corredor: true } => "; corredor Este-Oeste pedido",
            { Retenidos.Count: > 0 } r => $"; retenidos: {string.Join(" ", r.Retenidos)}",
            _ => "",
        };
        return Recortar(
            $"Fase {c.Fase}{(c.Activo is null ? "" : $" ({c.Activo})")}, turno {c.Turno}; luces: {luces}; fila: {fila}"
            + $"{coordinacion}; origen: {vista.Origen}.",
            500);
    }

    private static string Recortar(string texto, int largo = 200) => texto.Length <= largo ? texto : texto[..largo];
}
