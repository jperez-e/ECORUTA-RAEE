using System.Windows.Input;
using ECORUTA_RAEE.ViewModels;
using static ECORUTA_RAEE.Views.TarjetasDemo;

namespace ECORUTA_RAEE.Views;

public sealed class FiltrosTerritorialesView : ContentView
{
    public static readonly BindableProperty RestablecerCommandProperty = BindableProperty.Create(
        nameof(RestablecerCommand), typeof(ICommand), typeof(FiltrosTerritorialesView));

    public ICommand? RestablecerCommand
    {
        get => (ICommand?)GetValue(RestablecerCommandProperty);
        set => SetValue(RestablecerCommandProperty, value);
    }

    private readonly Button _alternar = new() { Style = Estilo("AccionVisual"), LineBreakMode = LineBreakMode.WordWrap };
    private readonly ContentView _panel = new() { IsVisible = false };

    public double AlturaMaximaCampos
    {
        get => _panel.Content is ScrollView scroll ? scroll.MaximumHeightRequest : double.PositiveInfinity;
        set
        {
            if (_panel.Content is not ScrollView scroll)
            {
                var campos = _panel.Content;
                _panel.Content = null;
                scroll = new ScrollView { Content = campos };
                _panel.Content = scroll;
            }
            scroll.MaximumHeightRequest = value;
        }
    }

    public bool Colapsable
    {
        get => _alternar.IsVisible;
        set
        {
            _alternar.IsVisible = value;
            _panel.IsVisible = !value;
        }
    }

    public FiltrosTerritorialesView()
    {
        _alternar.SetBinding(Button.TextProperty, nameof(FiltrosTerritorialesViewModel.Resumen),
            stringFormat: "Filtros territoriales · {0}");
        _alternar.Clicked += (_, _) => _panel.IsVisible = !_panel.IsVisible;
        var campos = new VerticalStackLayout { Spacing = 6 };
        campos.Add(Campo("Provincia o Distrito Nacional", nameof(FiltrosTerritorialesViewModel.Provincias),
            nameof(FiltrosTerritorialesViewModel.Provincia)));
        campos.Add(Campo("Municipio", nameof(FiltrosTerritorialesViewModel.Municipios),
            nameof(FiltrosTerritorialesViewModel.Municipio), nameof(FiltrosTerritorialesViewModel.MostrarMunicipios)));
        campos.Add(Campo("Distrito municipal", nameof(FiltrosTerritorialesViewModel.Distritos),
            nameof(FiltrosTerritorialesViewModel.Distrito), nameof(FiltrosTerritorialesViewModel.MostrarDistritos)));
        var restablecer = new Button { Text = "Restablecer filtros", Style = Estilo("QuietAction") };
        restablecer.SetBinding(Button.CommandProperty, new Binding(nameof(RestablecerCommand), source: this));
        campos.Add(restablecer);
        _panel.Content = campos;
        Content = new VerticalStackLayout { Spacing = 6, Children = { _alternar, _panel } };
    }

    private static View Campo(string titulo, string opciones, string seleccion, string? visible = null)
    {
        var selector = new Picker { Title = titulo, MinimumHeightRequest = 48,
            ItemDisplayBinding = Binding.Create(static (OpcionFiltroTerritorial opcion) => opcion.Nombre) };
        SemanticProperties.SetDescription(selector, titulo);
        selector.SetBinding(Picker.ItemsSourceProperty, opciones);
        selector.SetBinding(Picker.SelectedItemProperty, seleccion, BindingMode.TwoWay);
        var fila = new VerticalStackLayout { Spacing = 4, Children = { Texto(titulo, "FieldLabel"), new MarcoCampo { Content = selector } } };
        if (visible is not null)
            fila.SetBinding(IsVisibleProperty, visible);
        return fila;
    }
}
