using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.ViewModels;
using static ECORUTA_RAEE.Views.DisenoVisual;
using static ECORUTA_RAEE.Views.TarjetasDemo;

namespace ECORUTA_RAEE.Views;

public partial class EstadisticasPage : ContentPage
{
    private readonly EstadisticasViewModel _viewModel = new();
    private readonly DonaCategorias _dona = new();

    public EstadisticasPage()
    {
        InitializeComponent();
        BindingContext = _viewModel;
        FiltroTerritorio.BindingContext = _viewModel.Territorio;
        FiltroTerritorio.RestablecerCommand = _viewModel.RestablecerFiltrosCommand;
        _viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(EstadisticasViewModel.Panel))
                MostrarPanel();
        };
        _viewModel.Territorio.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(FiltrosTerritorialesViewModel.Resumen))
                MostrarNavegacionTerritorial();
        };
        MostrarPanel();
        MostrarNavegacionTerritorial();
    }

    protected override void OnDisappearing()
    {
        _viewModel.Desactivar();
        base.OnDisappearing();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.ActivarAsync();
    }

    private void MostrarNavegacionTerritorial()
    {
        var filtros = _viewModel.Territorio;
        var actualizar = new Button { Text = "Actualizar", Style = Estilo("AccionVisual"), Command = _viewModel.ActualizarCommand };
        if (filtros.Ambito == default)
        {
            NavegacionTerritorial.Content = actualizar;
            return;
        }
        var subir = new Button { Text = "Ámbito superior", Style = Estilo("AccionVisual"), ImageSource = "ui_contraer.png" };
        SemanticProperties.SetHint(subir, "Sube un nivel en los filtros territoriales");
        subir.Clicked += (_, _) => filtros.Subir();
        NavegacionTerritorial.Content = Distribuir(subir, actualizar);
    }

    private void MostrarPanel()
    {
        Detalle.Clear();
        if (_dona.Parent is Border tarjetaAnterior)
            tarjetaAnterior.Content = null;
        var filtros = _viewModel.Territorio;
        if (_viewModel.Panel is not { } panel)
        {
            Resumen.Content = new EncabezadoSeccionVisual { Titulo = "Resumen ambiental", Descripcion = filtros.Resumen };
            return;
        }

        if (panel.SinSolicitudes)
        {
            Resumen.Content = new EncabezadoSeccionVisual { Titulo = "Resumen ambiental", Descripcion = filtros.Resumen };
            bool global = filtros.Ambito == default;
            Detalle.Add(new MensajeVisual
            {
                Titulo = global ? "Aún no hay solicitudes registradas" : "Sin datos para este ámbito",
                Descripcion = global ? "Aquí se mostrarán los datos cuando se registren solicitudes o jornadas."
                    : "Prueba con otro territorio o restablece los filtros.",
                Icono = "panel"
            });
            return;
        }

        var indicadores = panel.Indicadores;
        var titulo = Texto("Resumen ambiental", "HeroSupporting");
        SemanticProperties.SetHeadingLevel(titulo, SemanticHeadingLevel.Level1);
        var peso = Texto(PesoVisible(indicadores.PesoVigente), "HeroTitle");
        peso.FontSize = 32;
        Resumen.Content = new Border
        {
            Style = Estilo("CabeceraVisual"),
            Content = new VerticalStackLayout
            {
                Spacing = Espacio,
                Children = { Fila(titulo, IconoSobreSuperficie("estadisticas"), izquierdaFlexible: true),
                    Texto(filtros.Resumen, "HeroSupporting"), peso, Texto("Peso estimado registrado", "HeroSupporting"),
                    Distribuir(MetricaCabecera("Solicitudes registradas", "panel", indicadores.Solicitudes),
                        MetricaCabecera("Unidades físicas", "equipo", indicadores.UnidadesEquipos)) }
            }
        };

        Detalle.Add(new EncabezadoSeccionVisual { Titulo = "Disponibilidad de recogida" });
        Detalle.Add(Distribuir(
            Metrica("Solicitudes elegibles", "listo", panel.CantidadElegible),
            Metrica("Peso elegible", "peso", PesoVisible(panel.PesoElegible)),
            Metrica("Municipios disponibles", "punto", panel.MunicipiosDisponibles, "violeta"),
            Metrica("Sin ubicación válida", "sin_ubicacion", panel.SinCoordenadas, "ambar"),
            Metrica("Históricas sin territorio confirmado", "punto", panel.HistoricasPendientes, "ambar")));

        _dona.Categorias = panel.Categorias;
        _dona.PesoSolicitudes = indicadores.PesoVigente;
        Detalle.Add(new Border { Style = Estilo("TarjetaVisual"), Content = _dona });
        Detalle.Add(DistribucionTerritorial(panel));

        Detalle.Add(new EncabezadoSeccionVisual
        {
            Titulo = "Actividad",
            Descripcion = "Pendiente es el estado registrado. Una solicitud pendiente también puede tener una jornada activa."
        });
        Detalle.Add(Distribuir(
            Metrica("Estado registrado Pendiente", "reloj", indicadores.Pendientes, "ambar"),
            Metrica("Solicitudes en jornadas activas", "calendario", panel.Jornadas.SolicitudesAsignadas, "azul", "Jornadas programadas o en curso"),
            Metrica("Registros de equipos", "equipo", indicadores.RegistrosResiduos, "violeta")));

        Detalle.Add(new EncabezadoSeccionVisual { Titulo = "Jornadas" });
        Detalle.Add(Distribuir(
            Metrica("Jornadas programadas", "calendario", panel.Jornadas.Programadas, "azul"),
            Metrica("Jornadas canceladas", "cancelada", panel.Jornadas.Canceladas, "gris")));
        Detalle.Add(Distribuir(
            Metrica("Jornadas en curso", "ruta", panel.Jornadas.EnCurso, "azul"),
            Metrica("Jornadas finalizadas", "listo", panel.Jornadas.Finalizadas),
            Metrica("Paradas atendidas", "punto", panel.Jornadas.Atendidas)));
        Detalle.Add(new EncabezadoSeccionVisual { Titulo = "Resultados de recogida",
            Descripcion = "Cada intento pertenece a una jornada iniciada. Las confirmaciones y reprogramaciones cuentan solicitudes únicas." });
        Detalle.Add(Distribuir(
            Metrica("Intentos de recogida", "ruta", panel.Jornadas.Intentos),
            Metrica("Recogidas registradas", "equipo", panel.Jornadas.Recogidas),
            Metrica("Recogidas por confirmar", "reloj", panel.Jornadas.PorConfirmar, "ambar"),
            Metrica("Confirmadas por ciudadanos", "listo", panel.Jornadas.Confirmadas),
            Metrica("Incidencias pendientes", "advertencia", panel.Jornadas.IncidenciasPendientes, "ambar"),
            Metrica("Incidencias resueltas", "listo", panel.Jornadas.IncidenciasResueltas),
            Metrica("Inconformidades", "advertencia", panel.Jornadas.Inconformidades, "ambar"),
            Metrica("Solicitudes reprogramadas", "calendario", panel.Jornadas.Reprogramadas, "azul")));
        Detalle.Add(Alertas(panel));
    }

    private static string PesoVisible(double peso) => peso is > 0 and < .01 ? $"< {.01:N2} kg" : $"{peso:#,0.##} kg";

    private static MetricaVisual MetricaCabecera(string etiqueta, string icono, object valor)
    {
        var metrica = Metrica(etiqueta, icono, valor);
        metrica.EnCabecera = true;
        return metrica;
    }

    private Border DistribucionTerritorial(PanelAmbiental panel)
    {
        var filtros = _viewModel.Territorio;
        var filas = new VerticalStackLayout { Spacing = EspacioGrupo };
        filas.Add(new EncabezadoSeccionVisual { Titulo = "Distribución territorial", Descripcion = panel.NivelDistribucion });
        if (panel.Distribucion.Count == 0)
            filas.Add(Texto("Sin solicitudes en este ámbito."));
        foreach (var territorio in panel.Distribucion)
        {
            var fila = new VerticalStackLayout { Spacing = 4 };
            var peso = PesoVisible(territorio.Peso);
            bool interactiva = filtros.PuedeExplorar(territorio.Id);
            if (interactiva)
            {
                var explorar = new Button { Text = $"{territorio.Nombre} · {peso}", Style = Estilo("AccionVisual") };
                SemanticProperties.SetHint(explorar, "Explora este ámbito territorial");
                explorar.Clicked += (_, _) => filtros.Explorar(territorio.Id);
                fila.Add(explorar);
            }
            else
                fila.Add(Texto($"{territorio.Nombre} · {peso}", "VisualLabelStrong"));

            if (panel.Indicadores.PesoVigente > 0)
            {
                var barra = new ProgressBar { Style = Estilo("ProgressTrack"), Progress = territorio.Proporcion };
                AutomationProperties.SetIsInAccessibleTree(barra, false);
                string porcentaje = territorio.Proporcion is > 0 and < .001
                    ? $"Menos de {.001:P1}" : $"{territorio.Proporcion:P1}";
                var leyenda = Texto($"{porcentaje} del peso registrado en este ámbito", "VisualCaption");
                if (interactiva)
                {
                    // La barra amplía el área para tocar. El botón nativo es el destino accesible.
                    var zonaTactil = new VerticalStackLayout { MinimumHeightRequest = Toque, Padding = new Thickness(0, 6),
                        Spacing = 4, Children = { barra, leyenda } };
                    var gesto = new TapGestureRecognizer { Command = new Command(() => filtros.Explorar(territorio.Id)) };
                    zonaTactil.GestureRecognizers.Add(gesto);
                    fila.Add(zonaTactil);
                }
                else
                {
                    fila.Add(barra);
                    fila.Add(leyenda);
                }
            }
            else
                fila.Add(Texto("Sin peso registrado en el ámbito", "VisualCaption"));
            filas.Add(fila);
        }
        return Tarjeta(filas);
    }

    private View Alertas(PanelAmbiental panel)
    {
        var alertas = new VerticalStackLayout { Spacing = Espacio };
        alertas.Add(new EncabezadoSeccionVisual
        {
            Titulo = "Alertas de recogida",
            Descripcion = _viewModel.Territorio.MostrarNotaDistrito
                ? "Los umbrales y las alertas corresponden al municipio completo. Se cuentan las jornadas con paradas en el distrito."
                : "Se considera próximo un grupo que alcanza el 75 % de alguno de los umbrales."
        });
        if (panel.Alertas.Count == 0)
            alertas.Add(new MensajeVisual { Titulo = "Sin alertas de recogida en este ámbito", Icono = "umbral" });
        foreach (var alerta in panel.Alertas)
        {
            var zona = alerta.Disponibilidad;
            alertas.Add(Tarjeta(new FilaInformacionVisual
            {
                Titulo = alerta.ZonaVisible, Descripcion = zona.TipoAgrupacion, Icono = "umbral"
            },
            new EtiquetaEstadoVisual { Estado = alerta.EsLista ? EstadoOperativoVisual.Disponible : EstadoOperativoVisual.ProximaAlUmbral },
            new MedidorUmbralesVisual { Cantidad = zona.Cantidad, MetaCantidad = zona.Umbrales.Cantidad,
                Peso = zona.Peso, MetaPeso = zona.Umbrales.Peso },
            Boton("Consultar grupo", () => Shell.Current.GoToAsync(AlertaGestion.RutaJornada,
                new ShellNavigationQueryParameters
                {
                    [zona.MunicipioId is null ? "Zona" : "MunicipioId"] = zona.MunicipioId ?? zona.Zona
                }))));
        }
        alertas.Add(Boton("Consultar jornadas", () => Shell.Current.GoToAsync("//principal/jornadas"), true));
        return alertas;
    }
}
