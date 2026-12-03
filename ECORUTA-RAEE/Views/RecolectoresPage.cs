using ECORUTA_RAEE.Services;
using ECORUTA_RAEE.ViewModels;
using ECORUTA_RAEE.Models;
using static ECORUTA_RAEE.Views.TarjetasDemo;

namespace ECORUTA_RAEE.Views;

internal sealed class RecolectoresPage : ContentPage
{
    private readonly CollectionView _lista = new() { SelectionMode = SelectionMode.None, ItemSizingStrategy = ItemSizingStrategy.MeasureAllItems };
    private readonly IndicadorCargaVisual _carga = new() { Mensaje = "Cargando cuentas…" };
    private bool _cargando;

    internal RecolectoresPage(bool modal = false)
    {
        Title = "Recolectores";
        Style = Estilo("CanvasVisual");
        _lista.ItemTemplate = new DataTemplate(() => new Ficha(this));
        var estructura = new Grid { Padding = MargenPantalla, RowSpacing = EspacioGrupo,
            RowDefinitions = { new(GridLength.Auto), new(GridLength.Star) } };
        var acciones = new VerticalStackLayout
        {
            Spacing = EspacioGrupo, Children =
            {
                JornadasVisuales.Encabezado("Equipo de recolección", "Administra las cuentas de acceso al trabajo de campo.", "camion"),
                Boton("Nuevo recolector", () => Navigation.PushModalAsync(new CuentaFormPage(ModoCuenta.CrearRecolector)), true),
                _carga
            }
        };
        if (modal)
            acciones.Insert(0, new EncabezadoSecundario("Recolectores", () => Navigation.PopModalAsync()));
        estructura.Add(acciones);
        estructura.Add(_lista, row: 1);
        Content = JornadasVisuales.Fondo(estructura);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await CargarAsync();
    }

    private async Task CargarAsync()
    {
        if (_cargando)
            return;
        _cargando = true;
        _carga.Ocupado = true;
        try
        {
            await OperacionBaseDatos.EjecutarAsync(async () =>
            {
                var cuentas = await Autenticacion.Instancia.RecolectoresAsync();
                _lista.EmptyView = new MensajeVisual { Titulo = "Aún no hay recolectores",
                    Descripcion = "Usa Nuevo recolector para crear una cuenta.", Icono = "camion" };
                _lista.ItemsSource = cuentas;
            });
        }
        finally { _cargando = _carga.Ocupado = false; }
    }

    private Border TarjetaCuenta(IdentidadUsuario cuenta)
    {
        var accion = cuenta.Activo ? "Desactivar cuenta" : "Activar cuenta";
        var cambiarEstado = Boton(accion, async () =>
        {
            if (!await DisplayAlertAsync(accion,
                cuenta.Activo ? "Se revocarán las sesiones recordadas de la cuenta." : "Podrá volver a iniciar sesión.",
                "Confirmar", "Volver"))
                return;
            if (await OperacionBaseDatos.EjecutarAsync(async () =>
            {
                try { await Autenticacion.Instancia.EstadoRecolectorAsync(cuenta.Id, !cuenta.Activo); }
                catch (RecolectorConJornadasException bloqueo)
                {
                    var filas = bloqueo.Jornadas.Select(j =>
                        $"#{j.Id} · {PresentacionTexto.NombreTerritorial(j.Zona)} · {j.FechaProgramada:dd/MM/yyyy}");
                    await DisplayAlertAsync("Recolector con jornadas programadas",
                        "Reasigna o cancela estas jornadas antes de desactivar la cuenta.\n\n" + string.Join("\n", filas),
                        "Entendido");
                }
            }))
                await CargarAsync();
        });
        cambiarEstado.Style = Estilo(cuenta.Activo ? "DangerButton" : "AccionVisual");
        var editar = Boton("Editar datos", () => Navigation.PushModalAsync(new CuentaFormPage(ModoCuenta.EditarRecolector, cuenta)));
        editar.ImageSource = "ui_editar.png";
        editar.Style = Estilo("QuietAction");
        var restablecer = Boton("Restablecer contraseña", () => Navigation.PushModalAsync(new CuentaFormPage(ModoCuenta.RestablecerRecolector, cuenta)));
        restablecer.ImageSource = "ui_seguridad.png";
        restablecer.Style = Estilo("AccionVisual");
        cambiarEstado.LineBreakMode = LineBreakMode.WordWrap;
        var tarjeta = Tarjeta(
            new FilaInformacionVisual { Titulo = cuenta.Nombre, Descripcion = cuenta.Correo, Icono = "persona" },
            MensajeVisual.Crear(cuenta.Activo ? "Cuenta activa" : "Cuenta desactivada", "",
                cuenta.Activo ? "listo" : "cancelada", cuenta.Activo ? TonoVisual.Verde : TonoVisual.Neutro, compacto: true),
            new FilaInformacionVisual { Titulo = "Teléfono", Descripcion = cuenta.Telefono ?? "Sin teléfono registrado", Icono = "telefono" },
            editar, restablecer,
            cambiarEstado);
        tarjeta.Margin = new Thickness(0, 0, 0, DisenoVisual.Espacio);
        return tarjeta;
    }

    private sealed class Ficha(RecolectoresPage pagina) : ContentView
    {
        protected override void OnBindingContextChanged()
        {
            base.OnBindingContextChanged();
            Content = BindingContext is IdentidadUsuario cuenta ? pagina.TarjetaCuenta(cuenta) : null;
        }
    }
}
