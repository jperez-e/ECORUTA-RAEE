using ECORUTA_RAEE.Models;
using Microsoft.Maui.Layouts;
using static ECORUTA_RAEE.Views.DisenoVisual;
using static ECORUTA_RAEE.Views.TarjetasDemo;

namespace ECORUTA_RAEE.Views;

internal static class JornadasVisuales
{
    internal static View Fondo(View contenido)
    {
        var patron = new Image
        {
            Source = "acceso_circuitos.png", Aspect = Aspect.AspectFill,
            Opacity = 0.035, InputTransparent = true
        };
        AutomationProperties.SetIsInAccessibleTree(patron, false);
        return new Grid
        {
            Children =
            {
                patron,
                contenido
            }
        };
    }

    internal static Border Encabezado(string titulo, string descripcion, string icono = "camion")
    {
        var texto = Texto(titulo, "HeroTitle");
        SemanticProperties.SetHeadingLevel(texto, SemanticHeadingLevel.Level1);
        var fila = new Grid { ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star) }, ColumnSpacing = 12 };
        fila.Add(Icono(icono, 32), 0, 0);
        fila.Add(new VerticalStackLayout { Spacing = 4, Children = { texto, Texto(descripcion, "HeroSupporting") } }, 1, 0);
        return new Border { Style = Estilo("CabeceraVisual"), Content = fila };
    }

    internal static Border Ficha(ResumenJornadaCampo jornada, bool cancelada, Func<Task>? abrir = null, bool mostrarResponsable = false)
    {
        var territorio = new FilaInformacionVisual { Titulo = jornada.ZonaVisible, Descripcion = jornada.TipoAgrupacion, Icono = "camion" };
        var cuerpo = new VerticalStackLayout
        {
            Spacing = Espacio,
            Children =
            {
                Fila(new BloqueFechaVisual { Fecha = jornada.Fecha }, territorio),
                EstadoJornada(jornada.Estado),
                Resumen(jornada.Paradas, jornada.Unidades, jornada.Peso),
                Orden(jornada.Orden, jornada.Metodo, cancelada)
            }
        };
        if (mostrarResponsable)
            cuerpo.Add(new FilaInformacionVisual { Titulo = jornada.Recolector ??
                (cancelada ? "Sin responsable registrado" : "Pendiente de asignación"),
                Descripcion = "Recolector responsable", Icono = "persona" });
        if (abrir is not null)
            cuerpo.Add(Boton(cancelada || jornada.Estado == JornadaRecoleccion.Finalizada ? "Ver historial" : "Ver jornada", abrir));
        return Tarjeta(cuerpo);
    }

    internal static View EstadoJornada(string estado) => estado switch
    {
        JornadaRecoleccion.EnCurso => MensajeVisual.Crear(estado, "", "ruta", TonoVisual.Azul, compacto: true),
        JornadaRecoleccion.Finalizada => MensajeVisual.Crear(estado, "", "listo", TonoVisual.Verde, compacto: true),
        _ => new EtiquetaEstadoVisual { Estado = estado == JornadaRecoleccion.Cancelada
            ? EstadoOperativoVisual.Cancelada : EstadoOperativoVisual.Programada }
    };

    internal static View Progreso(int total, int recogidas, int incidencias, long? inicio, long? fin)
    {
        int atendidas = recogidas + incidencias;
        double proporcion = total == 0 ? 0 : (double)atendidas / total;
        var barra = new ProgressBar { Progress = proporcion };
        barra.SetAppThemeColor(ProgressBar.ProgressColorProperty, ColorRecurso("PrimaryGreen"), ColorRecurso("NightGreen"));
        SemanticProperties.SetDescription(barra, $"{atendidas} de {total} paradas atendidas");
        var metricas = new Grid
        {
            ColumnDefinitions = { new(GridLength.Star), new(GridLength.Star) },
            RowDefinitions = { new(GridLength.Auto), new(GridLength.Auto) },
            ColumnSpacing = Espacio, RowSpacing = Espacio
        };
        metricas.Add(Metrica("Recogidas", "listo", recogidas, "verde"), 0, 0);
        metricas.Add(Metrica("Incidencias", "advertencia", incidencias, "ambar"), 1, 0);
        metricas.Add(Metrica("Pendientes", "reloj", Math.Max(0, total - atendidas), "azul"), 0, 1);
        metricas.SetColumnSpan(metricas.Children.Last(), 2);
        var datos = new List<View>
        {
            new EncabezadoSeccionVisual { Titulo = "Progreso de recogida" },
            Texto($"{atendidas} de {total} atendidas · {proporcion:P0}", "VisualLabelStrong"), barra,
            metricas
        };
        if (inicio is long i)
            datos.Add(Texto($"Inicio: {new DateTime(i, DateTimeKind.Utc).ToLocalTime():g}", "VisualCaption"));
        if (fin is long f)
            datos.Add(Texto($"Finalización: {new DateTime(f, DateTimeKind.Utc).ToLocalTime():g}", "VisualCaption"));
        return Tarjeta(datos.ToArray());
    }

    internal static View Resultado(string estado, ResultadoParada? resultado, bool mostrarMotivo)
    {
        string detalle = resultado is null ? "" : $"Registro: {resultado.FechaLocal:g}";
        if (resultado is { Recogida: false } && mostrarMotivo)
            detalle += $"\n{resultado.Motivo}" + (string.IsNullOrWhiteSpace(resultado.Observaciones) ? "" : $"\n{resultado.Observaciones}");
        return MensajeVisual.Crear(estado, detalle, resultado is null ? "reloj" : resultado.Recogida ? "listo" : "advertencia",
            resultado is null ? TonoVisual.Azul : resultado.Recogida ? TonoVisual.Verde : TonoVisual.Ambar);
    }

    internal static View Resumen(int paradas, long unidades, double peso, string etiqueta = "Paradas")
    {
        var metricas = new Grid
        {
            ColumnDefinitions = { new(GridLength.Star), new(GridLength.Star) },
            RowDefinitions = { new(GridLength.Auto), new(GridLength.Auto) },
            ColumnSpacing = Espacio, RowSpacing = Espacio
        };
        metricas.Add(new MetricaVisual { Etiqueta = etiqueta, Valor = paradas.ToString("N0"), Icono = "punto", Tono = "azul", IconoEnmarcado = true }, 0, 0);
        metricas.Add(new MetricaVisual { Etiqueta = "Unidades físicas", Valor = unidades.ToString("N0"), Icono = "equipo", Tono = "verde", IconoEnmarcado = true }, 1, 0);
        metricas.Add(new MetricaVisual { Etiqueta = "Peso estimado", Valor = $"{peso:0.##} kg", Icono = "peso", Tono = "violeta", IconoEnmarcado = true }, 0, 1);
        metricas.SetColumnSpan(metricas.Children.Last(), 2);
        return metricas;
    }

    internal static View Orden(EstadoOrdenCampo orden, MetodoRuta? metodo = null, bool historico = false) =>
        (orden, metodo, historico) switch
        {
            (EstadoOrdenCampo.Vigente, MetodoRuta.Antiguedad, _) =>
                MensajeVisual.Crear(historico ? "Orden histórico por antigüedad" : "Orden alternativo por antigüedad", "",
                    "reloj", TonoVisual.Azul, compacto: true),
            (EstadoOrdenCampo.Vigente, _, true) =>
                MensajeVisual.Crear("Orden histórico disponible", "", "ruta", TonoVisual.Azul, compacto: true),
            (EstadoOrdenCampo.Vigente, _, _) => new EtiquetaEstadoVisual { Estado = EstadoOperativoVisual.RutaDisponible },
            (EstadoOrdenCampo.Desactualizado, _, _) => new EtiquetaEstadoVisual { Estado = EstadoOperativoVisual.RutaDesactualizada },
            _ => MensajeVisual.Crear(historico ? "Sin orden histórico guardado" : "Orden pendiente de generación", "",
                "ruta", TonoVisual.Neutro, compacto: true)
        };

    internal static string DetalleParada(SolicitudRecoleccion solicitud, long unidades, string? nota = null) =>
        string.Join("\n", new[] { solicitud.LugarRecogida, solicitud.DireccionReferencia,
            $"{ParadaCampo.UnidadesVisibles(unidades)} · {solicitud.PesoTotalEstimado:0.##} kg estimados", nota }
            .Where(s => !string.IsNullOrWhiteSpace(s)));
}

