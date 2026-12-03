using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.ViewModels;
using static ECORUTA_RAEE.Views.TarjetasDemo;

namespace ECORUTA_RAEE.Views;

internal sealed class PerfilFormPage : ContentPage
{
    private readonly PerfilFormViewModel _vm;
    private readonly bool _cambiarClave;
    private bool _cerrando;

    internal PerfilFormPage(IdentidadUsuario cuenta, bool cambiarClave = false, Func<Task>? continuar = null)
    {
        _cambiarClave = cambiarClave;
        Title = cambiarClave ? "Cambiar contraseña" : "Editar información personal";
        Style = Estilo("CanvasVisual");
        Shell.SetTabBarIsVisible(this, false);
        Shell.SetFlyoutBehavior(this, FlyoutBehavior.Disabled);
        BindingContext = _vm = new PerfilFormViewModel(cuenta, async guardada =>
        {
            if (Shell.Current is AppShell shell)
                shell.ActualizarEncabezado(guardada);
            await DisplayAlertAsync("Perfil actualizado", "Tus cambios se guardaron.", "Entendido");
            await Navigation.PopModalAsync();
            if (continuar is not null)
                await continuar();
        }, NavegacionCuenta.VolverAlLoginPorCambioDeClave);

        var campos = new VerticalStackLayout { Spacing = 8 };
        campos.Add(new EncabezadoSeccionVisual
        {
            Titulo = cambiarClave ? "Protege tu cuenta" : "Información personal",
            Descripcion = cambiarClave ? "Confirma tu clave actual y elige una nueva." : "Actualiza los datos permitidos de tu perfil."
        });
        if (cambiarClave)
        {
            CamposCuenta.Agregar(campos, "Contraseña actual", nameof(_vm.Actual), nameof(_vm.ErrorActual), Keyboard.Default, 128, true, "ui_seguridad.png");
            CamposCuenta.Agregar(campos, "Nueva contraseña", nameof(_vm.Nueva), nameof(_vm.ErrorNueva), Keyboard.Default, 128, true, "ui_seguridad.png");
            CamposCuenta.Agregar(campos, "Confirmar nueva contraseña", nameof(_vm.Confirmar), nameof(_vm.ErrorConfirmar), Keyboard.Default, 128, true, "ui_seguridad.png");
        }
        else
        {
            CamposCuenta.Agregar(campos, "Nombre completo", nameof(_vm.Nombre), nameof(_vm.ErrorNombre), Keyboard.Default, 120, icono: "ui_persona.png");
            campos.Add(Texto("Correo electrónico", "FieldLabel"));
            campos.Add(ConIcono("correo", Texto(cuenta.Correo)));
            CamposCuenta.Agregar(campos, cuenta.Rol == RolUsuario.Ciudadano ? "Teléfono (obligatorio)" : "Teléfono (opcional)",
                nameof(_vm.Telefono), nameof(_vm.ErrorTelefono), Keyboard.Telephone, 35, icono: "ui_telefono.png");
            campos.Add(Texto("Usa el código de país para números internacionales."));
        }

        var guardar = new Button { Text = "Guardar cambios", Style = Estilo("PrincipalVisual"),
            Command = cambiarClave ? _vm.GuardarClaveCommand : _vm.GuardarPerfilCommand };
        var cancelar = Boton("Cancelar", ConfirmarSalidaAsync);
        cancelar.Style = Estilo("QuietAction");
        campos.Add(guardar);
        campos.Add(cancelar);

        var carga = new IndicadorCargaVisual { Mensaje = "Guardando cambios…" };
        carga.SetBinding(IndicadorCargaVisual.OcupadoProperty, nameof(_vm.Ocupado));
        var aviso = new Label();
        aviso.SetBinding(Label.TextProperty, nameof(_vm.Aviso));
        CamposCuenta.PrepararError(aviso);
        _vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(_vm.Ocupado))
                campos.IsEnabled = !_vm.Ocupado;
        };

        var contenido = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = MargenPantalla, Spacing = EspacioGrupo,
                Children =
                {
                    new EncabezadoSecundario(Title, ConfirmarSalidaAsync),
                    JornadasVisuales.Encabezado(cambiarClave ? "Seguridad de la cuenta" : "Tus datos",
                        cambiarClave ? "El cambio conserva las protecciones actuales de sesión." : "Correo y contacto asociados a tu cuenta.",
                        cambiarClave ? "seguridad" : "persona"),
                    Tarjeta(campos), carga, aviso
                }
            }
        };
        Content = JornadasVisuales.Fondo(contenido);
    }

    private async Task ConfirmarSalidaAsync()
    {
        if (_cerrando || _vm.Ocupado)
            return;
        _cerrando = true;
        try
        {
            if ((_cambiarClave ? _vm.HayClaves : _vm.HayCambiosPersonales) &&
                !await DisplayAlertAsync("Cambios sin guardar", "Si sales de este formulario se perderá el borrador.", "Descartar", "Seguir editando"))
                return;
            if (Navigation.ModalStack.LastOrDefault() == this)
                await Navigation.PopModalAsync();
        }
        finally { _cerrando = false; }
    }

    protected override bool OnBackButtonPressed()
    {
        _ = ConfirmarSalidaAsync();
        return true;
    }
}
