using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Semaforos_Inteligentes.Web.Data;
using Semaforos_Inteligentes.Web.Entities;

namespace Semaforos_Inteligentes.Web.Services.Cuentas;

public enum ResultadoInicioSesion
{
    Correcto,
    Incorrecto,
    Deshabilitada,
}

public sealed record CuentaAutenticada(int Id, string NombreUsuario, PerfilUsuario Perfil);

/// <summary>Resultado de una operación de administración: si se hizo y un mensaje para mostrar.</summary>
public sealed record ResultadoOperacion(bool Exito, string Mensaje)
{
    public static ResultadoOperacion Bien(string mensaje) => new(true, mensaje);
    public static ResultadoOperacion Mal(string mensaje) => new(false, mensaje);
}

/// <summary>Una fila de la lista de cuentas.</summary>
public sealed record CuentaResumen(int Id, string NombreUsuario, PerfilUsuario Perfil, bool Habilitado, bool TieneHistorial);

/// <summary>
/// Cuentas de usuario: inicio de sesión, administración y primer administrador.
/// <list type="bullet">
/// <item>Las contraseñas se guardan solo como hash (PasswordHasher de ASP.NET Core).</item>
/// <item>Cada cambio de administración queda en CambiosConfiguracion con el usuario responsable.</item>
/// <item>Una cuenta con historial no se elimina: se deshabilita (F0-11).</item>
/// <item>Siempre queda al menos un administrador habilitado, y nadie puede quitarse a sí
/// mismo el perfil ni deshabilitar o eliminar su propia cuenta.</item>
/// </list>
/// </summary>
public sealed class ServicioCuentas
{
    public const int LargoMinimoContrasena = 8;
    public const int LargoMaximoContrasena = 100;

    private static readonly Regex FormatoNombreUsuario = new("^[A-Za-z0-9._-]{3,50}$");

    private readonly SemaforosContext _bd;
    private readonly IPasswordHasher<Usuario> _hasher;
    private readonly TimeProvider _reloj;

    public ServicioCuentas(SemaforosContext bd, IPasswordHasher<Usuario> hasher, TimeProvider reloj)
    {
        _bd = bd;
        _hasher = hasher;
        _reloj = reloj;
    }

    // ------------------------------------------------------------------
    // Inicio y cierre de sesión
    // ------------------------------------------------------------------

    /// <summary>
    /// Comprueba usuario y contraseña. Si son correctos y la cuenta está habilitada,
    /// registra el inicio de sesión (EventosSesion).
    /// </summary>
    public async Task<(ResultadoInicioSesion Resultado, CuentaAutenticada? Cuenta)> AutenticarAsync(
        string nombreUsuario, string contrasena, CancellationToken cancelacion)
    {
        string nombre = nombreUsuario.Trim();
        var usuario = await _bd.Usuarios.SingleOrDefaultAsync(u => u.NombreUsuario == nombre, cancelacion);
        if (usuario is null)
        {
            // Se calcula un hash igual, para que la respuesta tarde lo mismo exista o no la cuenta.
            _hasher.HashPassword(new Usuario(), contrasena);
            return (ResultadoInicioSesion.Incorrecto, null);
        }

        var verificacion = _hasher.VerifyHashedPassword(usuario, usuario.HashContrasena, contrasena);
        if (verificacion == PasswordVerificationResult.Failed)
        {
            return (ResultadoInicioSesion.Incorrecto, null);
        }
        // Solo después de comprobar la contraseña se dice que la cuenta está deshabilitada.
        if (!usuario.Habilitado)
        {
            return (ResultadoInicioSesion.Deshabilitada, null);
        }
        if (verificacion == PasswordVerificationResult.SuccessRehashNeeded)
        {
            usuario.HashContrasena = _hasher.HashPassword(usuario, contrasena);
        }

        _bd.EventosSesion.Add(new EventoSesion { UsuarioId = usuario.Id, Tipo = TipoEventoSesion.Inicio, FechaUtc = Ahora() });
        await _bd.SaveChangesAsync(cancelacion);
        return (ResultadoInicioSesion.Correcto, new CuentaAutenticada(usuario.Id, usuario.NombreUsuario, usuario.Perfil));
    }

