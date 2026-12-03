namespace ECORUTA_RAEE.Views;

public sealed class MetricaVisual : ContentView
{
    private readonly Label _valor = TarjetasDemo.Texto("", "TituloVisual");
    private readonly Label _titulo = TarjetasDemo.Texto("");
    private readonly Label _descripcion = TarjetasDemo.Texto("", "VisualCaption");
    private readonly Image _icono = TarjetasDemo.Icono("panel", 24);
    private readonly ContentView _marca = new() { HorizontalOptions = LayoutOptions.Start };
    private readonly Border _tarjeta;

    public static readonly BindableProperty ValorProperty =
        BindableProperty.Create(nameof(Valor), typeof(object), typeof(MetricaVisual),
            propertyChanged: (vista, _, valor) => ((MetricaVisual)vista)._valor.Text = valor?.ToString() ?? "0");
    public static readonly BindableProperty EtiquetaProperty =
        BindableProperty.Create(nameof(Etiqueta), typeof(string), typeof(MetricaVisual),
            propertyChanged: (vista, _, valor) => ((MetricaVisual)vista)._titulo.Text = (string?)valor);
    public static readonly BindableProperty IconoProperty =
        BindableProperty.Create(nameof(Icono), typeof(string), typeof(MetricaVisual),
            propertyChanged: (vista, _, valor) => ((MetricaVisual)vista)._icono.Source = $"ui_{valor}.png");
    public static readonly BindableProperty DescripcionProperty = DisenoVisual.Propiedad<MetricaVisual, string>(
        nameof(Descripcion), "", (vista, valor) =>
        {
            vista._descripcion.Text = valor;
            vista._descripcion.IsVisible = !string.IsNullOrWhiteSpace(valor);
        });
    public static readonly BindableProperty IconoEnmarcadoProperty = DisenoVisual.Propiedad<MetricaVisual, bool>(
        nameof(IconoEnmarcado), false, (vista, valor) => vista.ColocarIcono(valor));
    public static readonly BindableProperty TonoProperty =
        BindableProperty.Create(nameof(Tono), typeof(string), typeof(MetricaVisual), "verde",
            propertyChanged: (vista, _, valor) => ((MetricaVisual)vista).AplicarTono((string)valor));

    public object? Valor { get => GetValue(ValorProperty); set => SetValue(ValorProperty, value); }
    public string Etiqueta { get => (string)GetValue(EtiquetaProperty); set => SetValue(EtiquetaProperty, value); }
    public string Descripcion { get => (string)GetValue(DescripcionProperty); set => SetValue(DescripcionProperty, value); }
    public bool IconoEnmarcado { get => (bool)GetValue(IconoEnmarcadoProperty); set => SetValue(IconoEnmarcadoProperty, value); }
    public string Icono { get => (string)GetValue(IconoProperty); set => SetValue(IconoProperty, value); }
    public string Tono { get => (string)GetValue(TonoProperty); set => SetValue(TonoProperty, value); }
    internal bool EnCabecera
    {
        set { _enCabecera = value; AplicarTono(Tono); }
    }

    private bool _enCabecera;

    public MetricaVisual()
    {
        _valor.Style = TarjetasDemo.Estilo("MetricValue");
        _valor.FontSize = 27;
        _titulo.FontSize = 13;
        _descripcion.IsVisible = false;
        ColocarIcono(false);
        _tarjeta = TarjetasDemo.Tarjeta(_marca, _valor, _titulo, _descripcion);
        _tarjeta.Padding = new Thickness(14, 12);
        _tarjeta.StrokeThickness = 1;
        _tarjeta.SetAppThemeColor(Border.StrokeProperty, TarjetasDemo.ColorRecurso("BorderColor"),
            TarjetasDemo.ColorRecurso("NightBorder"));
        Content = _tarjeta;
        AplicarTono("verde");
    }

    private void ColocarIcono(bool enmarcado)
    {
        if (_marca.Content is Border anterior)
            anterior.Content = null;
        _marca.Content = null;
        if (!enmarcado)
        {
            _icono.HorizontalOptions = LayoutOptions.Start;
            _icono.VerticalOptions = LayoutOptions.Start;
        }
        _marca.Content = enmarcado ? DisenoVisual.EnmarcarIcono(_icono) : _icono;
    }

    private void AplicarTono(string tono)
    {
        if (_enCabecera)
        {
            _valor.TextColor = Colors.White;
            _titulo.TextColor = TarjetasDemo.ColorRecurso("FlyoutSubtitle");
            _tarjeta.SetAppThemeColor(BackgroundColorProperty,
                TarjetasDemo.ColorRecurso("HeroMetric"), TarjetasDemo.ColorRecurso("NightHeroMetric"));
            return;
        }
        TarjetasDemo.AplicarTono(_valor, tono);
        var (claro, oscuro) = tono switch
        {
            "azul" => ("MetricBlue", "MetricBlueNight"),
            "ambar" => ("MetricAmber", "MetricAmberNight"),
            "violeta" => ("MetricViolet", "MetricVioletNight"),
            "gris" => ("MetricSlate", "MetricSlateNight"),
            _ => ("MetricGreen", "MetricGreenNight")
        };
        _tarjeta.SetAppThemeColor(BackgroundColorProperty, TarjetasDemo.ColorRecurso(claro), TarjetasDemo.ColorRecurso(oscuro));
    }
}
