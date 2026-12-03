namespace ECORUTA_RAEE.Views;

internal static class TarjetasDemo
{
    internal static T Recurso<T>(string clave) => (T)Application.Current!.Resources[clave];
    internal static Style Estilo(string clave) => Recurso<Style>(clave);
    internal static Color ColorRecurso(string clave) => Recurso<Color>(clave);
    internal static Thickness MargenPantalla => Recurso<Thickness>("ScreenInsets");
    internal static double EspacioGrupo => Recurso<double>("SpaceGroup");

    internal static Label Texto(string texto, string estilo = "TextoVisual") =>
        new() { Text = texto, Style = Estilo(estilo), LineBreakMode = LineBreakMode.WordWrap };

    internal static Border Tarjeta(params View[] contenido)
    {
        var pila = new VerticalStackLayout { Spacing = 8 };
        foreach (var vista in contenido)
            pila.Add(vista);
        return new Border { Style = Estilo("TarjetaVisual"), Content = pila };
    }

    internal static Image Icono(string nombre, double tamano = 40)
    {
        var imagen = new Image
        {
            Source = "ui_" + nombre + ".png", WidthRequest = tamano, HeightRequest = tamano,
            HorizontalOptions = LayoutOptions.Start, VerticalOptions = LayoutOptions.Start,
            InputTransparent = true
        };
        AutomationProperties.SetIsInAccessibleTree(imagen, false);
        return imagen;
    }

    internal static View ConIcono(string icono, View contenido)
    {
        var fila = new Grid { ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star) }, ColumnSpacing = 10 };
        fila.Add(Icono(icono), 0, 0);
        fila.Add(contenido, 1, 0);
        return fila;
    }

    internal static Border Encabezado(string titulo, string detalle, string icono)
    {
        var texto = Texto(titulo, "HeroTitle");
        SemanticProperties.SetHeadingLevel(texto, SemanticHeadingLevel.Level1);
        return new Border
        {
            Style = Estilo("CabeceraVisual"),
            Content = ConIcono(icono, new VerticalStackLayout { Spacing = 5, Children = { texto, Texto(detalle, "HeroSupporting") } })
        };
    }

    internal static Border Cabecera(string titulo, string detalle, View? accion = null, string? nombre = null)
    {
        var texto = Texto(titulo, "HeroTitle");
        SemanticProperties.SetHeadingLevel(texto, SemanticHeadingLevel.Level1);
        var contenido = new VerticalStackLayout { Spacing = 8 };
        if (!string.IsNullOrWhiteSpace(nombre))
        {
            var saludo = Texto($"Hola, {nombre}", "OnGreen");
            saludo.FontSize = 12;
            contenido.Add(saludo);
        }
        contenido.Add(texto);
        contenido.Add(Texto(detalle, "HeroSupporting"));
        if (accion is not null)
            contenido.Add(accion);
        return new Border { Style = Estilo("CabeceraVisual"), Content = contenido };
    }

    internal static Label EstadoVisual(string texto, string tono)
    {
        var etiqueta = Texto(texto);
        etiqueta.FontAttributes = FontAttributes.Bold;
        AplicarTono(etiqueta, tono);
        return etiqueta;
    }

    internal static void AplicarTono(Label etiqueta, string tono)
    {
        (string claro, string oscuro) = tono switch
        {
            "azul" => ("InkBlue", "NightBlue"),
            "ambar" => ("WarningText", "NightAmber"),
            "violeta" => ("InkViolet", "NightViolet"),
            "verde" => ("PrimaryGreen", "NightGreen"),
            _ => ("TextSecondary", "NightMuted")
        };
        etiqueta.SetAppThemeColor(Label.TextColorProperty, ColorRecurso(claro), ColorRecurso(oscuro));
    }

    internal static Button Boton(string texto, Func<Task> accion, bool principal = false)
    {
        string estilo = principal ? "PrincipalVisual" : texto switch
        {
            "Cómo llegar" or "Ver mapa" or "Ver recorrido" => "NavigationAction",
            "Llamar" => "ContactAction",
            "Registrar incidencia" or "Reportar inconformidad" or "No se pudo realizar la recogida" => "WarningAction",
            "Registrar recogida" or "Confirmar recogida" or "Continuar recogida" or "Iniciar jornada" => "SuccessAction",
            "Eliminar solicitud" or "Eliminar" or "Cancelar jornada" => "DangerAction",
            _ => "AccionVisual"
        };
        var boton = new Button { Text = texto, Style = Estilo(estilo), LineBreakMode = LineBreakMode.WordWrap };
        boton.Clicked += async (_, _) =>
        {
            if (!boton.IsEnabled)
                return;
            boton.IsEnabled = false;
            try { await accion(); }
            finally { boton.IsEnabled = true; }
        };
        return boton;
    }
}
