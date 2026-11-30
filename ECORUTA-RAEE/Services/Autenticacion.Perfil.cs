using System.Security.Cryptography;
using ECORUTA_RAEE.Models;
using SQLite;

namespace ECORUTA_RAEE.Services;

internal enum ResultadoCambioClave { Actualizada, Incorrecta, Pausa }

internal sealed partial class Autenticacion
{
    private byte[]? _credencialSesion;
    private int _fallosCambioClave;
    private DateTime _pausaCambioClave;

    internal static Dictionary<string, string> ValidarPerfil(string nombre, string? telefono, bool telefonoObligatorio)
    {
        var errores = new Dictionary<string, string>();
        if (NormalizarNombreCuenta(nombre).Length is < 2 or > 120 || nombre.Any(char.IsControl))
            errores["nombre"] = "Introduce un nombre de 2 a 120 caracteres.";
        if (!NormalizarTelefonoCuenta(telefono, out var normalizado))
            errores["telefono"] = "Introduce un número dominicano de 10 dígitos o uno con prefijo internacional.";
        else if (telefonoObligatorio && normalizado is null)
            errores["telefono"] = "Introduce un teléfono para coordinar la recogida.";
        return errores;
    }

    internal static void ValidarClave(Dictionary<string, string> errores, string clave, string? confirmar)
    {
        if (clave.Length is < 12 or > 128 || string.IsNullOrWhiteSpace(clave))
            errores["clave"] = "Usa entre 12 y 128 caracteres para la contraseña.";
        if (clave != confirmar)
            errores["confirmar"] = "Las contraseñas no coinciden.";
    }

