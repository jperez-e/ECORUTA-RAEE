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

    private readonly PanelExpandibleVisual _panel = new(decorado: false);
    private readonly VerticalStackLayout _campos = new() { Spacing = 6 };

    internal void Destacar(View? campoAdicional = null)
    {
        _panel.Destacar();
        if (campoAdicional is not null)
            _campos.Insert(0, campoAdicional);
    }

    public double AlturaMaximaCampos
    {
        get => _panel.Cuerpo is ScrollView scroll ? scroll.MaximumHeightRequest : double.PositiveInfinity;
        set
        {
            if (_panel.Cuerpo is not ScrollView scroll)
            {
                var campos = _panel.Cuerpo;
                _panel.Cuerpo = null;
                scroll = new ScrollView { Content = campos };
                _panel.Cuerpo = scroll;
            }
            scroll.MaximumHeightRequest = value;
        }
    }

    public bool Colapsable
    {
        get => _panel.Colapsable;
        set => _panel.Colapsable = value;
    }

    public FiltrosTerritorialesView()
    {
        _panel.SetBinding(PanelExpandibleVisual.TituloProperty, nameof(FiltrosTerritorialesViewModel.Resumen),
            stringFormat: "Filtros territoriales · {0}");
        _campos.Add(Campo("Provincia o Distrito Nacional", nameof(FiltrosTerritorialesViewModel.Provincias),
            nameof(FiltrosTerritorialesViewModel.Provincia)));
        _campos.Add(Campo("Municipio", nameof(FiltrosTerritorialesViewModel.Municipios),
            nameof(FiltrosTerritorialesViewModel.Municipio), nameof(FiltrosTerritorialesViewModel.MostrarMunicipios)));
        _campos.Add(Campo("Distrito municipal", nameof(FiltrosTerritorialesViewModel.Distritos),
            nameof(FiltrosTerritorialesViewModel.Distrito), nameof(FiltrosTerritorialesViewModel.MostrarDistritos)));
        var restablecer = new Button { Text = "Restablecer filtros", Style = Estilo("QuietAction") };
        restablecer.SetBinding(Button.CommandProperty, new Binding(nameof(RestablecerCommand), source: this));
        _campos.Add(restablecer);
        _panel.Cuerpo = _campos;
        Content = _panel;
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
