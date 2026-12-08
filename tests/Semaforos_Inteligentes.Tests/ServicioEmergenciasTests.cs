using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Semaforos_Inteligentes.Web.Data;
using Semaforos_Inteligentes.Web.Entities;
using Semaforos_Inteligentes.Web.Services.Arduino;
using Semaforos_Inteligentes.Web.Services.Arduino.Protocolo;
using Semaforos_Inteligentes.Web.Services.Emergencias;
using Semaforos_Inteligentes.Web.Services.Estado;

namespace Semaforos_Inteligentes.Tests;

// Fase 7B: el servicio de emergencias, vuelta por vuelta, con controladores falsos (A y B)
// y un reloj que solo avanza cuando la prueba lo pide. Propuestas 7B-1 a 7B-3.
public class ServicioEmergenciasTests
{
    private const string Descripcion = "Ambulancia con paciente (prueba)";

    // ------------------------------------------------------------------
    // Avance de una solicitud (7B-1)
    // ------------------------------------------------------------------

    [Fact]
    public async Task UnaSolicitudSeEnviaEnseguidaYPasaAAtendidaConSuVerde()
    {
        await using var banco = new Banco();
        var creada = await banco.CrearAsync("B", Orientacion.Norte);
        Assert.True(creada.Ok, creada.Mensaje);
        Assert.Equal(EstadoSolicitudEmergencia.Pendiente, banco.Fila(creada.Id!.Value).Estado);

        await banco.VueltaAsync();                                  // se envía E,N sin esperar aprobación
        Assert.Equal(["E,N"], banco.B.Enviados);
        Assert.Equal(EtapaEmergencia.Enviada, banco.Servicio.Etapas()[creada.Id.Value]);
        Assert.Equal("Se envió E,N a B: Emergencia aceptada.", banco.Fila(creada.Id.Value).AccionEjecutada);

        banco.Informar(banco.Estado.B, FaseControlador.Amarillo, Orientacion.Sur, TurnoControlador.Normal, Orientacion.Norte);
        await banco.VueltaAsync(1);                                 // amarillo y despeje del verde actual: sigue pendiente
        Assert.Equal(EstadoSolicitudEmergencia.Pendiente, banco.Fila(creada.Id.Value).Estado);

        banco.VerdeDeEmergencia(banco.Estado.B, Orientacion.Norte);
        await banco.VueltaAsync(3);
        var atendida = banco.Fila(creada.Id.Value);
        Assert.Equal(EstadoSolicitudEmergencia.Atendida, atendida.Estado);
        Assert.Equal(banco.Ahora, atendida.FechaVerdeUtc);
        Assert.Null(atendida.FechaCierreUtc);                       // todavía en verde
        Assert.Equal(EtapaEmergencia.EnVerde, banco.Servicio.Etapas()[creada.Id.Value]);

        banco.Informar(banco.Estado.B, FaseControlador.Amarillo, Orientacion.Norte, TurnoControlador.Emergencia, null);
        await banco.VueltaAsync(10);
        var cerrada = banco.Fila(creada.Id.Value);
        Assert.Equal(EstadoSolicitudEmergencia.Atendida, cerrada.Estado);
        Assert.Equal(banco.Ahora, cerrada.FechaCierreUtc);
        Assert.StartsWith("Verde de emergencia de 10 s", cerrada.AccionEjecutada);
        Assert.Empty(banco.Servicio.Etapas());
        Assert.Equal(["E,N"], banco.B.Enviados);                    // nunca se repitió
    }

