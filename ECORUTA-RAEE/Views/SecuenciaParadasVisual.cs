using System.Windows.Input;
using static ECORUTA_RAEE.Views.DisenoVisual;
using static ECORUTA_RAEE.Views.TarjetasDemo;

namespace ECORUTA_RAEE.Views;

public sealed record ItemParadaVisual(int? Posicion, string Titulo, string Descripcion,
    ICommand? Comando = null, object? Parametro = null, string Accion = "Ver parada",
    ICommand? ComandoSecundario = null, string? AccionSecundaria = null, bool ConectarSiguiente = false);

/// <summary>Secuencia virtualizada. Las posiciones proceden del orden vigente entregado por la pantalla.</summary>
public sealed class SecuenciaParadasVisual : CollectionView
{
    public SecuenciaParadasVisual()
    {
        SelectionMode = SelectionMode.None;
        ItemSizingStrategy = ItemSizingStrategy.MeasureAllItems;
        ItemTemplate = new DataTemplate(() => new FilaParada());
    }

    private sealed class FilaParada : ContentView
    {
        protected override void OnBindingContextChanged()
        {
            base.OnBindingContextChanged();
            if (BindingContext is not ItemParadaVisual parada)
            {
                Content = null;
                return;
            }

            View punto = IconoSobreSuperficie("punto");
            if (parada.Posicion is > 0)
            {
                var numero = Texto(parada.Posicion.Value.ToString(), "VisualLabelStrong");
                numero.HorizontalTextAlignment = TextAlignment.Center;
                SemanticProperties.SetDescription(numero, $"Parada {parada.Posicion}");
                var insignia = Tarjeta(numero);
                insignia.Padding = Recurso<Thickness>("StatusInsets");
                insignia.StrokeThickness = 0;
                AplicarTono(insignia, numero, TonoVisual.Verde);
                punto = insignia;
            }
            punto.VerticalOptions = LayoutOptions.Start;
            if (parada.Posicion is > 0 && parada.ConectarSiguiente)
            {
                var eje = new Grid { RowDefinitions = { new(GridLength.Auto), new(GridLength.Star) } };
                var linea = new BoxView { WidthRequest = 2, HorizontalOptions = LayoutOptions.Center,
                    Margin = new Thickness(0, 4, 0, 0) };
                linea.SetAppThemeColor(BoxView.ColorProperty, ColorRecurso("FieldOutline"), ColorRecurso("NightFieldOutline"));
                AutomationProperties.SetIsInAccessibleTree(linea, false);
                eje.Add(punto);
                eje.Add(linea, row: 1);
                punto = eje;
            }
            var tarjeta = new VerticalStackLayout { Spacing = Espacio, Children = { Texto(parada.Titulo, "VisualLabelStrong") } };
            if (!string.IsNullOrWhiteSpace(parada.Descripcion))
                tarjeta.Add(Texto(parada.Descripcion));
            if (parada.Comando is not null)
            {
                var principal = new Button
                {
                    Text = parada.Accion, Style = Estilo(EstiloAccion(parada.Accion)),
                    LineBreakMode = LineBreakMode.WordWrap,
                    Command = parada.Comando, CommandParameter = parada.Parametro
                };
                tarjeta.Add(principal);
                if (parada.ComandoSecundario is not null)
                    tarjeta.Add(new Button
                    {
                        Text = parada.AccionSecundaria, Style = Estilo(EstiloAccion(parada.AccionSecundaria)),
                        LineBreakMode = LineBreakMode.WordWrap,
                        Command = parada.ComandoSecundario, CommandParameter = parada.Parametro
                    });
            }
            Content = Fila(punto, Tarjeta(tarjeta));
            Margin = new Thickness(0, 0, 0, Espacio);
        }

        private static string EstiloAccion(string? accion) => accion switch
        {
            "Cómo llegar" => "NavigationAction",
            "Llamar" => "ContactAction",
            "Contactar por WhatsApp" => "SuccessAction",
            "Registrar recogida" => "SuccessAction",
            "Registrar incidencia" or "No se pudo realizar la recogida" => "WarningAction",
            "Confirmar recogida" => "SuccessAction",
            "Reportar inconformidad" => "WarningAction",
            _ => "AccionVisual"
        };
    }
}
