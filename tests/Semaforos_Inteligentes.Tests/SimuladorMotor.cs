using System.Text.Json;
using Semaforos_Inteligentes.Web.Entities;
using Semaforos_Inteligentes.Web.Services.Arduino.Protocolo;
using Semaforos_Inteligentes.Web.Services.Motor;

namespace Semaforos_Inteligentes.Tests;

/// <summary>
/// Corre el motor milisegundo a milisegundo y revisa en cada paso las reglas de
/// seguridad, igual que el simulador del firmware (docs/referencias/simulador-firmware).
/// El motor arranca en el ms 4800, lo que dura la prueba de luces del Arduino, para
/// que los tiempos esperados sean los mismos.
/// </summary>
internal sealed class SimuladorMotor
{
    public const long Arranque = 4800;

    private readonly Queue<string> _comandos = new();
    private readonly long[] _inicioAmarillo = new long[4];
    private long _ultimoRojo;

    public SimuladorMotor(Action<SimuladorMotor>? antesDeIniciar = null)
    {
        antesDeIniciar?.Invoke(this);
        Ahora = Arranque;
        Motor.Iniciar(Ahora);
        _ultimoRojo = Ahora;
        Recoger();
    }

    public MotorInterseccion Motor { get; } = new();
    public long Ahora { get; private set; }
    public List<(long Ms, MensajeControlador Mensaje)> Mensajes { get; } = [];
    public List<string> Fallas { get; } = [];

    public void Vehiculo(char acceso, int sensor, bool presente) =>
        Motor.EstablecerPresencia(CodigosProtocolo.Acceso(acceso), sensor, presente);

    /// <summary>El comando se procesa al principio del milisegundo siguiente, como en el firmware.</summary>
    public void Enviar(string comando) => _comandos.Enqueue(comando);

    public void Hasta(long ms)
    {
        while (Ahora < ms)
        {
            Ahora++;
            while (_comandos.Count > 0)
            {
                Motor.ProcesarComando(_comandos.Dequeue(), Ahora);
            }
            Motor.Avanzar(Ahora);
            Recoger();
        }
    }

    // ------------------------------------------------------------------
    // Reglas que deben cumplirse siempre
    // ------------------------------------------------------------------

    private void Recoger()
    {
        foreach (var mensaje in Motor.TomarMensajes())
        {
            Mensajes.Add((Ahora, mensaje));
            Revisar(mensaje);
        }

        var luces = Motor.Luces;
        var enVerde = Enumerable.Range(0, 4).Where(a => luces[a] == ColorSemaforo.Verde).ToList();
        bool corredor = Motor.Turno == TurnoControlador.Corredor;
        // Única excepción (Fase 6, PC-01): Este y Oeste juntos durante el corredor.
        bool soloEsteYOeste = enVerde.All(a => a is 2 or 3);
        if (enVerde.Count > 1 && !(corredor && soloEsteYOeste))
        {
            Falla($"ms {Ahora}: DOS VERDES A LA VEZ ({string.Join(",", enVerde)})");
        }
        if (enVerde.Count > 0 && luces.Any(color => color == ColorSemaforo.Amarillo))
        {
            Falla($"ms {Ahora}: verde y amarillo a la vez");
        }
        if (corredor && (luces[0] != ColorSemaforo.Rojo || luces[1] != ColorSemaforo.Rojo))
        {
            Falla($"ms {Ahora}: Norte o Sur sin rojo durante el corredor");
        }
    }

    private void Revisar(MensajeControlador mensaje)
    {
        string json = EscritorMensajes.AJson(mensaje);
        if (LectorMensajes.Interpretar(json, out string? error) is null)
        {
            Falla($"ms {Ahora}: el mensaje no cumple el protocolo: {json} ({error})");
        }

        switch (mensaje)
        {
            case MensajeLuz luz:
                int acceso = (int)luz.Acceso;
                string paso = $"{CodigosProtocolo.Letra(luz.De)}{CodigosProtocolo.Letra(luz.A)}";
                if (paso is not ("VA" or "AR" or "RV"))
                {
                    Falla($"ms {Ahora}: transición prohibida {luz.Acceso} {paso}");
                }
                if (paso == "VA")
                {
                    _inicioAmarillo[acceso] = Ahora;
                }
                if (paso == "AR")
                {
                    if (Ahora - _inicioAmarillo[acceso] < Motor.Tiempo(ParametroTiempo.AMA))
                    {
                        Falla($"ms {Ahora}: amarillo de {luz.Acceso} más corto que AMA");
                    }
                    _ultimoRojo = Ahora;
                }
                if (paso == "RV" && Ahora - _ultimoRojo < Motor.Tiempo(ParametroTiempo.DES))
                {
                    Falla($"ms {Ahora}: verde para {luz.Acceso} sin despeje completo");
                }
                if (paso == "RV" && Motor.Turno == TurnoControlador.Corredor && !Motor.TieneDemanda(luz.Acceso))
                {
                    Falla($"ms {Ahora}: verde del corredor para {luz.Acceso} sin demanda (Always-Red)");
                }
                if (paso == "RV" && Motor.EstaRetenido(luz.Acceso) && Motor.Turno == TurnoControlador.Normal)
                {
                    Falla($"ms {Ahora}: verde NORMAL para {luz.Acceso}, que está retenido");
                }
                break;

            // F0-10: todo amarillo dice por qué terminó el verde; las demás fases, no.
            case MensajeFase { Fase: FaseControlador.Amarillo, Fin: null }:
                Falla($"ms {Ahora}: amarillo sin motivo del fin del verde: {json}");
                break;
            case MensajeFase { Fase: not FaseControlador.Amarillo, Fin: not null }:
                Falla($"ms {Ahora}: solo los amarillos traen \"fin\": {json}");
                break;

            case MensajeFase { Fase: FaseControlador.Verde, Turno: not TurnoControlador.Corredor } fase:
                bool demanda = Motor.TieneDemanda(fase.Activo!.Value);
                if (fase.Turno == TurnoControlador.Normal && !demanda)
                {
                    Falla($"ms {Ahora}: verde NORMAL para {fase.Activo} sin demanda (Always-Red)");
                }
                if (fase.Turno == TurnoControlador.Manual && MotorInterseccion.ManualRequiereDemanda && !demanda)
                {
                    Falla($"ms {Ahora}: verde MANUAL para {fase.Activo} sin demanda");
                }
                break;
        }
    }

