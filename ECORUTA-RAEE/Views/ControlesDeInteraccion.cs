using System.Windows.Input;
using static ECORUTA_RAEE.Views.DisenoVisual;
using static ECORUTA_RAEE.Views.TarjetasDemo;

namespace ECORUTA_RAEE.Views;

public sealed class BarraProgresoVisual : ContentView
{
    public static readonly BindableProperty EtiquetaProperty = Propiedad<BarraProgresoVisual, string>(nameof(Etiqueta), "", Cambiar);
    public static readonly BindableProperty UnidadProperty = Propiedad<BarraProgresoVisual, string>(nameof(Unidad), "", Cambiar);
    public static readonly BindableProperty ValorProperty = Propiedad<BarraProgresoVisual, double>(nameof(Valor), 0, Cambiar);
    public static readonly BindableProperty MetaProperty = Propiedad<BarraProgresoVisual, double>(nameof(Meta), 0, Cambiar);
    public static readonly BindableProperty TonoProperty = Propiedad<BarraProgresoVisual, TonoVisual>(nameof(Tono), TonoVisual.Verde, Cambiar);

    public string Etiqueta { get => (string)GetValue(EtiquetaProperty); set => SetValue(EtiquetaProperty, value); }
    public string Unidad { get => (string)GetValue(UnidadProperty); set => SetValue(UnidadProperty, value); }
    public double Valor { get => (double)GetValue(ValorProperty); set => SetValue(ValorProperty, value); }
    public double Meta { get => (double)GetValue(MetaProperty); set => SetValue(MetaProperty, value); }
    public TonoVisual Tono { get => (TonoVisual)GetValue(TonoProperty); set => SetValue(TonoProperty, value); }

    private readonly Label _texto = Texto("", "VisualLabelStrong");
    private readonly ProgressBar _barra = new() { Style = Estilo("ProgressTrack") };

    public BarraProgresoVisual()
    {
        AutomationProperties.SetIsInAccessibleTree(_barra, false);
        Content = new VerticalStackLayout { Spacing = 4, Children = { _texto, _barra } };
        Actualizar();
    }

    private static void Cambiar<T>(BarraProgresoVisual vista, T valor) => vista.Actualizar();

    private void Actualizar()
    {
        var claro = Tono switch
        {
            TonoVisual.Azul => "SemanticBlue",
            TonoVisual.Ambar => "SemanticAmberTrack",
            TonoVisual.Violeta => "SemanticViolet",
            TonoVisual.Error => "ErrorColor",
            TonoVisual.Neutro => "TextSecondary",
            _ => "AccentGreen"
        };
        var oscuro = Tono switch
        {
            TonoVisual.Azul => "NightBlue",
            TonoVisual.Ambar => "NightAmber",
            TonoVisual.Violeta => "NightViolet",
            TonoVisual.Error => "NightError",
            TonoVisual.Neutro => "NightMuted",
            _ => "NightGreen"
        };
        _barra.SetAppThemeColor(ProgressBar.ProgressColorProperty, ColorRecurso(claro), ColorRecurso(oscuro));
        bool tieneMeta = double.IsFinite(Meta) && Meta > 0 && double.IsFinite(Valor);
        _barra.IsVisible = tieneMeta;
        _barra.Progress = tieneMeta ? Math.Clamp(Valor / Meta, 0, 1) : 0;
        string valor = tieneMeta ? $"{Valor:0.##} de {Meta:0.##}" : "Sin meta disponible";
        _texto.Text = string.IsNullOrWhiteSpace(Unidad) || !tieneMeta ? $"{Etiqueta} · {valor}" : $"{Etiqueta} · {valor} {Unidad}";
    }
}

public sealed class MedidorUmbralesVisual : ContentView
{
    private readonly BarraProgresoVisual _cantidad = new() { Etiqueta = "Solicitudes", Tono = TonoVisual.Verde };
    private readonly BarraProgresoVisual _peso = new() { Etiqueta = "Peso estimado", Unidad = "kg", Tono = TonoVisual.Azul };

    public static readonly BindableProperty CantidadProperty = Propiedad<MedidorUmbralesVisual, int>(nameof(Cantidad), 0, (v, n) => v._cantidad.Valor = n);
    public static readonly BindableProperty MetaCantidadProperty = Propiedad<MedidorUmbralesVisual, int>(nameof(MetaCantidad), 0, (v, n) => v._cantidad.Meta = n);
    public static readonly BindableProperty PesoProperty = Propiedad<MedidorUmbralesVisual, double>(nameof(Peso), 0, (v, n) => v._peso.Valor = n);
    public static readonly BindableProperty MetaPesoProperty = Propiedad<MedidorUmbralesVisual, double>(nameof(MetaPeso), 0, (v, n) => v._peso.Meta = n);
    public int Cantidad { get => (int)GetValue(CantidadProperty); set => SetValue(CantidadProperty, value); }
    public int MetaCantidad { get => (int)GetValue(MetaCantidadProperty); set => SetValue(MetaCantidadProperty, value); }
    public double Peso { get => (double)GetValue(PesoProperty); set => SetValue(PesoProperty, value); }
    public double MetaPeso { get => (double)GetValue(MetaPesoProperty); set => SetValue(MetaPesoProperty, value); }

    public MedidorUmbralesVisual() => Content = new VerticalStackLayout { Spacing = Espacio, Children = { _cantidad, _peso } };
}

