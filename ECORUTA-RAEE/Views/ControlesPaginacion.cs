using static ECORUTA_RAEE.Views.TarjetasDemo;

namespace ECORUTA_RAEE.Views;

public sealed class ControlesPaginacion : ContentView
{
    public ControlesPaginacion()
    {
        var anterior = new Button { Text = "‹ Anterior", Style = Estilo("AccionVisual"), LineBreakMode = LineBreakMode.WordWrap };
        anterior.SetBinding(Button.CommandProperty, "AnteriorCommand");
        anterior.SetBinding(IsEnabledProperty, "PuedeAnterior");
        SemanticProperties.SetDescription(anterior, "Página anterior");
        var siguiente = new Button { Text = "Siguiente ›", Style = Estilo("AccionVisual"), LineBreakMode = LineBreakMode.WordWrap };
        siguiente.SetBinding(Button.CommandProperty, "SiguienteCommand");
        siguiente.SetBinding(IsEnabledProperty, "PuedeSiguiente");
        SemanticProperties.SetDescription(siguiente, "Página siguiente");
        var pagina = Texto("", "VisualLabelStrong");
        pagina.HorizontalTextAlignment = TextAlignment.Center;
        pagina.VerticalOptions = LayoutOptions.Center;
        pagina.SetBinding(Label.TextProperty, "ResumenPagina");

        var controles = new Grid
        {
            Padding = new Thickness(0, 4, 0, 8), ColumnSpacing = 6,
            ColumnDefinitions = { new(GridLength.Star), new(GridLength.Star), new(GridLength.Star) }
        };
        controles.Add(anterior, 0);
        controles.Add(pagina, 1);
        controles.Add(siguiente, 2);
        IsVisible = false;
        SetBinding(IsVisibleProperty, new Binding("MostrarPaginacion"));
        Content = controles;
    }
}