    [Fact]
    public async Task CadaInterseccionAtiendeUnaEmergenciaALaVezYLasDemasEsperanSuTurno()
    {
        await using var banco = new Banco();
        var primera = await banco.CrearAsync("B", Orientacion.Norte);
        var segunda = await banco.CrearAsync("B", Orientacion.Sur);
        var deA = await banco.CrearAsync("A", Orientacion.Este);     // A es otra intersección: no espera a B

        Assert.Equal($"En espera: B atiende primero la solicitud #{primera.Id}.", banco.Fila(segunda.Id!.Value).AccionEjecutada);
        await banco.VueltaAsync();
        Assert.Equal(["E,N"], banco.B.Enviados);
        Assert.Equal(["E,E"], banco.A.Enviados);
        Assert.Equal(EtapaEmergencia.EnEspera, banco.Servicio.Etapas()[segunda.Id.Value]);

        banco.VerdeDeEmergencia(banco.Estado.B, Orientacion.Norte);
        await banco.VueltaAsync();
        banco.Informar(banco.Estado.B, FaseControlador.Amarillo, Orientacion.Norte, TurnoControlador.Emergencia, null);
        await banco.VueltaAsync(10);                                // termina la primera
        Assert.NotNull(banco.Fila(primera.Id!.Value).FechaCierreUtc);

        await banco.VueltaAsync();                                  // ahora le toca a la segunda
        Assert.Equal(["E,N", "E,S"], banco.B.Enviados);
        Assert.Equal(EtapaEmergencia.Enviada, banco.Servicio.Etapas()[segunda.Id.Value]);
        Assert.True(deA.Ok);
    }

    [Fact]
    public async Task SinConexionSeReintentaCadaDosSegundosHastaQueSeEnvie()
    {
        await using var banco = new Banco();
        banco.A.Responder = _ => new ResultadoComando(EstadoResultado.SinConexion, "No hay conexión con el controlador.");
        var creada = await banco.CrearAsync("A", Orientacion.Oeste);

        await banco.VueltaAsync();
        Assert.Equal("Sin conexión con A: se enviará cuando vuelva.", banco.Fila(creada.Id!.Value).AccionEjecutada);
        await banco.VueltaAsync(1);
        Assert.Single(banco.A.Enviados);                            // espera 2 s entre intentos

        banco.A.Responder = _ => new ResultadoComando(EstadoResultado.Aceptado, "Emergencia aceptada");
        await banco.VueltaAsync(1);
        Assert.Equal(["E,O", "E,O"], banco.A.Enviados);
        Assert.Equal(EtapaEmergencia.Enviada, banco.Servicio.Etapas()[creada.Id.Value]);
    }

    [Fact]
    public async Task SiElControladorLaPierdeSeVuelveAEnviar()
    {
        await using var banco = new Banco();
        var creada = await banco.CrearAsync("A", Orientacion.Norte);
        await banco.VueltaAsync();                                  // aceptada

        // El controlador se reinició: su estado ya no tiene la emergencia ("emerg":"-").
        await banco.VueltaAsync(2);
        Assert.Single(banco.A.Enviados);                            // todavía dentro de los 3 s de gracia
        await banco.VueltaAsync(1.5);
        Assert.Contains("ya no la tenía", banco.Fila(creada.Id!.Value).AccionEjecutada);
        await banco.VueltaAsync();
        Assert.Equal(["E,N", "E,N"], banco.A.Enviados);
    }

    [Fact]
    public async Task SiElControladorConfirmaLaEmergenciaNoSeReenvia()
    {
        await using var banco = new Banco();
        await banco.CrearAsync("A", Orientacion.Norte);
        await banco.VueltaAsync();
        banco.Informar(banco.Estado.A, FaseControlador.Verde, Orientacion.Sur, TurnoControlador.Normal, Orientacion.Norte);

        for (int i = 0; i < 8; i++)
        {
            await banco.VueltaAsync(1);
        }

        Assert.Single(banco.A.Enviados);
    }

    // ------------------------------------------------------------------
    // Rechazar (7B-2) y cancelar (7B-3)
    // ------------------------------------------------------------------

    [Fact]
    public async Task RechazarUnaPendienteYaEnviadaEnviaCAlControlador()
    {
        await using var banco = new Banco();
        var creada = await banco.CrearAsync("B", Orientacion.Este);
        await banco.VueltaAsync();

        var resultado = await banco.Servicio.RechazarAsync(creada.Id!.Value, banco.Operador, CancellationToken.None);

        Assert.True(resultado.Ok, resultado.Mensaje);
        Assert.Equal(["E,E", "C"], banco.B.Enviados);
        var fila = banco.Fila(creada.Id.Value);
        Assert.Equal(EstadoSolicitudEmergencia.Rechazada, fila.Estado);
        Assert.Equal(banco.Operador, fila.CerradaPorId);
        Assert.Equal(banco.Ahora, fila.FechaCierreUtc);
        Assert.Equal("Rechazada antes de recibir el verde. Se envió C a B: Emergencia cancelada.", fila.AccionEjecutada);
        Assert.Empty(banco.Servicio.Etapas());
    }

