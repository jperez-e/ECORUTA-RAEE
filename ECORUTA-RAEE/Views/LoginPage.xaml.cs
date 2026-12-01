using ECORUTA_RAEE.ViewModels;

namespace ECORUTA_RAEE.Views;

public partial class LoginPage : ContentPage
{
    private readonly LoginViewModel _vm = new();
    private bool _primeraVez = true;
    private bool _abriendoCuenta;
    private string? _avisoDeEntrada;

    public LoginPage()
    {
        InitializeComponent();
        BindingContext = _vm;
        CamposCuenta.ConfigurarVisibilidad(ClaveEntry, VerClave);
        CamposCuenta.PrepararError(ErrorCorreo);
        CamposCuenta.PrepararError(ErrorClave);
        CamposCuenta.PrepararError(Mensaje);
        _vm.PropertyChanged += (_, _) => ActualizarPantalla();
        ActualizarPantalla();
    }

    internal LoginPage(string aviso) : this() => _avisoDeEntrada = aviso;

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        bool restaurar = _primeraVez;
        _primeraVez = false;
        await _vm.PrepararAsync(restaurar);
        if (_avisoDeEntrada is { } aviso)
        {
            _avisoDeEntrada = null;
            await DisplayAlertAsync("Contraseña actualizada", aviso, "Entendido");
        }
    }

    private void ActualizarPantalla()
    {
        Campos.IsVisible = _vm.Listo && !_vm.RequiereGestor;
        Campos.IsEnabled = !_vm.Ocupado;
        AvisoInicial.IsVisible = _vm.Listo && _vm.RequiereGestor;
        Configurar.IsVisible = AvisoInicial.IsVisible && !_vm.Ocupado;
        Registro.IsVisible = Campos.IsVisible && !_vm.Ocupado;
        Reintentar.IsVisible = !_vm.Ocupado && !_vm.Listo && _vm.MensajeError.Length > 0;
    }

    private void Correo_Completed(object? sender, EventArgs e) => ClaveEntry.Focus();
    private async void Clave_Completed(object? sender, EventArgs e) => await _vm.IniciarSesionCommand.ExecuteAsync(null);

    private async void Registro_Clicked(object? sender, EventArgs e) => await AbrirCuentaAsync(ModoCuenta.Ciudadano);

    private async void Configurar_Clicked(object? sender, EventArgs e) => await AbrirCuentaAsync(ModoCuenta.Inicial);

    private async Task AbrirCuentaAsync(ModoCuenta modo)
    {
        if (_abriendoCuenta || _vm.Ocupado || !_vm.Listo || _vm.RequiereGestor != (modo == ModoCuenta.Inicial) ||
            Navigation.NavigationStack.LastOrDefault() != this)
            return;

        _abriendoCuenta = true;
        try { await Navigation.PushAsync(new CuentaFormPage(modo)); }
        finally { _abriendoCuenta = false; }
    }
}
