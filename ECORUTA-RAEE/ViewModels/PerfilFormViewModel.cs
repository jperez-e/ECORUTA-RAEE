using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.Services;

namespace ECORUTA_RAEE.ViewModels;

internal sealed partial class PerfilFormViewModel(
    IdentidadUsuario cuenta, Func<IdentidadUsuario, Task> perfilGuardado, Action claveCambiada) : ObservableObject
{
    [ObservableProperty] private string nombre = cuenta.Nombre;
    [ObservableProperty] private string telefono = cuenta.Telefono ?? "";
    [ObservableProperty] private string actual = "";
    [ObservableProperty] private string nueva = "";
    [ObservableProperty] private string confirmar = "";
    [ObservableProperty] private string errorNombre = "";
    [ObservableProperty] private string errorTelefono = "";
    [ObservableProperty] private string errorActual = "";
    [ObservableProperty] private string errorNueva = "";
    [ObservableProperty] private string errorConfirmar = "";
    [ObservableProperty] private string aviso = "";
    [ObservableProperty] private bool ocupado;

    internal bool HayCambiosPersonales => Nombre != cuenta.Nombre || Telefono != (cuenta.Telefono ?? "");
    internal bool HayClaves => Actual.Length + Nueva.Length + Confirmar.Length > 0;

    partial void OnNombreChanged(string value) => ErrorNombre = "";
    partial void OnTelefonoChanged(string value) => ErrorTelefono = "";
    partial void OnActualChanged(string value) => ErrorActual = "";
    partial void OnNuevaChanged(string value) => ErrorNueva = "";
    partial void OnConfirmarChanged(string value) => ErrorConfirmar = "";

    [RelayCommand]
    private async Task GuardarPerfilAsync()
    {
        if (Ocupado)
            return;
        Aviso = "";
        var errores = Autenticacion.ValidarPerfil(Nombre, Telefono, cuenta.Rol == RolUsuario.Ciudadano);
        ErrorNombre = errores.GetValueOrDefault("nombre") ?? "";
        ErrorTelefono = errores.GetValueOrDefault("telefono") ?? "";
        if (errores.Count > 0)
            return;

        Ocupado = true;
        try
        {
            var guardada = await Autenticacion.Instancia.ActualizarPerfilAsync(Nombre, Telefono);
            await perfilGuardado(guardada);
        }
        catch (UnauthorizedAccessException) { Aviso = "La sesión ya no permite actualizar el perfil. Vuelve a iniciar sesión."; }
        catch (Exception) { Aviso = "No se pudo guardar el perfil. Vuelve a intentarlo."; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private async Task GuardarClaveAsync()
    {
        if (Ocupado)
            return;
        Aviso = "";
        var errores = new Dictionary<string, string>();
        Autenticacion.ValidarClave(errores, Nueva, Confirmar);
        ErrorActual = string.IsNullOrWhiteSpace(Actual) ? "Introduce tu contraseña actual." : "";
        ErrorNueva = errores.GetValueOrDefault("clave") ??
            (Nueva == Actual && Nueva.Length > 0 ? "Usa una contraseña diferente de la actual." : "");
        ErrorConfirmar = errores.GetValueOrDefault("confirmar") ?? "";
        if (ErrorActual.Length + ErrorNueva.Length + ErrorConfirmar.Length > 0)
            return;

        Ocupado = true;
        try
        {
            var resultado = await Autenticacion.Instancia.CambiarClaveAsync(Actual, Nueva, Confirmar);
            switch (resultado)
            {
                case ResultadoCambioClave.Incorrecta:
                    ErrorActual = "La contraseña actual es incorrecta.";
                    break;
                case ResultadoCambioClave.Pausa:
                    ErrorActual = "Demasiados intentos. Espera 30 segundos antes de volver a intentarlo.";
                    break;
                case ResultadoCambioClave.Actualizada:
                    Actual = Nueva = Confirmar = "";
                    claveCambiada();
                    break;
            }
        }
        catch (UnauthorizedAccessException) { Aviso = "La sesión ya no permite cambiar la contraseña. Vuelve a iniciar sesión."; }
        catch (Exception) { Aviso = "No se pudo cambiar la contraseña. Vuelve a intentarlo."; }
        finally { Ocupado = false; }
    }
}
