using System.Collections;
using ECORUTA_RAEE.Models;
using static ECORUTA_RAEE.Views.TarjetasDemo;

namespace ECORUTA_RAEE.Views;

public sealed class DonaCategorias : ContentView
{
    private const string PorPeso = "Por peso";
    private const string PorUnidades = "Por unidades";
    private static readonly string[] Paleta =
        ["AccentGreen", "SemanticBlue", "SemanticAmberTrack", "SemanticViolet", "ChartRose", "ChartTeal", "TextSecondary"];
    private readonly VerticalStackLayout _contenido = new() { Spacing = DisenoVisual.Espacio };
    private readonly VerticalStackLayout _leyenda = new() { Spacing = 3 };
    private readonly Label _valor = Texto("", "MetricValue");
    private readonly Label _unidad = Texto("", "VisualCaption");
    private readonly VerticalStackLayout _centro = new() { Spacing = 2, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };
    private readonly Label _alcance = Texto("", "VisualCaption");
    private readonly GraphicsView _grafico = new() { HeightRequest = 224 };
    private readonly Grid _lienzo = new();
    private readonly Anillo _anillo = new();
    private readonly SelectorSegmentadoVisual _selector = new() { Opciones = [PorPeso, PorUnidades], Seleccion = PorPeso };
    private readonly List<(PorcionAmbiental Porcion, Button Boton)> _entradas = [];
    private ComposicionAmbiental _datos = new(0, []);
    private string? _seleccionada;

    public static readonly BindableProperty CategoriasProperty = DisenoVisual.Propiedad<DonaCategorias, IEnumerable?>(
        nameof(Categorias), null, (vista, _) => vista.Actualizar());
    public static readonly BindableProperty PesoSolicitudesProperty = DisenoVisual.Propiedad<DonaCategorias, double>(
        nameof(PesoSolicitudes), 0, (vista, _) => vista.MostrarAlcance());
    public IEnumerable? Categorias { get => (IEnumerable?)GetValue(CategoriasProperty); set => SetValue(CategoriasProperty, value); }
    public double PesoSolicitudes { get => (double)GetValue(PesoSolicitudesProperty); set => SetValue(PesoSolicitudesProperty, value); }
    private bool MostrarPeso => _selector.Seleccion != PorUnidades;