    public async Task RegistrarCierreAsync(int usuarioId, CancellationToken cancelacion)
    {
        _bd.EventosSesion.Add(new EventoSesion { UsuarioId = usuarioId, Tipo = TipoEventoSesion.Cierre, FechaUtc = Ahora() });
        await _bd.SaveChangesAsync(cancelacion);
    }

    public Task<bool> HayCuentasAsync(CancellationToken cancelacion) => _bd.Usuarios.AnyAsync(cancelacion);

    // ------------------------------------------------------------------
    // Primer administrador (PC-12)
    // ------------------------------------------------------------------

    /// <summary>
    /// Si no existe ningún administrador, crea uno con el usuario y la contraseña de la
    /// configuración (user secrets, sección AdminInicial). Si ya existe, no hace nada.
    /// </summary>
    public async Task<ResultadoOperacion> CrearAdministradorInicialAsync(
        string? nombreUsuario, string? contrasena, CancellationToken cancelacion)
    {
        if (await _bd.Usuarios.AnyAsync(u => u.Perfil == PerfilUsuario.Administrador, cancelacion))
        {
            return ResultadoOperacion.Bien("Ya existe un administrador; no se crea otro.");
        }
        if (string.IsNullOrWhiteSpace(nombreUsuario) || string.IsNullOrEmpty(contrasena))
        {
            return ResultadoOperacion.Mal(
                "No hay ningún administrador y falta la sección AdminInicial (Usuario y Contrasena) en los user secrets.");
        }

        string nombre = nombreUsuario.Trim();
        var error = ValidarNombreUsuario(nombre) ?? ValidarContrasena(contrasena)
            ?? await ValidarNombreLibreAsync(nombre, cancelacion);
        if (error is not null)
        {
            return ResultadoOperacion.Mal($"No se pudo crear el administrador inicial: {error}");
        }

        var usuario = new Usuario { NombreUsuario = nombre, Perfil = PerfilUsuario.Administrador, Habilitado = true };
        usuario.HashContrasena = _hasher.HashPassword(usuario, contrasena);
        _bd.Usuarios.Add(usuario);
        _bd.CambiosConfiguracion.Add(new CambioConfiguracion
        {
            Categoria = CategoriaCambio.Usuario,
            Elemento = nombre,
            ValorNuevo = Describir(PerfilUsuario.Administrador, true),
            Detalle = "Administrador inicial creado al arrancar (user secrets)",
            Usuario = usuario,
            FechaUtc = Ahora(),
        });
        await _bd.SaveChangesAsync(cancelacion);
        return ResultadoOperacion.Bien($"Se creó el administrador inicial «{nombre}».");
    }

    // ------------------------------------------------------------------
    // Administración de cuentas (solo administradores)
    // ------------------------------------------------------------------

    public async Task<IReadOnlyList<CuentaResumen>> ListarAsync(CancellationToken cancelacion)
    {
        var usuarios = await _bd.Usuarios.AsNoTracking().OrderBy(u => u.NombreUsuario).ToListAsync(cancelacion);
        var resultado = new List<CuentaResumen>();
        foreach (var usuario in usuarios)
        {
            resultado.Add(new CuentaResumen(usuario.Id, usuario.NombreUsuario, usuario.Perfil, usuario.Habilitado,
                await TieneHistorialAsync(usuario.Id, cancelacion)));
        }
        return resultado;
    }

    public Task<Usuario?> BuscarAsync(int usuarioId, CancellationToken cancelacion) =>
        _bd.Usuarios.AsNoTracking().SingleOrDefaultAsync(u => u.Id == usuarioId, cancelacion);

    public async Task<ResultadoOperacion> CrearAsync(int responsableId, string nombreUsuario, PerfilUsuario perfil,
        string contrasena, bool habilitado, CancellationToken cancelacion)
    {
        string nombre = nombreUsuario.Trim();
        var error = ValidarNombreUsuario(nombre) ?? ValidarContrasena(contrasena)
            ?? await ValidarNombreLibreAsync(nombre, cancelacion);
        if (error is not null)
        {
            return ResultadoOperacion.Mal(error);
        }

        var usuario = new Usuario { NombreUsuario = nombre, Perfil = perfil, Habilitado = habilitado };
        usuario.HashContrasena = _hasher.HashPassword(usuario, contrasena);
        _bd.Usuarios.Add(usuario);
        Registrar(responsableId, nombre, null, Describir(perfil, habilitado), "Cuenta creada");
        await _bd.SaveChangesAsync(cancelacion);
        return ResultadoOperacion.Bien($"Se creó la cuenta «{nombre}».");
    }