/// <summary>Selector de cinco secciones de jornadas con presentación en chips y comportamiento accesible.</summary>
internal sealed class SelectorJornadasVisual : ContentView
{
    private readonly FlexLayout _fila = new() { Wrap = FlexWrap.Wrap, AlignItems = FlexAlignItems.Center };
    private readonly List<Button> _botones = [];
    private bool _sincronizando;

    internal string? Seleccion { get; set; }
    internal event EventHandler? SeleccionCambiada;

    internal SelectorJornadasVisual(IEnumerable<string> opciones, string seleccion)
    {
        Seleccion = seleccion;
        Content = new Border
        {
            Style = Estilo("PanelVisual"),
            Padding = new Thickness(6),
            Content = _fila
        };
        foreach (var opcion in opciones)
        {
            var boton = new Button
            {
                Text = opcion, FontFamily = "ManropeSemiBold", FontSize = 13,
                MinimumHeightRequest = 48, MinimumWidthRequest = 48,
                Padding = new Thickness(12, 8), Margin = new Thickness(2),
                CornerRadius = 12, LineBreakMode = LineBreakMode.WordWrap
            };
            SemanticProperties.SetDescription(boton, $"Mostrar jornadas: {opcion}");
            boton.Clicked += (_, _) =>
            {
                if (_sincronizando || Seleccion == opcion) return;
                Seleccion = opcion;
                Actualizar();
                SeleccionCambiada?.Invoke(this, EventArgs.Empty);
            };
            _botones.Add(boton);
            _fila.Add(boton);
        }
        Actualizar();
    }

    private void Actualizar()
    {
        _sincronizando = true;
        try
        {
            foreach (var boton in _botones)
            {
                bool activo = boton.Text == Seleccion;
                boton.SetAppThemeColor(BackgroundColorProperty,
                    ColorRecurso(activo ? "PrimaryGreen" : "CardBackground"),
                    ColorRecurso(activo ? "NightGreen" : "NightSurface"));
                boton.SetAppThemeColor(Button.TextColorProperty,
                    ColorRecurso(activo ? "White" : "ForestGreen"),
                    ColorRecurso(activo ? "BrandDeep" : "NightInk"));
                boton.BorderWidth = activo ? 0 : 1;
                boton.SetAppThemeColor(Button.BorderColorProperty, ColorRecurso("BorderColor"), ColorRecurso("NightBorder"));
                SemanticProperties.SetHint(boton, activo ? "Seleccionado" : "Toca para filtrar las jornadas");
            }
        }
        finally { _sincronizando = false; }
    }
}
