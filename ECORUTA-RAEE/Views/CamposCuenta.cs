namespace ECORUTA_RAEE.Views;

internal static class CamposCuenta
{
    internal static void Agregar(VerticalStackLayout contenedor, string etiqueta, string propiedad, string errorPropiedad,
        Keyboard teclado, int limite, bool secreta = false, string? icono = null)
    {
        contenedor.Add(TarjetasDemo.Texto(etiqueta, "FieldLabel"));
        var campo = new Entry { Keyboard = teclado, MaxLength = limite, IsPassword = secreta, ReturnType = ReturnType.Done };
        SemanticProperties.SetDescription(campo, etiqueta);
        campo.SetBinding(Entry.TextProperty, propiedad, BindingMode.TwoWay);
        var borde = new MarcoCampo { Content = secreta || icono is not null ? ConIconos(campo, etiqueta, secreta, icono) : campo };
        borde.SetBinding(MarcoCampo.ErrorProperty, errorPropiedad);
        var error = new Label();
        error.SetBinding(Label.TextProperty, errorPropiedad);
        PrepararError(error);
        contenedor.Add(borde);
        contenedor.Add(error);
    }

    private static Grid ConIconos(Entry campo, string etiqueta, bool secreta, string? icono)
    {
        var grupo = new Grid { ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) } };
        if (icono is not null)
            grupo.Add(new Image { Source = icono, WidthRequest = 20, HeightRequest = 20,
                Margin = new Thickness(0, 0, 8, 0), InputTransparent = true });
        grupo.Add(campo, 1);
        if (secreta)
        {
            var ojo = new ImageButton { Source = "cuenta_ojo.png", IsVisible = !string.IsNullOrEmpty(campo.Text),
                WidthRequest = 48, HeightRequest = 48, Padding = 13, BackgroundColor = Colors.Transparent };
            SemanticProperties.SetDescription(ojo, "Mostrar " + etiqueta.ToLowerInvariant());
            ojo.Clicked += (_, _) => CambiarVisibilidad(!campo.IsPassword);
            campo.TextChanged += (_, e) =>
            {
                ojo.IsVisible = !string.IsNullOrEmpty(e.NewTextValue);
                if (!ojo.IsVisible)
                    CambiarVisibilidad(false);
            };
            grupo.Add(ojo, 2);

            void CambiarVisibilidad(bool mostrar)
            {
                campo.IsPassword = !mostrar;
                ojo.Source = mostrar ? "cuenta_ojo_cerrado.png" : "cuenta_ojo.png";
                SemanticProperties.SetDescription(ojo, (mostrar ? "Ocultar " : "Mostrar ") + etiqueta.ToLowerInvariant());
            }
        }
        return grupo;
    }

    internal static void PrepararError(Label error)
    {
        error.Style = TarjetasDemo.Estilo("TextoVisual");
        error.SetAppThemeColor(Label.TextColorProperty, TarjetasDemo.ColorRecurso("ErrorColor"),
            TarjetasDemo.ColorRecurso("NightError"));
        error.IsVisible = !string.IsNullOrEmpty(error.Text);
        error.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == Label.TextProperty.PropertyName)
                error.IsVisible = !string.IsNullOrEmpty(error.Text);
        };
    }
}
