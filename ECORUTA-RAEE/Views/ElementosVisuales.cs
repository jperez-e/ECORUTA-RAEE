using System.Globalization;
using static ECORUTA_RAEE.Views.DisenoVisual;
using static ECORUTA_RAEE.Views.TarjetasDemo;

namespace ECORUTA_RAEE.Views;

// Variantes de presentación. La pantalla elige la variante a partir de su estado operativo existente.
public enum EstadoOperativoVisual
{
    Pendiente, Programada, Disponible, ProximaAlUmbral, Cancelada, SinUbicacion,
    TerritorioPorConfirmar, RutaDisponible, RutaDesactualizada
}

public sealed class EtiquetaEstadoVisual : ContentView
{
    public static readonly BindableProperty EstadoProperty = Propiedad<EtiquetaEstadoVisual, EstadoOperativoVisual>(
        nameof(Estado), EstadoOperativoVisual.Pendiente, (vista, _) => vista.Actualizar());
    public EstadoOperativoVisual Estado { get => (EstadoOperativoVisual)GetValue(EstadoProperty); set => SetValue(EstadoProperty, value); }

    public EtiquetaEstadoVisual() => Actualizar();

    private void Actualizar()
    {
        var (nombre, icono, tono) = Estado switch
        {
            EstadoOperativoVisual.Programada => ("Programada", "calendario", TonoVisual.Azul),
            EstadoOperativoVisual.Disponible => ("Disponible", "listo", TonoVisual.Verde),
            EstadoOperativoVisual.ProximaAlUmbral => ("Próxima al umbral", "umbral", TonoVisual.Ambar),
            EstadoOperativoVisual.Cancelada => ("Cancelada", "cancelada", TonoVisual.Error),
            EstadoOperativoVisual.SinUbicacion => ("Sin ubicación válida", "sin_ubicacion", TonoVisual.Ambar),
            EstadoOperativoVisual.TerritorioPorConfirmar => ("Territorio por confirmar", "punto", TonoVisual.Violeta),
            EstadoOperativoVisual.RutaDisponible => ("Ruta disponible", "ruta", TonoVisual.Verde),
            EstadoOperativoVisual.RutaDesactualizada => ("Ruta desactualizada", "advertencia", TonoVisual.Ambar),
            _ => ("Pendiente", "reloj", TonoVisual.Neutro)
        };
        Content = MensajeVisual.Crear(nombre, "", icono, tono, compacto: true);
        HorizontalOptions = LayoutOptions.Start;
    }
}

public sealed class EncabezadoSeccionVisual : ContentView
{
    public static readonly BindableProperty TituloProperty = Propiedad<EncabezadoSeccionVisual, string>(
        nameof(Titulo), "", (vista, valor) => vista._titulo.Text = valor);
    public static readonly BindableProperty DescripcionProperty = Propiedad<EncabezadoSeccionVisual, string>(
        nameof(Descripcion), "", (vista, valor) =>
        {
            vista._descripcion.Text = valor;
            vista._descripcion.IsVisible = !string.IsNullOrWhiteSpace(valor);
        });

    private readonly Label _titulo = Texto("", "TituloVisual");
    private readonly Label _descripcion = Texto("", "TextoVisual");

    public string Titulo { get => (string)GetValue(TituloProperty); set => SetValue(TituloProperty, value); }
    public string Descripcion { get => (string)GetValue(DescripcionProperty); set => SetValue(DescripcionProperty, value); }

    public EncabezadoSeccionVisual()
    {
        _descripcion.IsVisible = false;
        SemanticProperties.SetHeadingLevel(_titulo, SemanticHeadingLevel.Level2);
        Content = new VerticalStackLayout { Spacing = 4, Children = { _titulo, _descripcion } };
    }
}

public sealed class FilaInformacionVisual : ContentView
{
    public static readonly BindableProperty TituloProperty = Propiedad<FilaInformacionVisual, string>(
        nameof(Titulo), "", (vista, valor) => vista._titulo.Text = valor);
    public static readonly BindableProperty DescripcionProperty = Propiedad<FilaInformacionVisual, string>(
        nameof(Descripcion), "", (vista, valor) =>
        {
            vista._descripcion.Text = valor;
            vista._descripcion.IsVisible = !string.IsNullOrWhiteSpace(valor);
        });
    public static readonly BindableProperty IconoProperty = Propiedad<FilaInformacionVisual, string>(
        nameof(Icono), "panel", (vista, valor) => vista._icono.Content = IconoSobreSuperficie(valor));

    private readonly ContentView _icono = new() { VerticalOptions = LayoutOptions.Start, Content = IconoSobreSuperficie("panel") };
    private readonly Label _titulo = Texto("", "VisualLabelStrong");
    private readonly Label _descripcion = Texto("", "TextoVisual");

    public string Titulo { get => (string)GetValue(TituloProperty); set => SetValue(TituloProperty, value); }
    public string Descripcion { get => (string)GetValue(DescripcionProperty); set => SetValue(DescripcionProperty, value); }
    public string Icono { get => (string)GetValue(IconoProperty); set => SetValue(IconoProperty, value); }

    public FilaInformacionVisual()
    {
        _descripcion.IsVisible = false;
        Content = Fila(_icono, new VerticalStackLayout { Spacing = 4, Children = { _titulo, _descripcion } });
    }
}

