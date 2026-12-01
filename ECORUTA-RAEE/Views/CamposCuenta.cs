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
            var ojo = new ImageButton();
            ConfigurarVisibilidad(campo, ojo, etiqueta);
            grupo.Add(ojo, 2);
        }
        return grupo;
    }

    internal static void ConfigurarVisibilidad(Entry campo, ImageButton ojo, string etiqueta = "Contraseña")
    {
        ojo.WidthRequest = ojo.HeightRequest = TarjetasDemo.Recurso<double>("TouchMin");
        ojo.Padding = 13;
        ojo.BackgroundColor = Colors.Transparent;
        string nombreCampo = etiqueta.Split('·')[0].Trim();

        AplicarEstado(oculta: true);
        ojo.IsVisible = !string.IsNullOrEmpty(campo.Text);
        ojo.Clicked += (_, _) =>
        {
            if (!string.IsNullOrEmpty(campo.Text))
                AplicarEstado(oculta: !campo.IsPassword);
        };
        campo.TextChanged += (_, e) =>
        {
            ojo.IsVisible = !string.IsNullOrEmpty(e.NewTextValue);
            if (!ojo.IsVisible)
                AplicarEstado(oculta: true);
        };

        void AplicarEstado(bool oculta)
        {
            campo.IsPassword = oculta;
            ojo.Source = oculta ? "cuenta_ojo.png" : "cuenta_ojo_cerrado.png";
            var accion = oculta ? "Mostrar contraseña" : "Ocultar contraseña";
            SemanticProperties.SetDescription(ojo, nombreCampo.Equals("Contraseña", StringComparison.OrdinalIgnoreCase)
                ? accion : $"{accion} · {nombreCampo}");
        }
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