    private static string NormalizarNombreCuenta(string nombre) =>
        string.Join(' ', nombre.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static bool NormalizarTelefonoCuenta(string? texto, out string? telefono) =>
        DatosContacto.TryNormalizarTelefono(texto, false, out telefono) ||
        DatosContacto.TryNormalizarTelefono(texto, true, out telefono);

    internal static bool TieneTelefonoValido(string? telefono) =>
        DatosContacto.TryNormalizarTelefono(telefono, false, out var normalizado) && normalizado is not null;

    private IdentidadUsuario ExigirCuentaActual() =>
        Actual is { Activo: true } cuenta ? cuenta : throw new UnauthorizedAccessException();

    // Se usa dentro de la misma transacción que realiza la escritura autorizada.
    private Usuario LeerCuentaVigente(SQLiteConnection conexion, IdentidadUsuario actor)
    {
        var marca = _credencialSesion;
        var sesion = _huella;
        if (marca is null || Actual is not { Activo: true } actual ||
            actual.Id != actor.Id || actual.Rol != actor.Rol ||
            conexion.Find<Usuario>(actor.Id) is not { Activo: true } cuenta || cuenta.Rol != actor.Rol.ToString() ||
            !CryptographicOperations.FixedTimeEquals(marca, SHA256.HashData(cuenta.Hash)))
            throw new UnauthorizedAccessException();
        if (sesion is not null && conexion.ExecuteScalar<int>("""
            SELECT EXISTS(SELECT 1 FROM Sesiones
            WHERE Huella = ? AND UsuarioId = ? AND RevocadaUtc IS NULL AND VenceUtc > ?)
            """, sesion, actor.Id, Ahora.Ticks) == 0)
            throw new UnauthorizedAccessException();
        return cuenta;
    }

    internal IdentidadUsuario ContactoCiudadanoParaSolicitud(SQLiteConnection conexion, IdentidadUsuario actor)
    {
        var cuenta = LeerCuentaVigente(conexion, actor);
        if (!DatosContacto.TryNormalizarTelefono(cuenta.Telefono, false, out var normalizado) || normalizado is null)
            throw new TelefonoCiudadanoRequeridoException();
        return Identificar(cuenta) with { Telefono = normalizado };
    }

    internal async Task<IdentidadUsuario> ActualizarPerfilAsync(string nombre, string? telefono)
    {
        await _acceso.WaitAsync();
        try
        {
            var actor = ExigirCuentaActual();
            if (ValidarPerfil(nombre, telefono, telefonoObligatorio: actor.Rol == RolUsuario.Ciudadano).Count != 0)
                throw new ArgumentException("Comprueba los datos del perfil.");
            nombre = NormalizarNombreCuenta(nombre);
            NormalizarTelefonoCuenta(telefono, out var normalizado);
            var db = await database.GetConnectionAsync();
            IdentidadUsuario? perfil = null;
            await db.RunInTransactionAsync(c =>
            {
                var vigente = LeerCuentaVigente(c, actor);
                c.Execute("UPDATE Usuarios SET Nombre = ?, Telefono = ? WHERE Id = ?", nombre, normalizado, vigente.Id);
                vigente.Nombre = nombre;
                vigente.Telefono = normalizado;
                perfil = Identificar(vigente);
            });
            return _actual = perfil!;
        }
        finally { _acceso.Release(); }
    }

    internal async Task<ResultadoCambioClave> CambiarClaveAsync(string actual, string nueva, string confirmar)
    {
        var errores = new Dictionary<string, string>();
        ValidarClave(errores, nueva, confirmar);
        if (errores.Count > 0 || string.IsNullOrWhiteSpace(actual) || actual.Length > 128 || actual == nueva)
            throw new ArgumentException("Comprueba las contraseñas.");

        await _acceso.WaitAsync();
        try
        {
            var actor = ExigirCuentaActual();
            if (Ahora < _pausaCambioClave)
                return ResultadoCambioClave.Pausa;

            var db = await database.GetConnectionAsync();
            Usuario cuenta = null!;
            await db.RunInTransactionAsync(c => cuenta = LeerCuentaVigente(c, actor));
            if (cuenta.VersionDerivacion != Version || cuenta.Iteraciones is < Iteraciones or > 5_000_000)
                throw new UnauthorizedAccessException();

            var derivada = await Task.Run(() => Derivar(actual, cuenta.Salt, cuenta.Iteraciones));
            bool coincide = CryptographicOperations.FixedTimeEquals(derivada, cuenta.Hash);
            CryptographicOperations.ZeroMemory(derivada);
            if (!coincide)
            {
                if (++_fallosCambioClave < 5)
                    return ResultadoCambioClave.Incorrecta;
                _fallosCambioClave = 0;
                _pausaCambioClave = Ahora.AddSeconds(30);
                return ResultadoCambioClave.Pausa;
            }

            var salt = RandomNumberGenerator.GetBytes(24);
            var hash = await Task.Run(() => Derivar(nueva, salt, Iteraciones));
            try
            {
                await db.RunInTransactionAsync(c =>
                {
                    var vigente = LeerCuentaVigente(c, actor);
                    if (vigente.VersionDerivacion != cuenta.VersionDerivacion || vigente.Iteraciones != cuenta.Iteraciones ||
                        !CryptographicOperations.FixedTimeEquals(vigente.Salt, cuenta.Salt) ||
                        !CryptographicOperations.FixedTimeEquals(vigente.Hash, cuenta.Hash))
                        throw new UnauthorizedAccessException();
                    c.Execute("""
                        UPDATE Usuarios SET Hash = ?, Salt = ?, Iteraciones = ?, VersionDerivacion = ? WHERE Id = ?
                        """, hash, salt, Iteraciones, Version, actor.Id);
                    Revocar(c, actor.Id);
                });
            }
            finally { CryptographicOperations.ZeroMemory(hash); }

            LimpiarIdentidad();
            return ResultadoCambioClave.Actualizada;
        }
        finally { _acceso.Release(); }
    }

    private void LimpiarIdentidad()
    {
        _actual = null;
        _huella = _credencialSesion = null;
        _vence = null;
        _fallosCambioClave = 0;
        _pausaCambioClave = default;
    }
}

internal sealed class TelefonoCiudadanoRequeridoException : InvalidOperationException
{
    internal TelefonoCiudadanoRequeridoException() : base("Completa tu teléfono en Perfil para registrar una solicitud.") { }
}