    /// <summary>Cambia el perfil, la habilitación y, si se indica, la contraseña.</summary>
    public async Task<ResultadoOperacion> ModificarAsync(int responsableId, int usuarioId, PerfilUsuario perfil,
        bool habilitado, string? nuevaContrasena, CancellationToken cancelacion)
    {
        var usuario = await _bd.Usuarios.SingleOrDefaultAsync(u => u.Id == usuarioId, cancelacion);
        if (usuario is null)
        {
            return ResultadoOperacion.Mal("La cuenta no existe.");
        }

        bool cambiaPerfil = usuario.Perfil != perfil;
        bool cambiaHabilitado = usuario.Habilitado != habilitado;
        bool cambiaContrasena = !string.IsNullOrEmpty(nuevaContrasena);

        if (usuarioId == responsableId && (cambiaPerfil || !habilitado))
        {
            return ResultadoOperacion.Mal("No puede cambiar su propio perfil ni deshabilitar su propia cuenta.");
        }
        bool dejaDeSerAdministradorHabilitado = usuario.Perfil == PerfilUsuario.Administrador && usuario.Habilitado
            && (perfil != PerfilUsuario.Administrador || !habilitado);
        if (dejaDeSerAdministradorHabilitado && await AdministradoresHabilitadosAsync(cancelacion) <= 1)
        {
            return ResultadoOperacion.Mal("Debe quedar al menos un administrador habilitado.");
        }
        if (cambiaContrasena && ValidarContrasena(nuevaContrasena!) is { } errorContrasena)
        {
            return ResultadoOperacion.Mal(errorContrasena);
        }
        if (!cambiaPerfil && !cambiaHabilitado && !cambiaContrasena)
        {
            return ResultadoOperacion.Bien("No había cambios que guardar.");
        }

        if (cambiaPerfil)
        {
            Registrar(responsableId, usuario.NombreUsuario, Permisos.NombrePerfil(usuario.Perfil),
                Permisos.NombrePerfil(perfil), "Perfil cambiado");
            usuario.Perfil = perfil;
        }
        if (cambiaHabilitado)
        {
            Registrar(responsableId, usuario.NombreUsuario, usuario.Habilitado ? "Habilitada" : "Deshabilitada",
                habilitado ? "Habilitada" : "Deshabilitada", habilitado ? "Cuenta habilitada" : "Cuenta deshabilitada");
            usuario.Habilitado = habilitado;
        }
        if (cambiaContrasena)
        {
            // Nunca se guarda la contraseña en el historial: solo que cambió.
            usuario.HashContrasena = _hasher.HashPassword(usuario, nuevaContrasena!);
            Registrar(responsableId, usuario.NombreUsuario, null, null, "Contraseña cambiada");
        }
        await _bd.SaveChangesAsync(cancelacion);
        return ResultadoOperacion.Bien($"Se guardaron los cambios de «{usuario.NombreUsuario}».");
    }

    public async Task<ResultadoOperacion> CambiarHabilitadoAsync(int responsableId, int usuarioId, bool habilitado,
        CancellationToken cancelacion)
    {
        var usuario = await BuscarAsync(usuarioId, cancelacion);
        return usuario is null
            ? ResultadoOperacion.Mal("La cuenta no existe.")
            : await ModificarAsync(responsableId, usuarioId, usuario.Perfil, habilitado, null, cancelacion);
    }

