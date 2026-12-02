using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ECORUTA_RAEE.Services;
using ECORUTA_RAEE.Views;

namespace ECORUTA_RAEE.ViewModels;

public partial class LoginViewModel : ObservableObject
{
    private static readonly TimeSpan EsperaAcceso = TimeSpan.FromSeconds(15);
    private Task<DestinoAcceso?>? _preparacion;
    private DiagnosticoArranque? _diagnostico;

    private enum DestinoAcceso { ConfigurarGestor, Login, SesionRestaurada }

    [ObservableProperty] private string correo = "";
    [ObservableProperty] private string contrasena = "";
    [ObservableProperty] private bool recordar;
    [ObservableProperty] private bool ocupado;
    [ObservableProperty] private bool requiereGestor;
    [ObservableProperty] private bool listo;
    [ObservableProperty] private string errorCorreo = "";
    [ObservableProperty] private string errorClave = "";
    [ObservableProperty] private string mensajeError = "";


    internal async Task PrepararAsync(bool restaurar)
    {
        if (Ocupado)
            return;
        Ocupado = true;
        try
        {
            MensajeError = "";
            if (_preparacion is { IsCompletedSuccessfully: true } anterior && await anterior is null)
                _preparacion = null;

            if (_preparacion is null)
            {
                var diagnostico = _diagnostico = new DiagnosticoArranque();
                diagnostico.Etapa("inicio");
#if ANDROID
                // Mantiene la vista receptiva incluso si una API de almacenamiento se bloquea antes de devolver su tarea.
                _preparacion = Task.Run(() => ConsultarDestinoAsync(restaurar, diagnostico));
#else
                _preparacion = ConsultarDestinoAsync(restaurar, diagnostico);
#endif
            }

            // Reintentar espera la misma tarea mientras siga activa. Ninguna consulta abre Shell por su cuenta.
            var destino = await _preparacion.WaitAsync(EsperaAcceso);
            if (destino is null)
            {
                _preparacion = null;
                MostrarError("No se pudo preparar el acceso. Vuelve a intentarlo.");
                return;
            }
            if (destino == DestinoAcceso.SesionRestaurada)
            {
                _diagnostico?.Etapa("abrir-portada-autenticada");
                if (!NavegacionCuenta.AbrirPortada())
                    MostrarError("La sesión recordada venció. Pulsa Reintentar para iniciar sesión.");
                _preparacion = null;
                return;
            }

            _preparacion = null;
            RequiereGestor = destino == DestinoAcceso.ConfigurarGestor;
            _diagnostico?.Etapa(RequiereGestor ? "mostrar-configuracion-gestor" : "mostrar-login");
            Listo = true;
        }
        catch (TimeoutException error)
        {
            _diagnostico?.RegistrarError(error);
            MostrarError("El acceso está tardando más de lo esperado. Pulsa Reintentar. Si continúa, cierra y abre la aplicación.");
        }
        catch (Exception error)
        {
            _diagnostico?.RegistrarError(error);
            MostrarError("No se pudo preparar el acceso. Vuelve a intentarlo.");
        }
        finally { Ocupado = false; }
    }

    private static async Task<DestinoAcceso?> ConsultarDestinoAsync(bool restaurar, DiagnosticoArranque diagnostico)
    {
        try
        {
            if (restaurar && await NavegacionCuenta.RestaurarAsync(diagnostico))
            {
                diagnostico.Etapa("sesion-validada");
                return DestinoAcceso.SesionRestaurada;
            }

            return await Autenticacion.Instancia.RequiereGestorAsync(diagnostico)
                ? DestinoAcceso.ConfigurarGestor : DestinoAcceso.Login;
        }
        catch (Exception error)
        {
            diagnostico.RegistrarError(error);
            return null;
        }
    }

    private void MostrarError(string mensaje)
    {
        Listo = false;
        MensajeError = mensaje;
    }

    [RelayCommand]
    private async Task IniciarSesionAsync()
    {
        if (Ocupado || !Listo || RequiereGestor)
            return;
        ErrorCorreo = string.IsNullOrWhiteSpace(Correo) ? "Introduce tu correo electrónico." : "";
        ErrorClave = string.IsNullOrEmpty(Contrasena) ? "Introduce tu contraseña." : "";
        MensajeError = "";
        if (ErrorCorreo.Length > 0 || ErrorClave.Length > 0)
            return;
        Ocupado = true;
        try
        {
            if (!await NavegacionCuenta.EntrarAsync(Correo, Contrasena, Recordar))
                MensajeError = "No se pudo iniciar sesión. Comprueba tus datos o espera unos segundos antes de volver a intentarlo.";
            else
                Contrasena = "";
        }
        catch (Exception)
        {
            MensajeError = "No se pudo iniciar sesión. Reintenta y, si el problema continúa, desmarca Recordar sesión.";
        }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private Task ReintentarAsync() => PrepararAsync(restaurar: true);
}
