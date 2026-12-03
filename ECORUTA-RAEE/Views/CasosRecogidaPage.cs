using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.Services;
using ECORUTA_RAEE.ViewModels;
using static ECORUTA_RAEE.Views.DisenoVisual;
using static ECORUTA_RAEE.Views.TarjetasDemo;

namespace ECORUTA_RAEE.Views;

internal sealed class CasosRecogidaPage : ContentPage
{
    private static readonly string[] Tipos = ["Todos los tipos", "Incidencia", "Inconformidad", "Recogida sin propietario"];
    private readonly VerticalStackLayout _casos = new() { Spacing = Espacio };
    private readonly SearchBar _codigo = new() { Placeholder = "Buscar por código de solicitud", MinimumHeightRequest = 48 };
    private readonly Picker _tipo = new() { ItemsSource = Tipos, SelectedIndex = 0, MinimumHeightRequest = 48 };
    private readonly Picker _estado = new() { ItemsSource = new[] { "Todos los estados", "Pendientes", "Resueltos" },
        SelectedIndex = 0, MinimumHeightRequest = 48 };
    private readonly ActivityIndicator _carga = new() { IsVisible = false };
    private bool _cargando;
    private bool _resolviendo;
    private int _pagina = 1;
    private string _busqueda = "";
    private string? _filtroTipo;
    private bool? _resuelto;