    private void Falla(string texto)
    {
        if (Fallas.Count < 50)
        {
            Fallas.Add(texto);
        }
    }

    // ------------------------------------------------------------------
    // Consultas (mismo formato que en el simulador del firmware)
    // ------------------------------------------------------------------

    public List<(long, string, string)> Fases(string fase) => Mensajes
        .Where(m => m.Mensaje is MensajeFase f && CodigosProtocolo.Nombre(f.Fase) == fase)
        .Select(m =>
        {
            var f = (MensajeFase)m.Mensaje;
            return (m.Ms, f.Activo is null ? "-" : CodigosProtocolo.Letra(f.Activo.Value).ToString(), CodigosProtocolo.Nombre(f.Turno));
        })
        .ToList();

    public List<(long, string, string)> Verdes() => Fases("VERDE");

    /// <summary>Amarillos con el motivo del fin del verde: (ms, activo, turno, fin), como en el JSON.</summary>
    public List<(long, string, string, string?)> Amarillos() => Mensajes
        .Where(m => m.Mensaje is MensajeFase { Fase: FaseControlador.Amarillo })
        .Select(m =>
        {
            var f = (MensajeFase)m.Mensaje;
            return (m.Ms, f.Activo is null ? "-" : CodigosProtocolo.Letra(f.Activo.Value).ToString(),
                CodigosProtocolo.Nombre(f.Turno), f.Fin is null ? null : CodigosProtocolo.Nombre(f.Fin.Value));
        })
        .ToList();

    public void EsperarAmarillo(long ms, string activo, string turno, string fin) =>
        Esperar(Amarillos().Contains((ms, activo, turno, fin)),
            $"no hubo amarillo ({ms}, {activo}, {turno}, fin {fin}); hubo: {string.Join(" | ", Amarillos())}");

    public List<(long, string, string)> Luces() => Mensajes
        .Where(m => m.Mensaje is MensajeLuz)
        .Select(m =>
        {
            var luz = (MensajeLuz)m.Mensaje;
            return (m.Ms, CodigosProtocolo.Letra(luz.Acceso).ToString(),
                $"{CodigosProtocolo.Letra(luz.De)}{CodigosProtocolo.Letra(luz.A)}");
        })
        .ToList();

    public List<(string, bool, string)> Respuestas() => Mensajes
        .Where(m => m.Mensaje is MensajeRespuesta)
        .Select(m =>
        {
            var r = (MensajeRespuesta)m.Mensaje;
            return (r.Comando, r.Ok, r.Texto);
        })
        .ToList();

    /// <summary>Un campo del mensaje estado enviado en ese ms, tal como aparece en el JSON.</summary>
    public string? CampoEstado(long ms, string campo)
    {
        var estado = Mensajes.Where(m => m.Ms == ms).Select(m => m.Mensaje).OfType<MensajeEstado>().FirstOrDefault();
        if (estado is null)
        {
            return null;
        }
        using var documento = JsonDocument.Parse(EscritorMensajes.AJson(estado));
        return documento.RootElement.GetProperty(campo).ToString();
    }

    // ------------------------------------------------------------------
    // Expectativas (agregan fallas en lugar de detener el escenario)
    // ------------------------------------------------------------------

    public void Esperar(bool condicion, string descripcion)
    {
        if (!condicion)
        {
            Falla(descripcion);
        }
    }

    public void EsperarVerdes(params (long, string, string)[] esperados)
    {
        var reales = Verdes();
        for (int i = 0; i < esperados.Length; i++)
        {
            if (i >= reales.Count)
            {
                Falla($"falta el verde #{i + 1}: se esperaba {esperados[i]}");
            }
            else if (reales[i] != esperados[i])
            {
                Falla($"verde #{i + 1}: se esperaba {esperados[i]} y fue {reales[i]}");
            }
        }
    }

    public void EsperarLuz(long ms, string acceso, string paso) =>
        Esperar(Luces().Contains((ms, acceso, paso)), $"no hubo luz {acceso} {paso} en ms {ms}");

    public void EsperarRespuestas(params (string, bool, string)[] esperadas)
    {
        var reales = Respuestas();
        Esperar(reales.Count == esperadas.Length,
            $"se esperaban {esperadas.Length} respuestas y hubo {reales.Count}: {string.Join(" | ", reales)}");
        for (int i = 0; i < Math.Min(reales.Count, esperadas.Length); i++)
        {
            Esperar(reales[i] == esperadas[i], $"respuesta #{i + 1}: se esperaba {esperadas[i]} y fue {reales[i]}");
        }
    }

    public void EsperarEstado(long ms, string campo, string valor)
    {
        string? real = CampoEstado(ms, campo);
        Esperar(real == valor, $"estado en ms {ms}: {campo} = '{real}', se esperaba '{valor}'");
    }
}