public sealed class BloqueFechaVisual : ContentView
{
    public static readonly BindableProperty FechaProperty = Propiedad<BloqueFechaVisual, DateTime?>(
        nameof(Fecha), null, (vista, _) => vista.Actualizar());
    public DateTime? Fecha { get => (DateTime?)GetValue(FechaProperty); set => SetValue(FechaProperty, value); }

    private readonly Label _dia = Texto("", "MetricValue");
    private readonly Label _mes = Texto("", "VisualCaption");
    private readonly Border _superficie;

    public BloqueFechaVisual()
    {
        _dia.HorizontalTextAlignment = _mes.HorizontalTextAlignment = TextAlignment.Center;
        AutomationProperties.SetIsInAccessibleTree(_dia, false);
        AutomationProperties.SetIsInAccessibleTree(_mes, false);
        _superficie = Tarjeta(_mes, _dia);
        _superficie.Padding = Recurso<Thickness>("StatusInsets");
        AplicarTono(_superficie, _dia, TonoVisual.Verde);
        Content = _superficie;
        HorizontalOptions = LayoutOptions.Start;
        Actualizar();
    }

    private void Actualizar()
    {
        IsVisible = Fecha.HasValue;
        if (Fecha is not { } fecha)
            return;
        var cultura = CultureInfo.GetCultureInfo("es-DO");
        _dia.Text = fecha.ToString("dd", cultura);
        _mes.Text = fecha.ToString("MMM", cultura).TrimEnd('.').ToUpper(cultura);
        SemanticProperties.SetDescription(_superficie, fecha.ToString("D", cultura));
    }
}

public sealed class MensajeVisual : ContentView
{
    public static readonly BindableProperty TituloProperty = Propiedad<MensajeVisual, string>(nameof(Titulo), "", (vista, _) => vista.Actualizar());
    public static readonly BindableProperty DescripcionProperty = Propiedad<MensajeVisual, string>(nameof(Descripcion), "", (vista, _) => vista.Actualizar());
    public static readonly BindableProperty IconoProperty = Propiedad<MensajeVisual, string?>(nameof(Icono), null, (vista, _) => vista.Actualizar());
    public static readonly BindableProperty TonoProperty = Propiedad<MensajeVisual, TonoVisual>(nameof(Tono), TonoVisual.Neutro, (vista, _) => vista.Actualizar());
    public string Titulo { get => (string)GetValue(TituloProperty); set => SetValue(TituloProperty, value); }
    public string Descripcion { get => (string)GetValue(DescripcionProperty); set => SetValue(DescripcionProperty, value); }
    public string? Icono { get => (string?)GetValue(IconoProperty); set => SetValue(IconoProperty, value); }
    public TonoVisual Tono { get => (TonoVisual)GetValue(TonoProperty); set => SetValue(TonoProperty, value); }

    private void Actualizar() => Content = Crear(Titulo, Descripcion, Icono ?? (Tono switch
    {
        TonoVisual.Error or TonoVisual.Ambar => "advertencia",
        TonoVisual.Verde => "listo",
        TonoVisual.Azul => "informacion",
        _ => "panel"
    }), Tono);

    internal static Border Crear(string titulo, string descripcion, string icono, TonoVisual tono, bool compacto = false)
    {
        var etiqueta = Texto(titulo, "VisualLabelStrong");
        var pila = new VerticalStackLayout { Spacing = 4, Children = { etiqueta } };
        etiqueta.VerticalOptions = LayoutOptions.Center;
        if (!string.IsNullOrWhiteSpace(descripcion))
            pila.Add(Texto(descripcion));
        var contenedor = new Border
        {
            Padding = Recurso<Thickness>(compacto ? "StatusInsets" : "CardPadding"), StrokeThickness = 0,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = Recurso<CornerRadius>("StatusRadius") },
            Content = Fila(IconoSobreSuperficie(icono, pequeno: compacto), pila)
        };
        pila.VerticalOptions = LayoutOptions.Center;
        AplicarTono(contenedor, etiqueta, tono);
        return contenedor;
    }
}

public sealed class IndicadorCargaVisual : ContentView
{
    public static readonly BindableProperty OcupadoProperty = Propiedad<IndicadorCargaVisual, bool>(nameof(Ocupado), false,
        (vista, valor) => vista.IsVisible = vista._indicador.IsRunning = valor);
    public static readonly BindableProperty MensajeProperty = Propiedad<IndicadorCargaVisual, string>(nameof(Mensaje), "Cargando…",
        (vista, valor) => vista._texto.Text = valor);
    public bool Ocupado { get => (bool)GetValue(OcupadoProperty); set => SetValue(OcupadoProperty, value); }
    public string Mensaje { get => (string)GetValue(MensajeProperty); set => SetValue(MensajeProperty, value); }

    private readonly ActivityIndicator _indicador = new() { WidthRequest = Recurso<double>("IconRegular") };
    private readonly Label _texto = Texto("Cargando…");

    public IndicadorCargaVisual()
    {
        AutomationProperties.SetIsInAccessibleTree(_indicador, false);
        _texto.VerticalOptions = LayoutOptions.Center;
        Content = Tarjeta(Fila(_indicador, _texto));
        IsVisible = false;
    }
}