    internal CasosRecogidaPage()
    {
        Title = "Incidencias de recogida";
        Style = Estilo("CanvasVisual");
        SemanticProperties.SetDescription(_codigo, "Código de solicitud");
        SemanticProperties.SetDescription(_tipo, "Tipo de caso");
        SemanticProperties.SetDescription(_estado, "Estado del caso");
        SemanticProperties.SetDescription(_carga, "Cargando casos");
        _codigo.SearchButtonPressed += async (_, _) => await AplicarFiltrosAsync();
        _codigo.BackgroundColor = Colors.Transparent;
        _codigo.SetAppThemeColor(SearchBar.TextColorProperty, ColorRecurso("TextPrimary"), ColorRecurso("NightInk"));
        _codigo.SetAppThemeColor(SearchBar.PlaceholderColorProperty, ColorRecurso("TextMuted"), ColorRecurso("NightMuted"));
        _tipo.SetAppThemeColor(Picker.TextColorProperty, ColorRecurso("TextPrimary"), ColorRecurso("NightInk"));
        _tipo.SetAppThemeColor(Picker.TitleColorProperty, ColorRecurso("TextSecondary"), ColorRecurso("NightMuted"));
        _estado.SetAppThemeColor(Picker.TextColorProperty, ColorRecurso("TextPrimary"), ColorRecurso("NightInk"));
        _estado.SetAppThemeColor(Picker.TitleColorProperty, ColorRecurso("TextSecondary"), ColorRecurso("NightMuted"));
        var filtros = Tarjeta(
            new EncabezadoSeccionVisual { Titulo = "Buscar y filtrar", Descripcion = "Filtra los casos sin alterar su historial." },
            new MarcoCampo { Content = _codigo },
            DisenoVisual.Distribuir(new MarcoCampo { Content = _tipo }, new MarcoCampo { Content = _estado }),
            Boton("Buscar casos", AplicarFiltrosAsync, true));
        Content = JornadasVisuales.Fondo(new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = MargenPantalla, Spacing = EspacioGrupo,
                Children =
                {
                    JornadasVisuales.Encabezado("Revisión de recogidas", "Incidencias, inconformidades y resoluciones administrativas.", "advertencia"),
                    filtros,
                    _carga, _casos
                }
            }
        });
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await CargarAsync(_pagina);
    }

    private Task AplicarFiltrosAsync()
    {
        if (_cargando || _resolviendo)
            return Task.CompletedTask;
        _busqueda = _codigo.Text ?? "";
        _filtroTipo = _tipo.SelectedIndex > 0 ? Tipos[_tipo.SelectedIndex] : null;
        _resuelto = _estado.SelectedIndex switch { 1 => false, 2 => true, _ => null };
        return CargarAsync(1);
    }

    private async Task CargarAsync(int pagina)
    {
        if (_cargando)
            return;
        _cargando = true;
        _carga.IsVisible = _carga.IsRunning = true;
        _casos.Clear();
        try
        {
            if (!await OperacionBaseDatos.EjecutarAsync(async () =>
            {
                var resultado = await SeguimientoRecogidaService.ObtenerCasosAsync(pagina, _busqueda, _filtroTipo, _resuelto);
                _pagina = resultado.Pagina.Numero;
                _casos.Add(new EncabezadoSeccionVisual
                {
                    Titulo = PresentacionTexto.Cantidad(resultado.Pendientes, "caso pendiente", "casos pendientes"),
                    Descripcion = PresentacionTexto.Cantidad(resultado.Pagina.Total, "caso encontrado", "casos encontrados")
                });
                if (resultado.Pagina.Total == 0)
                    _casos.Add(MensajeVisual.Crear("Sin casos para estos filtros", "", "listo", TonoVisual.Neutro));
                foreach (var caso in resultado.Pagina.Registros)
                    _casos.Add(Tarjeta(
                        new EncabezadoSeccionVisual { Titulo = caso.Codigo, Descripcion = caso.TipoCaso },
                        new FilaInformacionVisual { Titulo = PresentacionTexto.NombreTerritorial(caso.Zona), Icono = "punto",
                            Descripcion = $"Jornada {caso.JornadaId} · {caso.FechaProgramada:d}" },
                        MensajeVisual.Crear(caso.Resolucion switch
                            {
                                "Reprogramar" => "Autorizado para otro intento",
                                "Cerrar" => "Cerrado sin recogida confirmada",
                                _ => "Pendiente de revisión"
                            }, caso.Recolector ?? "Sin responsable registrado", caso.Resolucion is null ? "reloj" : "listo",
                            caso.Resolucion is null ? TonoVisual.Ambar : caso.Resolucion == "Reprogramar" ? TonoVisual.Azul : TonoVisual.Neutro,
                            compacto: true),
                        Boton("Ver caso", () => MostrarCasoAsync(caso))));
                if (resultado.Pagina.TotalPaginas > 1)
                {
                    var anterior = Boton("Anterior", () => CargarAsync(_pagina - 1));
                    var siguiente = Boton("Siguiente", () => CargarAsync(_pagina + 1));
                    anterior.IsEnabled = resultado.Pagina.HayAnterior;
                    siguiente.IsEnabled = resultado.Pagina.HaySiguiente;
                    _casos.Add(Texto($"Página {_pagina} de {resultado.Pagina.TotalPaginas}"));
                    _casos.Add(DisenoVisual.Distribuir(anterior, siguiente));
                }
            }))
            {
                _casos.Add(MensajeVisual.Crear("No se pudieron cargar los casos", "", "advertencia", TonoVisual.Ambar));
                _casos.Add(Boton("Reintentar", () => CargarAsync(pagina)));
            }
        }
        finally
        {
            _carga.IsVisible = _carga.IsRunning = false;
            _cargando = false;
        }
    }

    private async Task MostrarCasoAsync(CasoRecogida caso)
    {
        if (_resolviendo || _cargando)
            return;
        var detalle = new VerticalStackLayout
        {
            Padding = MargenPantalla, Spacing = EspacioGrupo,
            Children =
            {
                new EncabezadoSeccionVisual { Titulo = caso.Codigo, Descripcion = caso.TipoCaso },
                Tarjeta(
                    new FilaInformacionVisual { Titulo = PresentacionTexto.NombreTerritorial(caso.Zona), Icono = "calendario",
                        Descripcion = $"Jornada {caso.JornadaId} · {caso.FechaProgramada:d} · {caso.EstadoJornada}" },
                    new FilaInformacionVisual { Titulo = caso.Recolector ?? "Sin responsable", Icono = "persona",
                        Descripcion = "Recolector del intento" })
            }
        };
        if (caso.FechaUtc is long registro)
            detalle.Add(Tarjeta(new EncabezadoSeccionVisual { Titulo = caso.Tipo == "Recogida" ? "Recogida registrada" : "Incidencia registrada",
                Descripcion = FechaLocal(registro) }, Texto(caso.Motivo ?? ""), Texto(caso.Observaciones ?? "")));
        if (caso.FechaRespuestaUtc is long informe)
            detalle.Add(Tarjeta(new EncabezadoSeccionVisual { Titulo = "Reporte ciudadano", Descripcion = FechaLocal(informe) },
                Texto(caso.DescripcionCiudadana ?? "")));
        if (caso.FechaResolucionUtc is long resolucion)
            detalle.Add(Tarjeta(new EncabezadoSeccionVisual { Titulo = caso.Resolucion == "Reprogramar"
                    ? "Nueva programación autorizada" : "Cerrado sin recogida confirmada",
                Descripcion = $"{FechaLocal(resolucion)} · {caso.Gestor}" }, Texto(caso.Justificacion ?? "")));
        var pagina = new ContentPage { Title = "Detalle del caso", Style = Estilo("CanvasVisual"),
            Content = JornadasVisuales.Fondo(new ScrollView { Content = detalle }) };
        detalle.Insert(0, new EncabezadoSecundario("Detalle del caso", () => Navigation.PopModalAsync()));
        detalle.Add(Boton("Ver seguimiento de la solicitud",
            () => Navigation.PushModalAsync(new ConsultaCiudadanaPage(caso.SolicitudId))));
        if (caso.Resolucion is null)
        {
            if (caso.PuedeReprogramar)
            {
                var autorizar = Boton("Autorizar reprogramación", () => ResolverAsync(pagina, caso, reprogramar: true), true);
                autorizar.Style = Estilo("NavigationAction");
                detalle.Add(autorizar);
            }
            else if (caso.TipoCaso != "Recogida sin propietario")
                detalle.Add(Texto("Puedes autorizar otro intento cuando finalice la jornada."));
            var cerrar = Boton("Cerrar sin recogida confirmada", () => ResolverAsync(pagina, caso, reprogramar: false));
            cerrar.Style = Estilo("WarningAction");
            detalle.Add(cerrar);
        }
        _resolviendo = true;
        try { await Navigation.PushModalAsync(pagina); }
        finally { _resolviendo = false; }
    }

    private async Task ResolverAsync(Page pagina, CasoRecogida caso, bool reprogramar)
    {
        if (_resolviendo)
            return;
        _resolviendo = true;
        try
        {
            string titulo = reprogramar ? "Autorizar reprogramación" : "Cerrar sin recogida confirmada";
            string mensaje = reprogramar
                ? "Verifica que los equipos no se recogieron y explica cómo lo comprobaste."
                : "Explica por qué se cierra el caso sin confirmación de recogida.";
            string? nota = await pagina.DisplayPromptAsync(titulo, mensaje, "Continuar", "Volver", maxLength: 500);
            if (nota is null)
                return;
            if (string.IsNullOrWhiteSpace(nota))
            {
                await pagina.DisplayAlertAsync("Justificación necesaria", "Escribe el motivo de la resolución.", "Entendido");
                return;
            }
            if (!await pagina.DisplayAlertAsync(titulo, reprogramar
                ? $"Confirmo que verifiqué que los equipos de {caso.Codigo} siguen pendientes de recogida."
                : $"El caso de {caso.Codigo} se cerrará sin confirmar la recogida.", "Confirmar", "Volver"))
                return;
            bool aplicada = false;
            if (await OperacionBaseDatos.EjecutarAsync(async () => aplicada = await SeguimientoRecogidaService.ResolverAsync(
                caso.JornadaId, caso.SolicitudId, reprogramar, nota)))
            {
                await pagina.DisplayAlertAsync(aplicada ? "Resolución registrada" : "El caso cambió",
                    aplicada ? "Puedes consultar la resolución en el historial del caso."
                        : "Vuelve a consultar el caso para ver su estado actual.", "Aceptar");
                await Navigation.PopModalAsync();
            }
        }
        finally { _resolviendo = false; }
    }

    private static string FechaLocal(long ticks) => new DateTime(ticks, DateTimeKind.Utc).ToLocalTime().ToString("g");
}