    [Fact]
    public async Task RechazarUnaQueTodaviaEsperaSuTurnoNoEnviaNadaAlControlador()
    {
        await using var banco = new Banco();
        await banco.CrearAsync("B", Orientacion.Norte);
        var segunda = await banco.CrearAsync("B", Orientacion.Sur);
        await banco.VueltaAsync();

        var resultado = await banco.Servicio.RechazarAsync(segunda.Id!.Value, banco.Operador, CancellationToken.None);

        Assert.True(resultado.Ok);
        Assert.Equal(["E,N"], banco.B.Enviados);                    // ni E,S ni C
        Assert.Equal("Rechazada antes de recibir el verde. No se había enviado al controlador.",
            banco.Fila(segunda.Id.Value).AccionEjecutada);
    }

    [Fact]
    public async Task EnVerdeNoSeRechazaPeroQuienLaCreoLaCancelaYPasaAAmarillo()
    {
        await using var banco = new Banco();
        var creada = await banco.CrearAsync("B", Orientacion.Oeste);
        await banco.VueltaAsync();
        banco.VerdeDeEmergencia(banco.Estado.B, Orientacion.Oeste);
        await banco.VueltaAsync();

        var rechazo = await banco.Servicio.RechazarAsync(creada.Id!.Value, banco.Operador, CancellationToken.None);
        var cancelacion = await banco.Servicio.CancelarAsync(creada.Id.Value, banco.Solicitante, esAdministrador: false,
            CancellationToken.None);

        Assert.False(rechazo.Ok);
        Assert.Contains("ya recibió el verde", rechazo.Mensaje);
        Assert.True(cancelacion.Ok, cancelacion.Mensaje);
        Assert.Equal(["E,O", "C"], banco.B.Enviados);
        var fila = banco.Fila(creada.Id.Value);
        Assert.Equal(EstadoSolicitudEmergencia.Cancelada, fila.Estado);
        Assert.NotNull(fila.FechaVerdeUtc);                         // sí tuvo verde
        Assert.Equal(banco.Solicitante, fila.CerradaPorId);
        Assert.StartsWith("Cancelada durante su verde.", fila.AccionEjecutada);
    }

    [Fact]
    public async Task SoloQuienLaCreoOUnAdministradorPuedenCancelarla()
    {
        await using var banco = new Banco();
        var creada = await banco.CrearAsync("A", Orientacion.Sur);

        var deOtro = await banco.Servicio.CancelarAsync(creada.Id!.Value, banco.Otro, esAdministrador: false, CancellationToken.None);
        var delAdministrador = await banco.Servicio.CancelarAsync(creada.Id.Value, banco.Administrador, esAdministrador: true,
            CancellationToken.None);
        var otraVez = await banco.Servicio.CancelarAsync(creada.Id.Value, banco.Administrador, esAdministrador: true,
            CancellationToken.None);

        Assert.False(deOtro.Ok);
        Assert.Contains("Solo quien creó la solicitud", deOtro.Mensaje);
        Assert.True(delAdministrador.Ok);
        Assert.Empty(banco.A.Enviados);                             // se canceló antes de la primera vuelta
        Assert.False(otraVez.Ok);
        Assert.Equal($"La solicitud #{creada.Id} ya terminó (cancelada).", otraVez.Mensaje);
        Assert.Equal(banco.Administrador, banco.Fila(creada.Id.Value).CerradaPorId);
    }

    [Fact]
    public async Task LasSolicitudesAbiertasAntesDeReiniciarLaAplicacionSeCierranSinReenviarse()
    {
        await using var banco = new Banco();
        int pendiente = banco.Sembrar(EstadoSolicitudEmergencia.Pendiente, verde: false);
        int enVerde = banco.Sembrar(EstadoSolicitudEmergencia.Atendida, verde: true);

        await banco.VueltaAsync();

        Assert.Equal(EstadoSolicitudEmergencia.Cancelada, banco.Fila(pendiente).Estado);
        Assert.NotNull(banco.Fila(pendiente).FechaCierreUtc);
        Assert.StartsWith("Cancelada por el sistema", banco.Fila(pendiente).AccionEjecutada);
        Assert.Equal(EstadoSolicitudEmergencia.Atendida, banco.Fila(enVerde).Estado);
        Assert.NotNull(banco.Fila(enVerde).FechaCierreUtc);
        Assert.Empty(banco.A.Enviados);
        Assert.Empty(banco.B.Enviados);
    }

