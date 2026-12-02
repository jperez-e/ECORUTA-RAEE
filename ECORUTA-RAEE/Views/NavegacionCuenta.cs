using ECORUTA_RAEE.Services;
using ECORUTA_RAEE.Models;
using Microsoft.Maui.Storage;

namespace ECORUTA_RAEE.Views;

internal static class NavegacionCuenta
{
    private const string ClaveSesion = "ecoruta.sesion.v1";

    internal static async Task<bool> RestaurarAsync(DiagnosticoArranque diagnostico)
    {
        diagnostico.Etapa("leer-almacen-seguro");
        string? token;
        try { token = await SecureStorage.Default.GetAsync(ClaveSesion); }
        catch (Exception error)
        {
            diagnostico.RegistrarError(error);
            diagnostico.Etapa("limpiar-almacen-seguro");
            SecureStorage.Default.Remove(ClaveSesion);
            return false;
        }
        if (token is null)
        {
            diagnostico.Etapa("sin-sesion-recordada");
            return false;
        }
        diagnostico.Etapa("restaurar-sesion");
        if (await Autenticacion.Instancia.RestaurarAsync(token, diagnostico) is null)
        {
            diagnostico.Etapa("limpiar-sesion-no-valida");
            SecureStorage.Default.Remove(ClaveSesion);
            return false;
        }
        return true;
    }

    internal static async Task<bool> EntrarAsync(string correo, string clave, bool recordar)
    {
        var (identidad, token) = await Autenticacion.Instancia.EntrarAsync(correo, clave, recordar);
        if (identidad is null)
            return false;

        try
        {
            SecureStorage.Default.Remove(ClaveSesion);
            if (token is not null)
                await SecureStorage.Default.SetAsync(ClaveSesion, token);
        }
        catch (Exception)
        {
            await Autenticacion.Instancia.SalirAsync();
            throw;
        }

        AbrirPortada();
        return true;
    }

    internal static async Task SalirAsync()
    {
        await Autenticacion.Instancia.SalirAsync();
        try { SecureStorage.Default.Remove(ClaveSesion); }
        finally { MostrarLogin(); }
    }

    internal static void MostrarLogin() => Ventana.Page = new NavigationPage(new LoginPage());

    internal static async Task AbrirNuevaSolicitudAsync(Page pagina)
    {
        var shell = Shell.Current;
        if (Autenticacion.Instancia.Actual is not { Rol: RolUsuario.Ciudadano } cuenta || shell is null)
            return;
        Task AbrirAsync() => Shell.Current == shell && Autenticacion.Instancia.Actual?.Id == cuenta.Id
            ? shell.GoToAsync(nameof(SolicitudFormPage)) : Task.CompletedTask;
        if (Autenticacion.TieneTelefonoValido(cuenta.Telefono))
            await AbrirAsync();
        else
            await SolicitarTelefonoAsync(pagina, AbrirAsync);
    }

    internal static async Task SolicitarTelefonoAsync(Page pagina, Func<Task>? continuar = null)
    {
        if (Autenticacion.Instancia.Actual is not { Rol: RolUsuario.Ciudadano } cuenta)
            return;
        if (await pagina.DisplayAlertAsync("Completa tu perfil",
                "Añade un teléfono válido para que podamos coordinar la recogida.", "Completar perfil", "Ahora no") &&
            Autenticacion.Instancia.Actual?.Id == cuenta.Id)
            await pagina.Navigation.PushModalAsync(new PerfilFormPage(cuenta, continuar: continuar));
    }

    internal static void VolverAlLoginPorCambioDeClave()
    {
        try { SecureStorage.Default.Remove(ClaveSesion); }
        catch (Exception) { /* SQLite ya revocó el token, incluida una copia que no pueda eliminarse. */ }
        Ventana.Page = new NavigationPage(new LoginPage("Inicia sesión de nuevo con tu contraseña nueva."));
    }

    private static Window Ventana => Application.Current!.Windows[0];
    internal static bool AbrirPortada()
    {
        if (Autenticacion.Instancia.Actual is not { } identidad)
            return false;
        Ventana.Page = new AppShell(identidad);
        return true;
    }
} 
