namespace ECORUTA_RAEE.Views;

/// <summary>Encabezado de una vista secundaria. La acción la aporta la pantalla.</summary>
public sealed class EncabezadoSecundario : Grid
{
    public static readonly BindableProperty TituloProperty = BindableProperty.Create(
        nameof(Titulo), typeof(string), typeof(EncabezadoSecundario), "",
        propertyChanged: (view, _, texto) => ((EncabezadoSecundario)view)._titulo.Text = (string?)texto);

    private readonly Label _titulo = TarjetasDemo.Texto("", "TituloVisual");

    public string Titulo { get => (string)GetValue(TituloProperty); set => SetValue(TituloProperty, value); }

    public event EventHandler? Volver;

    public EncabezadoSecundario()
    {
        ColumnDefinitions.Add(new(GridLength.Auto));
        ColumnDefinitions.Add(new(GridLength.Star));
        ColumnSpacing = 8;
        var boton = new Button { Text = "←", Style = TarjetasDemo.Estilo("IconAction") };
        SemanticProperties.SetDescription(boton, "Volver");
        boton.Clicked += (_, _) => Volver?.Invoke(this, EventArgs.Empty);
        _titulo.VerticalOptions = LayoutOptions.Center;
        SemanticProperties.SetHeadingLevel(_titulo, SemanticHeadingLevel.Level1);
        Add(boton);
        SetColumn((BindableObject)_titulo, 1);
        Add(_titulo);
    }

    internal EncabezadoSecundario(string titulo, Func<Task> volver) : this()
    {
        Titulo = titulo;
        bool volviendo = false;
        Volver += async (_, _) =>
        {
            if (volviendo)
                return;
            volviendo = true;
            try { await volver(); }
            finally { volviendo = false; }
        };
    }
}
