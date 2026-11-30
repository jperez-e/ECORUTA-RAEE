using Microsoft.Maui.Controls.Shapes;
using static ECORUTA_RAEE.Views.TarjetasDemo;

namespace ECORUTA_RAEE.Views;

public sealed class FondoAcceso : ContentView
{
    public static readonly BindableProperty FormularioProperty = BindableProperty.Create(
        nameof(Formulario), typeof(View), typeof(FondoAcceso), propertyChanged:
        (vista, _, formulario) => ((FondoAcceso)vista)._tarjeta.Content = (View?)formulario);

    private readonly Border _tarjeta = new() { Style = Estilo("ElevatedCard") };

    public View? Formulario
    {
        get => (View?)GetValue(FormularioProperty);
        set => SetValue(FormularioProperty, value);
    }

    public FondoAcceso()
    {
        var contrasteLogo = new Border
        {
            WidthRequest = 74, HeightRequest = 74, StrokeThickness = 0,
            HorizontalOptions = LayoutOptions.Center,
            BackgroundColor = Color.FromArgb("#145437"),
            StrokeShape = new RoundRectangle { CornerRadius = 24 },
            Content = new Image { Source = "appiconfg.png", WidthRequest = 66, HeightRequest = 66,
                Aspect = Aspect.AspectFit, InputTransparent = true }
        };
        var marca = new VerticalStackLayout
        {
            Padding = new Thickness(16, 28, 16, 24), Spacing = 6,
            Children =
            {
                contrasteLogo,
                TextoCentrado("EcoRuta RAEE", "HeroTitle"),
                TextoCentrado("Tecnología para un futuro sostenible", "HeroSupporting")
            }
        };
        var cabecera = new Grid
        {
            Children =
            {
                new Image { Source = "acceso_circuitos.png", Aspect = Aspect.AspectFill, HeightRequest = 192,
                    InputTransparent = true },
                marca
            }
        };
        var pie = TextoCentrado("Reciclaje de equipos electrónicos", "OnGreen");
        pie.FontSize = 12;
        var franja = new Border
        {
            BackgroundColor = Color.FromArgb("#154731"), StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 14 },
            Padding = new Thickness(12, 8), Margin = new Thickness(0, 16, 0, 8),
            HorizontalOptions = LayoutOptions.Center, Content = pie
        };

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = MargenPantalla, MaximumWidthRequest = 540, HorizontalOptions = LayoutOptions.Center,
                Children = { cabecera, _tarjeta, franja }
            }
        };
        this.SetAppTheme<Brush>(BackgroundProperty, Degradado("#176B3A", "#28945A"), Degradado("#124831", "#176B3A"));
    }

    private static Label TextoCentrado(string texto, string estilo)
    {
        var etiqueta = Texto(texto, estilo);
        etiqueta.HorizontalTextAlignment = TextAlignment.Center;
        return etiqueta;
    }

    private static LinearGradientBrush Degradado(string medio, string final) => new()
    {
        StartPoint = new Point(0, 0), EndPoint = new Point(1, 1),
        GradientStops =
        {
            new GradientStop(Color.FromArgb("#092B20"), 0),
            new GradientStop(Color.FromArgb(medio), .65f),
            new GradientStop(Color.FromArgb(final), 1)
        }
    };
}