    [Theory]
    [InlineData("C", Descripcion, "Intersección no válida")]
    [InlineData("A", "  ", "La descripción debe tener entre 3")]
    [InlineData("A", "ab", "La descripción debe tener entre 3")]
    public async Task LosDatosDeLaSolicitudSeValidan(string interseccion, string descripcion, string error)
    {
        await using var banco = new Banco();

        var resultado = await banco.Servicio.CrearAsync(banco.Solicitante, interseccion, Orientacion.Norte,
            TipoVehiculoEmergencia.Ambulancia, descripcion, CancellationToken.None);

        Assert.False(resultado.Ok);
        Assert.StartsWith(error, resultado.Mensaje);
        Assert.Equal(0, banco.CantidadDeSolicitudes());
    }

    // ------------------------------------------------------------------
    // Piezas de la prueba
    // ------------------------------------------------------------------

    /// <summary>Controlador falso: guarda lo que recibe y responde lo que diga la prueba.</summary>
    private sealed class ControladorFalso(string interseccion) : IControladorInterseccion
    {
        public string Interseccion => interseccion;
        public List<string> Enviados { get; } = [];

        public Func<ComandoControlador, ResultadoComando> Responder { get; set; } = comando =>
            new ResultadoComando(EstadoResultado.Aceptado,
                comando.Tipo == TipoComando.Emergencia ? "Emergencia aceptada" : "Emergencia cancelada");

        public Task<ResultadoComando> EnviarAsync(ComandoControlador comando, CancellationToken cancelacion)
        {
            Enviados.Add(comando.Texto);
            return Task.FromResult(Responder(comando));
        }
    }

    /// <summary>Servicio, base en memoria, estado de A y B y reloj de la prueba.</summary>
    private sealed class Banco : IAsyncDisposable
    {
        private readonly ServiceProvider _proveedor;
        private readonly Dictionary<EstadoInterseccion, MensajeEstado> _ultimoEstado = [];

        public Banco()
        {
            Estado = new EstadoIntersecciones(Reloj);
            var servicios = new ServiceCollection();
            string nombre = "Emergencias-" + Guid.NewGuid();
            servicios.AddDbContext<SemaforosContext>(opciones => opciones.UseInMemoryDatabase(nombre));
            _proveedor = servicios.BuildServiceProvider();
            using (var ambito = _proveedor.CreateScope())
            {
                var bd = ambito.ServiceProvider.GetRequiredService<SemaforosContext>();
                bd.Database.EnsureCreated();   // intersecciones, accesos y sensores de referencia
                var usuarios = new[]
                {
                    new Usuario { NombreUsuario = "solicitante", Perfil = PerfilUsuario.SolicitanteEmergencia, HashContrasena = "-", Habilitado = true },
                    new Usuario { NombreUsuario = "otro", Perfil = PerfilUsuario.SolicitanteEmergencia, HashContrasena = "-", Habilitado = true },
                    new Usuario { NombreUsuario = "admin", Perfil = PerfilUsuario.Administrador, HashContrasena = "-", Habilitado = true },
                    new Usuario { NombreUsuario = "operador", Perfil = PerfilUsuario.Operador, HashContrasena = "-", Habilitado = true },
                };
                bd.Usuarios.AddRange(usuarios);
                bd.SaveChanges();
                (Solicitante, Otro, Administrador, Operador) = (usuarios[0].Id, usuarios[1].Id, usuarios[2].Id, usuarios[3].Id);
            }
            Servicio = new ServicioEmergencias(_proveedor.GetRequiredService<IServiceScopeFactory>(), [A, B], Estado, Reloj,
                NullLogger<ServicioEmergencias>.Instance);
            Conectar(Estado.A, OrigenDatos.Real);
            Conectar(Estado.B, OrigenDatos.Simulado);
        }

