using System.Text.Json;
using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.Services;
using ECORUTA_RAEE.ViewModels;

namespace ECORUTA_RAEE.Views;

public partial class MapaJornadaPage : ContentPage
{
    private const string Atribucion = "https://www.openstreetmap.org/copyright";
    private const string Origen = "about:blank";
    private readonly int _jornadaId;
    private int? _solicitudId;
    private readonly bool _consultaDeCampo;
    private readonly int? _paradaInicial;
    private readonly string _sesion = Guid.NewGuid().ToString("N");
    private readonly CancellationTokenSource _vida = new();
    private bool _iniciada;
    private bool _lista;
    private bool _cerrando;
    public bool MapaListo => _lista && !_cerrando;

    internal MapaJornadaPage(int jornadaId, bool consultaDeCampo = false, int? paradaInicial = null)
    {
        InitializeComponent();
        _jornadaId = jornadaId;
        _consultaDeCampo = consultaDeCampo;
        _paradaInicial = paradaInicial;
    }

    internal static MapaJornadaPage ParaSolicitud(int id) =>
        new(0) { _solicitudId = id, Title = "Ubicación de recogida" };

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_iniciada)
        {
            await RevalidarMapaCampoAsync();
            return;
        }
        await CargarMapaAsync();
    }

    private async Task CargarMapaAsync()
    {
        if (_iniciada || _cerrando || _vida.IsCancellationRequested)
            return;
        _iniciada = true;
        ReintentarMapa.IsVisible = false;

        bool cambioDeJornada = false;
        bool consultada = await OperacionBaseDatos.EjecutarAsync(async () =>
        {
            if (_solicitudId is int solicitudId)
            {
                var fila = (await SolicitudService.Instancia.ObtenerVistaCiudadanaAsync(solicitudId)).SingleOrDefault();
                if (fila?.Solicitud is { } s && Coordenadas.SonValidas(s))
                    if (!_vida.IsCancellationRequested)
                        BindingContext = new MapaJornada("Ubicación de recogida", s.Estado, "",
                        0, [new(s.Id, null, s.CodigoSolicitud, s.DireccionReferencia, s.LugarRecogida,
                            $"{s.PesoTotalEstimado:0.##} kg", null, s.Latitud, s.Longitud)]);
                return;
            }
            if (_consultaDeCampo)
            {
                var mapaCampo = await JornadaService.Instancia.ObtenerMapaCampoAsync(_jornadaId, _paradaInicial);
                if (!_vida.IsCancellationRequested)
                    BindingContext = mapaCampo;
                cambioDeJornada = mapaCampo is null;
                return;
            }
            var jornada = await JornadaService.Instancia.ObtenerDetalleAsync(_jornadaId, incluirRutaCancelada: true);
            if (jornada is not null && !_vida.IsCancellationRequested)
                BindingContext = MapaJornada.Crear(jornada);
        });
        if (_vida.IsCancellationRequested)
            return;
        if (BindingContext is not MapaJornada datos)
        {
            EstadoMapa.Text = cambioDeJornada ? "La jornada o la parada cambió. Vuelve al detalle para actualizar."
                : consultada ? "La jornada ya no existe." : "No se pudo consultar la jornada.";
            ReintentarMapa.IsVisible = !consultada && !_consultaDeCampo;
            return;
        }

        Aviso.IsVisible = datos.SinCoordenadas > 0;
        Aviso.Text = $"Ubicaciones incompletas · {datos.SinCoordenadas}. Consulta el listado y completa los puntos antes de la recogida en campo.";
        ResumenParadas.Text = $"{datos.Paradas.Count - datos.SinCoordenadas} de {datos.Paradas.Count} puntos en el mapa";
        if (!datos.Paradas.Any(p => p.Ubicada))
        {
            EstadoMapa.Text = "No hay puntos para ubicar en el mapa.";
            return;
        }

        CargandoMapa.Ocupado = true;
        try
        {
            bool internet = Connectivity.Current.NetworkAccess == NetworkAccess.Internet;
            EstadoMapa.Text = internet ? "" : "Sin conexión. Puedes consultar todas las paradas.";
            var token = _vida.Token;
            var recursos = await Task.WhenAll(LeerAsync("ruta.html", token), LeerAsync("Leaflet/leaflet.css", token),
                LeerAsync("Leaflet/leaflet.js", token), LeerAsync("ruta.js", token));
            _vida.Token.ThrowIfCancellationRequested();
            if (!await RevalidarMapaCampoAsync())
                return;
            string config = JsonSerializer.Serialize(new { sesion = _sesion, internet, paradas = datos.Paradas },
                new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
            Mapa.Source = new HtmlWebViewSource { BaseUrl = Origen, Html = recursos[0]
                .Replace("/*LEAFLET_CSS*/", recursos[1]).Replace("/*LEAFLET_JS*/", recursos[2])
                .Replace("/*RUTA_JS*/", recursos[3]).Replace("/*CONFIG*/", config) };

            using var espera = CancellationTokenSource.CreateLinkedTokenSource(_vida.Token);
            espera.CancelAfter(TimeSpan.FromSeconds(15));
            while (!_lista)
            {
                await Task.Delay(250, espera.Token);
                string sesion = await Mapa.EvaluateJavaScriptAsync("window.ecorutaRuta?.sesion").WaitAsync(espera.Token);
                _lista = sesion == _sesion || sesion == JsonSerializer.Serialize(_sesion);
            }
            Todas.IsEnabled = true;
            OnPropertyChanged(nameof(MapaListo));
            if (_paradaInicial is int id && datos.Paradas.Any(p => p.Id == id && p.Ubicada))
                await EjecutarMapaAsync(FormattableString.Invariant($"centrar({id})"));
            if (internet)
                EstadoMapa.Text = datos.Paradas.Any(p => p.Orden.HasValue)
                    ? "Los números indican el orden guardado. Las líneas son tramos rectos."
                    : "Los marcadores identifican ubicaciones individuales.";
            ReintentarMapa.IsVisible = false;
        }
        catch (OperationCanceledException) when (_vida.IsCancellationRequested) { }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or OperationCanceledException)
        {
            EstadoMapa.Text = "No se pudo mostrar el mapa. El listado sigue disponible.";
            ReintentarMapa.IsVisible = !_vida.IsCancellationRequested;
        }
        finally { CargandoMapa.Ocupado = false; }
    }

    private async void ReintentarMapa_Clicked(object? sender, EventArgs e)
    {
        if (_cerrando || _vida.IsCancellationRequested || CargandoMapa.Ocupado)
            return;
        _lista = false;
        Todas.IsEnabled = false;
        Mapa.Source = new UrlWebViewSource { Url = Origen };
        BindingContext = null;
        _iniciada = false;
        await CargarMapaAsync();
    }

    private static async Task<string> LeerAsync(string nombre, CancellationToken cancelar)
    {
        using var archivo = await FileSystem.OpenAppPackageFileAsync("Mapa/" + nombre);
        using var lector = new StreamReader(archivo);
        return await lector.ReadToEndAsync(cancelar);
    }

    private async void Mapa_Navigating(object? sender, WebNavigatingEventArgs e)
    {
        if (!_lista && (string.IsNullOrEmpty(e.Url) || e.Url == Origen))
            return;
        e.Cancel = true;
        if (e.Url == Atribucion)
        {
            try { await Launcher.Default.OpenAsync(new Uri(Atribucion)); }
            catch (Exception) { EstadoMapa.Text = "No se pudo abrir la atribución."; }
        }
    }

    private async void Todas_Clicked(object? sender, EventArgs e) => await EjecutarMapaAsync("mostrarTodas()");

    private async void Parada_Clicked(object? sender, EventArgs e)
    {
        if (sender is Button { CommandParameter: ParadaMapa { Ubicada: true } parada })
            await EjecutarMapaAsync(FormattableString.Invariant($"centrar({parada.Id})"));
    }

    private async Task EjecutarMapaAsync(string accion)
    {
        if (!_lista || _vida.IsCancellationRequested || !await RevalidarMapaCampoAsync())
            return;
        try
        {
            await Mapa.EvaluateJavaScriptAsync("window.ecorutaRuta?." + accion)
                .WaitAsync(TimeSpan.FromSeconds(5), _vida.Token);
        }
        catch (OperationCanceledException) when (_vida.IsCancellationRequested) { }
        catch (Exception) { EstadoMapa.Text = "No se pudo centrar el mapa. Consulta el listado."; }
    }

    private async Task<bool> RevalidarMapaCampoAsync()
    {
        if (!_consultaDeCampo)
            return true;
        bool vigente = false;
        await OperacionBaseDatos.EjecutarAsync(async () =>
            vigente = await JornadaService.Instancia.PuedeVerMapaCampoAsync(_jornadaId, _paradaInicial));
        if (_vida.IsCancellationRequested)
            return false;
        if (vigente)
            return true;
        _lista = Todas.IsEnabled = false;
        OnPropertyChanged(nameof(MapaListo));
        BindingContext = null;
        Mapa.Source = new UrlWebViewSource { Url = Origen };
        Aviso.IsVisible = false;
        ResumenParadas.Text = "";
        EstadoMapa.Text = "La jornada o la asignación cambió. Vuelve al listado para actualizar.";
        return false;
    }

    private async void Volver_Clicked(object? sender, EventArgs e) => await CerrarAsync();

    private async Task CerrarAsync()
    {
        if (_cerrando || !ReferenceEquals(Navigation.ModalStack.LastOrDefault(), this))
            return;
        _cerrando = true;
        _vida.Cancel();
        _lista = false;
        OnPropertyChanged(nameof(MapaListo));
        Mapa.Navigating -= Mapa_Navigating;
        Mapa.Source = new UrlWebViewSource { Url = Origen };
        await Navigation.PopModalAsync();
    }

    protected override bool OnBackButtonPressed()
    {
        _ = CerrarAsync();
        return true;
    }

    protected override void OnHandlerChanged()
    {
        base.OnHandlerChanged();
        if (Handler is null && _iniciada)
            _vida.Cancel();
    }
}