    public DonaCategorias()
    {
        _grafico.Drawable = _anillo;
        _grafico.InputTransparent = true;
        AutomationProperties.SetIsInAccessibleTree(_grafico, false);
        _valor.HorizontalTextAlignment = _unidad.HorizontalTextAlignment = TextAlignment.Center;
        _centro.Children.Add(_valor);
        _centro.Children.Add(_unidad);
        _lienzo.Add(_grafico);
        _contenido.Add(new EncabezadoSeccionVisual { Titulo = "Composición de residuos" });
        _contenido.Add(_selector);
        _contenido.Add(_lienzo);
        _contenido.Add(_alcance);
        _contenido.Add(_leyenda);
        Content = _contenido;
        _selector.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SelectorSegmentadoVisual.Seleccion))
                Actualizar();
        };
        SizeChanged += (_, _) => AcomodarCentro();
        AcomodarCentro();
        Actualizar();
    }

    private void AcomodarCentro()
    {
        bool centroDebajo = DisenoVisual.TextoAmpliado || (Width > 0 && Width < 270);
        if (centroDebajo && _centro.Parent != _contenido)
        {
            _lienzo.Remove(_centro);
            _contenido.Insert(3, _centro);
        }
        else if (!centroDebajo && _centro.Parent != _lienzo)
        {
            _contenido.Remove(_centro);
            _lienzo.Add(_centro);
        }
    }

    private void Actualizar()
    {
        _datos = ComposicionAmbiental.Crear(Categorias?.OfType<CategoriaAmbiental>() ?? [], MostrarPeso);
        if (!_datos.Porciones.Any(p => p.Categoria == _seleccionada))
            _seleccionada = null;
        _entradas.Clear();
        _leyenda.Clear();
        if (_datos.Porciones.Count == 0)
            _leyenda.Add(Texto("Sin equipos asociados en este ámbito."));
        else if (_datos.Total == 0)
            _leyenda.Add(Texto(MostrarPeso ? "Las categorías no tienen peso registrado." : "Las categorías no tienen unidades registradas."));

        foreach (var porcion in _datos.Porciones)
        {
            var marca = new BoxView { Color = ColorCategoria(porcion.Categoria), WidthRequest = 12, HeightRequest = 12,
                VerticalOptions = LayoutOptions.Center, CornerRadius = 6 };
            AutomationProperties.SetIsInAccessibleTree(marca, false);
            var boton = new Button { Style = Estilo("AccionVisual"), LineBreakMode = LineBreakMode.WordWrap,
                HorizontalOptions = LayoutOptions.Fill };
            boton.Clicked += (_, _) =>
            {
                _seleccionada = _seleccionada == porcion.Categoria ? null : porcion.Categoria;
                PintarSeleccion();
            };
            _entradas.Add((porcion, boton));
            _leyenda.Add(DisenoVisual.Fila(marca, boton));
        }
        MostrarAlcance();
        PintarSeleccion();
    }

    private void MostrarAlcance()
    {
        _alcance.IsVisible = MostrarPeso;
        _alcance.Text = Math.Abs(PesoSolicitudes - _datos.Total) >= .0005
            ? $"Peso asociado a equipos: {Formato(_datos.Total)} kg. El resumen incluye {Formato(PesoSolicitudes)} kg de solicitudes y puede incluir peso histórico sin equipos asociados."
            : "Peso asociado a los equipos registrados por categoría.";
    }

    private void PintarSeleccion()
    {
        var seleccion = _datos.Porciones.FirstOrDefault(p => p.Categoria == _seleccionada);
        _lienzo.IsVisible = _centro.IsVisible = _datos.Total > 0;
        _valor.Text = Formato(seleccion?.Valor ?? _datos.Total);
        _unidad.Text = MostrarPeso ? "kg de equipos" : "unidades físicas";
        SemanticProperties.SetDescription(_valor,
            $"{seleccion?.Categoria ?? "Total de la composición"}, {_valor.Text} {_unidad.Text}");
        AutomationProperties.SetIsInAccessibleTree(_unidad, false);
        foreach (var (porcion, boton) in _entradas)
        {
            bool activa = ReferenceEquals(porcion, seleccion);
            var valor = $"{Formato(porcion.Valor)} {(MostrarPeso ? "kg" : "unid.")}";
            var proporcion = _datos.Total <= 0 ? "Sin proporción" : porcion.Proporcion is > 0 and < .001
                ? $"Menos de {.001:P1}" : $"{porcion.Proporcion:P1}";
            boton.Text = $"{porcion.Categoria} · {valor} · {proporcion}{(activa ? " · Seleccionada" : "")}";
            boton.Style = Estilo(activa ? "AccionVisual" : "QuietAction");
            SemanticProperties.SetDescription(boton, $"{porcion.Categoria}, {Formato(porcion.Valor)} " +
                $"{(MostrarPeso ? "kilogramos" : "unidades físicas")}, {proporcion}{(activa ? ", seleccionada" : "")}");
            SemanticProperties.SetHint(boton, activa ? "Pulsa para volver al total" : "Pulsa para destacar esta categoría");
        }
        _anillo.Segmentos = _datos.Porciones.Where(p => p.Proporcion > 0)
            .Select(p =>
            {
                var color = ColorCategoria(p.Categoria);
                return (seleccion is null || ReferenceEquals(p, seleccion) ? color : color.WithAlpha(.23f), p.Proporcion);
            }).ToArray();
        _grafico.Invalidate();
    }

    private string Formato(double valor) => MostrarPeso && valor is > 0 and < .001
        ? $"< {0.001:N3}" : valor.ToString(MostrarPeso ? "#,0.###" : "N0");

    private static Color ColorCategoria(string categoria)
    {
        var nombre = categoria.Trim().ToUpperInvariant();
        int indice = nombre switch
        {
            "COMPUTADORA" => 0, "MONITOR" => 1, "IMPRESORA" => 2, "OTRO" => 3,
            "CELULAR" => 4, "TABLET" => 5, "TELEVISOR" => 6,
            _ => (int)(nombre.Aggregate(2166136261u, (hash, letra) => unchecked((hash ^ letra) * 16777619u)) % (uint)Paleta.Length)
        };
        return ColorRecurso(Paleta[indice]);
    }

    private sealed class Anillo : IDrawable
    {
        internal IReadOnlyList<(Color Color, double Proporcion)> Segmentos { get; set; } = [];

        public void Draw(ICanvas canvas, RectF zona)
        {
            float radio = Math.Min(zona.Width, zona.Height) * .39f;
            if (radio <= 0)
                return;
            canvas.StrokeSize = radio * .35f;
            canvas.StrokeLineCap = LineCap.Butt;
            double angulo = -Math.PI / 2;
            foreach (var (color, proporcion) in Segmentos)
            {
                double amplitud = proporcion * Math.Tau;
                double margen = Segmentos.Count > 1 ? Math.Min(.014, amplitud * .16) : 0;
                int pasos = Math.Max(2, (int)Math.Ceiling(amplitud * 32));
                var arco = new PathF();
                for (int i = 0; i <= pasos; i++)
                {
                    double punto = angulo + margen + (amplitud - 2 * margen) * i / pasos;
                    float x = zona.Center.X + radio * (float)Math.Cos(punto), y = zona.Center.Y + radio * (float)Math.Sin(punto);
                    if (i == 0)
                        arco.MoveTo(x, y);
                    else
                        arco.LineTo(x, y);
                }
                canvas.StrokeColor = color;
                canvas.DrawPath(arco);
                angulo += amplitud;
            }
        }
    }
}
