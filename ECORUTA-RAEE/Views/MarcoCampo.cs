namespace ECORUTA_RAEE.Views;

/// <summary>Superficie compartida para un control de entrada nativo y su estado de validación.</summary>
public sealed class MarcoCampo : Border
{
    public static readonly BindableProperty ErrorProperty = BindableProperty.Create(
        nameof(Error), typeof(string), typeof(MarcoCampo), "",
        propertyChanged: (view, _, _) => ((MarcoCampo)view).ActualizarEstado());

    public string? Error { get => (string?)GetValue(ErrorProperty); set => SetValue(ErrorProperty, value); }

    private VisualElement? _campo;

    public MarcoCampo()
    {
        Padding = TarjetasDemo.Recurso<Thickness>("FieldPadding");
        StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 };
        ActualizarEstado();
    }

    protected override void OnPropertyChanged(string? propertyName = null)
    {
        base.OnPropertyChanged(propertyName);
        if (propertyName == nameof(Content))
            VincularCampo();
        else if (propertyName == nameof(IsEnabled))
            ActualizarEstado();
    }

    protected override void OnHandlerChanged()
    {
        base.OnHandlerChanged();
        VincularCampo();
    }

    private void VincularCampo()
    {
        VisualElement? campo = BuscarControl(Content);
        if (ReferenceEquals(campo, _campo))
            return;
        if (_campo is not null)
        {
            _campo.Focused -= CambiarFoco;
            _campo.Unfocused -= CambiarFoco;
            _campo.PropertyChanged -= CambiarPropiedad;
            _campo.HandlerChanged -= CambiarHandler;
        }

        _campo = campo;
        if (campo is not null)
        {
            campo.MinimumHeightRequest = TarjetasDemo.Recurso<double>("TouchMin");
            campo.BackgroundColor = Colors.Transparent;
            campo.Focused += CambiarFoco;
            campo.Unfocused += CambiarFoco;
            campo.PropertyChanged += CambiarPropiedad;
            campo.HandlerChanged += CambiarHandler;
            AdaptarNativo(campo);
        }
        ActualizarEstado();
    }

    private static VisualElement? BuscarControl(IView? contenido)
    {
        if (contenido is Entry or Editor or Picker or DatePicker or SearchBar)
            return (VisualElement)contenido;
        if (contenido is Layout contenedor)
        {
            foreach (var hijo in contenedor.Children)
                if (BuscarControl(hijo) is { } campo)
                    return campo;
        }
        return null;
    }

    private void CambiarFoco(object? sender, FocusEventArgs e) => ActualizarEstado();

    private void CambiarPropiedad(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IsEnabled))
            ActualizarEstado();
    }

    private void CambiarHandler(object? sender, EventArgs e)
    {
        if (sender is VisualElement control)
            AdaptarNativo(control);
    }

    private void ActualizarEstado()
    {
        bool habilitado = IsEnabled && _campo?.IsEnabled != false;
        bool enfocado = habilitado && _campo?.IsFocused == true;
        bool invalido = habilitado && !string.IsNullOrEmpty(Error);
        var (claro, oscuro) = !habilitado ? ("BorderColor", "NightBorder")
            : invalido ? ("ErrorColor", "NightError")
            : enfocado ? ("PrimaryGreen", "NightGreen") : ("FieldOutline", "NightFieldOutline");

        this.SetAppTheme<Brush>(StrokeProperty,
            new SolidColorBrush(TarjetasDemo.ColorRecurso(claro)),
            new SolidColorBrush(TarjetasDemo.ColorRecurso(oscuro)));
        this.SetAppThemeColor(BackgroundColorProperty, TarjetasDemo.ColorRecurso(habilitado ? "CardBackground" : "DisabledBackground"),
            TarjetasDemo.ColorRecurso(habilitado ? "NightSurface" : "NightRaised"));
        StrokeThickness = invalido || enfocado ? 2 : 1;
    }

    private static void AdaptarNativo(VisualElement control)
    {
#if ANDROID
        if (control.Handler?.PlatformView is not Android.Views.View nativo)
            return;
        var transparente = Android.Content.Res.ColorStateList.ValueOf(Android.Graphics.Color.Transparent);
        nativo.BackgroundTintList = transparente;
        if (control is SearchBar)
            QuitarLineaBusqueda(nativo, transparente,
                nativo.Resources?.GetIdentifier("search_plate", "id", nativo.Context?.PackageName) ?? 0);
#endif
    }

#if ANDROID
    private static void QuitarLineaBusqueda(Android.Views.View vista, Android.Content.Res.ColorStateList tinta, int placa)
    {
        if (vista is Android.Widget.EditText)
            vista.BackgroundTintList = tinta;
        if (vista is Android.Views.ViewGroup grupo)
        {
            for (int i = 0; i < grupo.ChildCount; i++)
                if (grupo.GetChildAt(i) is { } hijo)
                {
                    if (placa != 0 && hijo.Id == placa)
                        hijo.BackgroundTintList = tinta;
                    QuitarLineaBusqueda(hijo, tinta, placa);
                }
        }
    }
#endif
}