        public RelojFalso Reloj { get; } = new();
        public DateTime Ahora => Reloj.GetUtcNow().UtcDateTime;
        public EstadoIntersecciones Estado { get; }
        public ControladorFalso A { get; } = new("A");
        public ControladorFalso B { get; } = new("B");
        public ServicioEmergencias Servicio { get; }
        public int Solicitante { get; }
        public int Otro { get; }
        public int Administrador { get; }
        public int Operador { get; }

        public Task<ResultadoEmergencia> CrearAsync(string interseccion, Orientacion acceso) =>
            Servicio.CrearAsync(Solicitante, interseccion, acceso, TipoVehiculoEmergencia.Ambulancia, Descripcion, CancellationToken.None);

        /// <summary>Avanza el reloj, el controlador vuelve a enviar su estado y el servicio da una vuelta.</summary>
        public async Task VueltaAsync(double segundos = 0.25)
        {
            Reloj.Avanzar(TimeSpan.FromSeconds(segundos));
            foreach (var (interseccion, estado) in _ultimoEstado)
            {
                interseccion.Aplicar(estado);
            }
            await Servicio.PasoAsync(CancellationToken.None);
        }

        /// <summary>Lo que el controlador informa: fase, acceso activo, turno y emergencia ("emerg").</summary>
        public void Informar(EstadoInterseccion interseccion, FaseControlador fase, Orientacion? activo, TurnoControlador turno,
            Orientacion? emergencia)
        {
            var luces = Enumerable.Repeat(ColorSemaforo.Rojo, 4).ToArray();
            if (activo is { } acceso && fase is FaseControlador.Verde or FaseControlador.Amarillo)
            {
                luces[(int)acceso] = fase == FaseControlador.Verde ? ColorSemaforo.Verde : ColorSemaforo.Amarillo;
            }
            var sensores = Enumerable.Range(0, 4).Select(_ => (IReadOnlyList<bool>)new[] { false, false, false }).ToArray();
            var estado = new MensajeEstado(0, fase, activo, turno, 0, luces, sensores, [0, 0, 0, 0], [], emergencia, null,
                new EstadoCoordinacion(false, []));
            _ultimoEstado[interseccion] = estado;
            interseccion.Aplicar(estado);
        }

        public void VerdeDeEmergencia(EstadoInterseccion interseccion, Orientacion acceso) =>
            Informar(interseccion, FaseControlador.Verde, acceso, TurnoControlador.Emergencia, acceso);

        private void Conectar(EstadoInterseccion interseccion, OrigenDatos origen)
        {
            interseccion.MarcarConectando(origen, "controlador de prueba");
            interseccion.MarcarConectado("controlador de prueba");
            Informar(interseccion, FaseControlador.Reposo, null, TurnoControlador.Normal, null);
        }

        public SolicitudEmergencia Fila(int id)
        {
            using var ambito = _proveedor.CreateScope();
            return ambito.ServiceProvider.GetRequiredService<SemaforosContext>().SolicitudesEmergencia.AsNoTracking().Single(s => s.Id == id);
        }

        public int CantidadDeSolicitudes()
        {
            using var ambito = _proveedor.CreateScope();
            return ambito.ServiceProvider.GetRequiredService<SemaforosContext>().SolicitudesEmergencia.Count();
        }

        /// <summary>Una solicitud que quedó abierta de una ejecución anterior de la aplicación.</summary>
        public int Sembrar(EstadoSolicitudEmergencia estado, bool verde)
        {
            using var ambito = _proveedor.CreateScope();
            var bd = ambito.ServiceProvider.GetRequiredService<SemaforosContext>();
            var fila = new SolicitudEmergencia
            {
                SolicitanteId = Solicitante,
                TipoVehiculo = TipoVehiculoEmergencia.Bomberos,
                Descripcion = "De antes del reinicio",
                AccesoId = bd.Accesos.Where(a => a.Interseccion.Codigo == "A").Select(a => a.Id).First(),
                Estado = estado,
                FechaRecepcionUtc = Ahora.AddMinutes(-5),
                FechaVerdeUtc = verde ? Ahora.AddMinutes(-4) : null,
                Origen = OrigenDatos.Real,
            };
            bd.SolicitudesEmergencia.Add(fila);
            bd.SaveChanges();
            return fila.Id;
        }

        public ValueTask DisposeAsync()
        {
            Servicio.Dispose();
            return _proveedor.DisposeAsync();
        }
    }
}