    /// <summary>Elimina una cuenta sin historial. Las que tienen historial se deshabilitan (F0-11).</summary>
    public async Task<ResultadoOperacion> EliminarAsync(int responsableId, int usuarioId, CancellationToken cancelacion)
    {
        var usuario = await _bd.Usuarios.SingleOrDefaultAsync(u => u.Id == usuarioId, cancelacion);
        if (usuario is null)
        {
            return ResultadoOperacion.Mal("La cuenta no existe.");
        }
        if (usuarioId == responsableId)
        {
            return ResultadoOperacion.Mal("No puede eliminar su propia cuenta.");
        }
        if (usuario.Perfil == PerfilUsuario.Administrador && usuario.Habilitado
            && await AdministradoresHabilitadosAsync(cancelacion) <= 1)
        {
            return ResultadoOperacion.Mal("Debe quedar al menos un administrador habilitado.");
        }
        if (await TieneHistorialAsync(usuarioId, cancelacion))
        {
            return ResultadoOperacion.Mal(
                $"«{usuario.NombreUsuario}» tiene historial (inicios de sesión, acciones o cambios), así que no se puede eliminar. Deshabilítela en su lugar.");
        }

        _bd.Usuarios.Remove(usuario);
        Registrar(responsableId, usuario.NombreUsuario, Describir(usuario.Perfil, usuario.Habilitado), null, "Cuenta eliminada");
        await _bd.SaveChangesAsync(cancelacion);
        return ResultadoOperacion.Bien($"Se eliminó la cuenta «{usuario.NombreUsuario}».");
    }

    /// <summary>¿La cuenta aparece en algún registro? (Si es así, la base de datos impide borrarla.)</summary>
    public async Task<bool> TieneHistorialAsync(int usuarioId, CancellationToken cancelacion) =>
        await _bd.EventosSesion.AnyAsync(e => e.UsuarioId == usuarioId, cancelacion)
        || await _bd.AccionesManuales.AnyAsync(a => a.UsuarioId == usuarioId, cancelacion)
        || await _bd.SolicitudesEmergencia.AnyAsync(s => s.SolicitanteId == usuarioId || s.CerradaPorId == usuarioId, cancelacion)
        || await _bd.CambiosConfiguracion.AnyAsync(c => c.UsuarioId == usuarioId, cancelacion)
        || await _bd.Parametros.AnyAsync(p => p.ModificadoPorId == usuarioId, cancelacion);

    // ------------------------------------------------------------------
    // Validaciones
    // ------------------------------------------------------------------

    public static string? ValidarNombreUsuario(string nombre) =>
        FormatoNombreUsuario.IsMatch(nombre)
            ? null
            : "El nombre de usuario debe tener de 3 a 50 caracteres: letras sin tilde, números, punto, guion o guion bajo.";

    public static string? ValidarContrasena(string contrasena) =>
        contrasena.Length is >= LargoMinimoContrasena and <= LargoMaximoContrasena
            ? null
            : $"La contraseña debe tener entre {LargoMinimoContrasena} y {LargoMaximoContrasena} caracteres.";

    private async Task<string?> ValidarNombreLibreAsync(string nombre, CancellationToken cancelacion)
    {
        string mayusculas = nombre.ToUpperInvariant();
        bool existe = await _bd.Usuarios.AnyAsync(u => u.NombreUsuario.ToUpper() == mayusculas, cancelacion);
        return existe ? $"Ya existe una cuenta llamada «{nombre}»." : null;
    }

    private Task<int> AdministradoresHabilitadosAsync(CancellationToken cancelacion) =>
        _bd.Usuarios.CountAsync(u => u.Perfil == PerfilUsuario.Administrador && u.Habilitado, cancelacion);

    private void Registrar(int responsableId, string elemento, string? anterior, string? nuevo, string detalle) =>
        _bd.CambiosConfiguracion.Add(new CambioConfiguracion
        {
            Categoria = CategoriaCambio.Usuario,
            Elemento = elemento,
            ValorAnterior = anterior,
            ValorNuevo = nuevo,
            Detalle = detalle,
            UsuarioId = responsableId,
            FechaUtc = Ahora(),
        });

    private static string Describir(PerfilUsuario perfil, bool habilitado) =>
        $"{Permisos.NombrePerfil(perfil)}; {(habilitado ? "habilitada" : "deshabilitada")}";

    private DateTime Ahora() => _reloj.GetUtcNow().UtcDateTime;
}
