using System.Windows.Input;
using static ECORUTA_RAEE.Views.DisenoVisual;
using static ECORUTA_RAEE.Views.TarjetasDemo;

namespace ECORUTA_RAEE.Views;

public sealed record ItemParadaVisual(int? Posicion, string Titulo, string Descripcion,
    ICommand? Comando = null, object? Parametro = null);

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
            var tarjeta = new VerticalStackLayout { Spacing = Espacio, Children = { Texto(parada.Titulo, "VisualLabelStrong") } };
            if (!string.IsNullOrWhiteSpace(parada.Descripcion))
                tarjeta.Add(Texto(parada.Descripcion));
            if (parada.Comando is not null)
                tarjeta.Add(new Button
                {
                    Text = "Ver parada", Style = Estilo("AccionVisual"),
                    Command = parada.Comando, CommandParameter = parada.Parametro
                });
            Content = Fila(punto, Tarjeta(tarjeta));
            Margin = new Thickness(0, 0, 0, Espacio);
        }
    }
}