public sealed class PanelExpandibleVisual : ContentView
{
    public static readonly BindableProperty TituloProperty = Propiedad<PanelExpandibleVisual, string>(nameof(Titulo), "", (v, n) => v._boton.Text = n);
    public static readonly BindableProperty CuerpoProperty = Propiedad<PanelExpandibleVisual, View?>(nameof(Cuerpo), null, (v, n) => v._panel.Content = n);
    public static readonly BindableProperty ExpandidoProperty = Propiedad<PanelExpandibleVisual, bool>(
        nameof(Expandido), false, (v, _) => v.Actualizar(), BindingMode.TwoWay);
    public static readonly BindableProperty ColapsableProperty = Propiedad<PanelExpandibleVisual, bool>(
        nameof(Colapsable), true, (v, _) => v.Actualizar());
    public string Titulo { get => (string)GetValue(TituloProperty); set => SetValue(TituloProperty, value); }
    public View? Cuerpo { get => (View?)GetValue(CuerpoProperty); set => SetValue(CuerpoProperty, value); }
    public bool Expandido { get => (bool)GetValue(ExpandidoProperty); set => SetValue(ExpandidoProperty, value); }
    public bool Colapsable { get => (bool)GetValue(ColapsableProperty); set => SetValue(ColapsableProperty, value); }

    private readonly Button _boton = new() { Style = Estilo("AccionVisual") };
    private readonly ContentView _panel = new();
    private bool _decorado;

    internal void Destacar()
    {
        _decorado = true;
        Actualizar();
    }

    public PanelExpandibleVisual() : this(decorado: true) { }

    internal PanelExpandibleVisual(bool decorado)
    {
        _decorado = decorado;
        _boton.ContentLayout = new Button.ButtonContentLayout(Button.ButtonContentLayout.ImagePosition.Right, Espacio);
        _boton.Clicked += (_, _) => Expandido = !Expandido;
        Content = new VerticalStackLayout { Spacing = decorado ? Espacio : 6, Children = { _boton, _panel } };
        Actualizar();
    }

    private void Actualizar()
    {
        _boton.IsVisible = Colapsable;
        _panel.IsVisible = !Colapsable || Expandido;
        SemanticProperties.SetHint(_boton, Expandido ? "Contraer sección" : "Expandir sección");
        if (_decorado)
        {
            _boton.ImageSource = Expandido ? "ui_contraer.png" : "ui_expandir.png";
            if (Colapsable && Expandido)
                _ = MostrarCambioAsync(_panel);
        }
    }
}

public sealed class SelectorSegmentadoVisual : ContentView
{
    public static readonly BindableProperty OpcionesProperty = Propiedad<SelectorSegmentadoVisual, IEnumerable<string>?>(
        nameof(Opciones), null, (vista, _) => vista.CrearOpciones());
    public static readonly BindableProperty SeleccionProperty = Propiedad<SelectorSegmentadoVisual, string?>(
        nameof(Seleccion), null, (vista, _) => vista.ActualizarSeleccion(), BindingMode.TwoWay);
    public static readonly BindableProperty ComandoProperty = Propiedad<SelectorSegmentadoVisual, ICommand?>(nameof(Comando), null);
    public IEnumerable<string>? Opciones { get => (IEnumerable<string>?)GetValue(OpcionesProperty); set => SetValue(OpcionesProperty, value); }
    public string? Seleccion { get => (string?)GetValue(SeleccionProperty); set => SetValue(SeleccionProperty, value); }
    public ICommand? Comando { get => (ICommand?)GetValue(ComandoProperty); set => SetValue(ComandoProperty, value); }

    private readonly string _grupo = $"segmentos-{Guid.NewGuid():N}";
    private readonly FlexLayout _fila = new() { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };
    private bool _sincronizando;

    public SelectorSegmentadoVisual() => Content = _fila;

    private void CrearOpciones()
    {
        _fila.Children.Clear();
        foreach (var opcion in (Opciones ?? []).Where(o => !string.IsNullOrWhiteSpace(o)).Distinct())
        {
            var boton = new RadioButton
            {
                GroupName = _grupo, Content = opcion, Value = opcion, MinimumHeightRequest = Toque, MinimumWidthRequest = Toque,
                Margin = new Thickness(0, 0, Espacio, 4), FontFamily = "ManropeSemiBold"
            };
            boton.SetAppThemeColor(RadioButton.TextColorProperty, ColorRecurso("TextPrimary"), ColorRecurso("NightInk"));
            boton.CheckedChanged += (_, e) =>
            {
                PintarSeleccion(boton);
                if (e.Value && !_sincronizando)
                {
                    Seleccion = opcion;
                    if (Comando?.CanExecute(opcion) == true)
                        Comando.Execute(opcion);
                }
            };
            _fila.Add(boton);
        }
        ActualizarSeleccion();
    }

    private void ActualizarSeleccion()
    {
        _sincronizando = true;
        try
        {
            foreach (var boton in _fila.Children.OfType<RadioButton>())
            {
                boton.IsChecked = Equals(boton.Value, Seleccion);
                PintarSeleccion(boton);
            }
        }
        finally { _sincronizando = false; }
    }

    private static void PintarSeleccion(RadioButton boton)
    {
        boton.SetAppThemeColor(BackgroundColorProperty, ColorRecurso(boton.IsChecked ? "MetricGreen" : "CardBackground"),
            ColorRecurso(boton.IsChecked ? "MetricGreenNight" : "NightSurface"));
    }
}
