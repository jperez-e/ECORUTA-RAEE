using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using static ECORUTA_RAEE.Views.DisenoVisual;
using static ECORUTA_RAEE.Views.TarjetasDemo;

namespace ECORUTA_RAEE.Views;

public sealed record AccionPanelVisual(string Titulo, string Icono, ICommand Comando,
    object? Parametro = null, bool Destructiva = false);

/// <summary>Presentación modal de comandos. Cada comando conserva su validación y confirmación originales.</summary>
public sealed class PanelAccionesVisual : ContentPage
{
    public static readonly BindableProperty DescripcionProperty = Propiedad<PanelAccionesVisual, string>(
        nameof(Descripcion), "", (v, n) => v._encabezado.Descripcion = n);
    public static readonly BindableProperty AccionesProperty = Propiedad<PanelAccionesVisual, IEnumerable<AccionPanelVisual>?>(
        nameof(Acciones), null, (v, _) => v.CargarAcciones());
    public string Descripcion { get => (string)GetValue(DescripcionProperty); set => SetValue(DescripcionProperty, value); }
    public IEnumerable<AccionPanelVisual>? Acciones { get => (IEnumerable<AccionPanelVisual>?)GetValue(AccionesProperty); set => SetValue(AccionesProperty, value); }

    private readonly EncabezadoSeccionVisual _encabezado = new();
    private readonly VerticalStackLayout _acciones = new() { Spacing = Espacio };
    private readonly Border _superficie;
    private bool _procesando;
    internal Action? RestaurarFoco { get; init; }

    public PanelAccionesVisual()
    {
        BackgroundColor = Colors.Transparent;
        _encabezado.SetBinding(EncabezadoSeccionVisual.TituloProperty, new Binding(nameof(Title), source: this));
        var cerrar = new ImageButton { Source = "ui_cerrar.png", Style = Estilo("VisualIconButton"), VerticalOptions = LayoutOptions.Start };
        SemanticProperties.SetDescription(cerrar, "Cerrar acciones");
        cerrar.Clicked += async (_, _) => await CerrarAsync();

        _superficie = Tarjeta(Fila(_encabezado, cerrar, izquierdaFlexible: true), _acciones);
        var marco = new Grid
        {
            BackgroundColor = ColorRecurso("SheetBackdrop"), SafeAreaEdges = SafeAreaEdges.All,
            RowDefinitions = { new(GridLength.Star), new(GridLength.Auto) }
        };
        var desplazamiento = new ScrollView { Content = _superficie };
        marco.Add(desplazamiento, row: 1);
        Content = marco;
        SizeChanged += (_, _) => desplazamiento.MaximumHeightRequest = Height > 0 ? Height * .82 : double.PositiveInfinity;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        CargarAcciones();
        _ = MostrarCambioAsync(_superficie);
    }

    protected override bool OnBackButtonPressed()
    {
        _ = CerrarAsync();
        return true;
    }

    private void CargarAcciones()
    {
        _acciones.Clear();
        foreach (var accion in Acciones ?? [])
        {
            var boton = new Button
            {
                Text = accion.Titulo, Style = Estilo(accion.Destructiva ? "DangerAction" : EstiloAccion(accion.Titulo)),
                ImageSource = $"ui_{accion.Icono}.png", LineBreakMode = LineBreakMode.WordWrap,
                IsEnabled = accion.Comando.CanExecute(accion.Parametro)
            };
            boton.Clicked += async (_, _) => await CerrarAsync(accion);
            _acciones.Add(boton);
        }
    }

    private static string EstiloAccion(string titulo) => titulo switch
    {
        "Reprogramar" or "Autorizar reprogramación" => "NavigationAction",
        "Reportar inconformidad" or "Registrar incidencia" => "WarningAction",
        "Confirmar recogida" or "Registrar recogida" => "SuccessAction",
        _ => "AccionVisual"
    };

    private async Task CerrarAsync(AccionPanelVisual? accion = null)
    {
        if (_procesando || !ReferenceEquals(Navigation.ModalStack.LastOrDefault(), this) ||
            (accion is not null && !accion.Comando.CanExecute(accion.Parametro)))
            return;

        _procesando = true;
        var anfitrion = Navigation.ModalStack.Reverse().Skip(1).FirstOrDefault()
            ?? Navigation.NavigationStack.LastOrDefault() ?? Shell.Current?.CurrentPage;
        try
        {
            await Navigation.PopModalAsync(animated: false);
            if (accion is null)
                RestaurarFoco?.Invoke();
            else if (accion.Comando.CanExecute(accion.Parametro))
            {
                if (accion.Comando is IAsyncRelayCommand asincrono)
                    await asincrono.ExecuteAsync(accion.Parametro);
                else
                    accion.Comando.Execute(accion.Parametro);
            }
        }
        catch (Exception)
        {
            await (anfitrion ?? this).DisplayAlertAsync("Acción no disponible", "Vuelve a intentarlo.", "Entendido");
        }
        finally { _procesando = false; }
    }
}
