using static ECORUTA_RAEE.Views.TarjetasDemo;

namespace ECORUTA_RAEE.Views;

public enum TonoVisual { Neutro, Verde, Azul, Ambar, Violeta, Error }

internal static class DisenoVisual
{
    internal static double Espacio => Recurso<double>("SpaceInline");
    internal static double Toque => Recurso<double>("TouchMin");

    internal static BindableProperty Propiedad<TVista, T>(string nombre, T valor, Action<TVista, T>? cambio = null,
        BindingMode modo = BindingMode.OneWay) where TVista : BindableObject =>
        BindableProperty.Create(nombre, typeof(T), typeof(TVista), valor, modo,
            propertyChanged: cambio is null ? null : (vista, _, nuevo) => cambio((TVista)vista, (T)nuevo));

    internal static void AplicarTono(Border superficie, Label texto, TonoVisual tono)
    {
        var (fondo, fondoOscuro, tinta, tintaOscura) = tono switch
        {
            TonoVisual.Verde => ("MetricGreen", "MetricGreenNight", "PrimaryGreen", "NightGreen"),
            TonoVisual.Azul => ("MetricBlue", "MetricBlueNight", "SemanticBlueInk", "NightBlue"),
            TonoVisual.Ambar => ("MetricAmber", "MetricAmberNight", "WarningText", "NightAmber"),
            TonoVisual.Violeta => ("MetricViolet", "MetricVioletNight", "SemanticVioletInk", "NightViolet"),
            TonoVisual.Error => ("ErrorBackground", "NightErrorSurface", "ErrorColor", "NightError"),
            _ => ("MetricSlate", "MetricSlateNight", "TextSecondary", "NightMuted")
        };
        superficie.SetAppThemeColor(VisualElement.BackgroundColorProperty, ColorRecurso(fondo), ColorRecurso(fondoOscuro));
        texto.SetAppThemeColor(Label.TextColorProperty, ColorRecurso(tinta), ColorRecurso(tintaOscura));
    }

    internal static Border IconoSobreSuperficie(string icono, bool pequeno = false) =>
        EnmarcarIcono(Icono(icono, Recurso<double>(pequeno ? "IconSmall" : "IconRegular")), pequeno);

    internal static Border EnmarcarIcono(Image imagen, bool pequeno = false)
    {
        imagen.HorizontalOptions = LayoutOptions.Center;
        imagen.VerticalOptions = LayoutOptions.Center;
        var contenedor = new Border
        {
            Content = imagen, StrokeThickness = 0, Padding = pequeno ? 3 : 6,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = Recurso<CornerRadius>("StatusRadius") },
            HorizontalOptions = LayoutOptions.Start, VerticalOptions = LayoutOptions.Center
        };
        if (!pequeno)
            contenedor.MinimumWidthRequest = contenedor.MinimumHeightRequest = Recurso<double>("IconContainer");
        contenedor.SetAppThemeColor(VisualElement.BackgroundColorProperty, ColorRecurso("VisualIconSurface"), ColorRecurso("NightIconSurface"));
        return contenedor;
    }

    internal static Grid Fila(View izquierda, View derecha, bool izquierdaFlexible = false)
    {
        var fila = new Grid { ColumnSpacing = Espacio };
        fila.ColumnDefinitions.Add(new(izquierdaFlexible ? GridLength.Star : GridLength.Auto));
        fila.ColumnDefinitions.Add(new(izquierdaFlexible ? GridLength.Auto : GridLength.Star));
        fila.Add(izquierda);
        fila.Add(derecha, 1);
        return fila;
    }

    internal static bool TextoAmpliado
    {
        get
        {
#if ANDROID
            return Microsoft.Maui.ApplicationModel.Platform.AppContext.Resources?.Configuration?.FontScale >= 1.35f;
#else
            return false;
#endif
        }
    }

    internal static async Task MostrarCambioAsync(VisualElement elemento)
    {
#if ANDROID
        if (elemento.Handler is not null && elemento.IsVisible && OperatingSystem.IsAndroidVersionAtLeast(26) &&
            Android.Animation.ValueAnimator.AreAnimatorsEnabled())
        {
            elemento.CancelAnimations();
            elemento.Opacity = .88;
            await elemento.FadeToAsync(1, 130, Easing.CubicOut);
        }
        else
            elemento.Opacity = 1;
#else
        await Task.CompletedTask;
#endif
    }
}
