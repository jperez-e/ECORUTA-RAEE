using static ECORUTA_RAEE.Views.TarjetasDemo;

namespace ECORUTA_RAEE.Views;

internal sealed class AcercaDePage : ContentPage
{
    internal AcercaDePage()
    {
        Title = "Acerca de EcoRuta-RAEE";
        Style = Estilo("CanvasVisual");
        var version = AppInfo.Current;
        var marca = new Grid { ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star) }, ColumnSpacing = 14 };
        var logo = new Border
        {
            WidthRequest = 64, HeightRequest = 64, Padding = 8, StrokeThickness = 0,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 18 },
            // El recurso appiconfg es un logotipo blanco; necesita una superficie oscura,
            // igual que en FondoAcceso, para conservar contraste en ambos temas.
            BackgroundColor = Color.FromArgb("#12543B"),
            Content = new Image { Source = "appiconfg.png", Aspect = Aspect.AspectFit }
        };
        var titulo = Texto("EcoRuta RAEE", "HeroTitle");
        SemanticProperties.SetHeadingLevel(titulo, SemanticHeadingLevel.Level1);
        marca.Add(logo, 0, 0);
        marca.Add(new VerticalStackLayout
        {
            Spacing = 4,
            VerticalOptions = LayoutOptions.Center,
            Children =
            {
                titulo,
                Texto("Gestión ambiental de equipos electrónicos", "HeroSupporting"),
                Texto($"Versión {version.VersionString} · Compilación {version.BuildString}", "HeroSupporting")
            }
        }, 1, 0);
        var contenido = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = MargenPantalla, Spacing = EspacioGrupo,
                Children =
                {
                    new EncabezadoSecundario(Title, () => Navigation.PopModalAsync()),
                    new Border { Style = Estilo("CabeceraVisual"), Content = marca },
                    Seccion("Almacenamiento y autenticación",
                        Texto("Prototipo académico local. Las cuentas y los registros se almacenan en este dispositivo. Cada instalación funciona de forma independiente y no existe sincronización entre dispositivos.")),
                    Seccion("Catálogo territorial",
                        Texto("Oficina Nacional de Estadística de República Dominicana, División Territorial 2021. Fecha de corte 30 de junio de 2021."),
                        Texto("La publicación indica CC BY-NC 4.0. Las capas consultadas carecen de licencia de redistribución especificada. El catálogo de la app es un extracto de nombres, códigos y relaciones para uso académico local."),
                        Enlace("Consultar la publicación de la ONE", "https://www.one.gob.do/publicaciones/2021/division-territorial-2021/"),
                        Enlace("Licencia de la publicación · CC BY-NC 4.0", "https://creativecommons.org/licenses/by-nc/4.0/")),
                    Seccion("Mapas y datos cartográficos",
                        Texto("© Colaboradores de OpenStreetMap · ODbL 1.0. Búsqueda y servicios cartográficos de Geoapify."),
                        Enlace("Créditos y licencia de OpenStreetMap", "https://www.openstreetmap.org/copyright"),
                        Enlace("Atribuciones de Geoapify", "https://apidocs.geoapify.com/docs/maps/#attribution"),
                        Enlace("Leaflet · Licencia BSD de 2 cláusulas", "https://github.com/Leaflet/Leaflet/blob/v1.9.4/LICENSE")),
                    Seccion("Tipografía",
                        Enlace("Manrope · SIL Open Font License 1.1", "https://github.com/google/fonts/blob/main/ofl/manrope/OFL.txt"))
                }
            }
        };
        Content = JornadasVisuales.Fondo(contenido);
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
#if ANDROID
        bool temaClaro = Application.Current?.RequestedTheme != AppTheme.Dark;
        if (Microsoft.Maui.ApplicationModel.Platform.CurrentActivity is MainActivity actividad)
            actividad.AplicarContrasteBarras(iconosEstadoOscuros: temaClaro, iconosNavegacionOscuros: temaClaro);
#endif
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
#if ANDROID
        if (Microsoft.Maui.ApplicationModel.Platform.CurrentActivity is MainActivity actividad)
            actividad.RestaurarBarrasShell();
#endif
    }

    private static Border Seccion(string titulo, params View[] contenido)
    {
        var etiqueta = Texto(titulo, "TituloVisual");
        SemanticProperties.SetHeadingLevel(etiqueta, SemanticHeadingLevel.Level2);
        return Tarjeta([etiqueta, .. contenido]);
    }

    private Button Enlace(string texto, string url)
    {
        var boton = Boton(texto, async () =>
        {
            try
            {
                if (await Launcher.Default.TryOpenAsync(new Uri(url)))
                    return;
            }
            catch (Exception)
            {
                // El enlace es opcional. Los créditos permanecen disponibles en esta pantalla.
            }
            await DisplayAlertAsync("Enlace no disponible", "Puedes volver a intentarlo cuando tengas conexión y un navegador disponible.", "Entendido");
        });
        boton.LineBreakMode = LineBreakMode.WordWrap;
        boton.Style = Estilo("NavigationAction");
        SemanticProperties.SetHint(boton, "Abre el navegador");
        return boton;
    }
}
