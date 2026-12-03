using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.Services;

namespace ECORUTA_RAEE.Views;

public partial class SelectorUbicacionPage : ContentPage
{
    private const string OrigenLocal = "about:blank";
    private const string Atribucion = "https://www.openstreetmap.org/copyright";
    private readonly string _sesion = Guid.NewGuid().ToString("N");
    private readonly PuntoRecogida? _inicial;
    private readonly Action<PuntoRecogida, TerritorioGeocodificado?> _alConfirmar;
    private readonly ContextoTerritorialMapa? _contexto;
    private readonly bool _puedeCambiarTerritorio;
    private readonly CancellationTokenSource _vida = new();
    private bool _iniciada;
    private bool _lista;
    private bool _ocupada;
    private bool _cerrando;
    private bool _confirmandoSalida;
    private PuntoRecogida? _puntoPreparado;
    private PuntoRecogida? _puntoSinMapa;
    private TerritorioGeocodificado? _sugerencia;
    private EncuadreTerritorial? _encuadre;

    internal SelectorUbicacionPage(PuntoRecogida? inicial, ContextoTerritorialMapa? contexto,
        bool puedeCambiarTerritorio, Action<PuntoRecogida, TerritorioGeocodificado?> alConfirmar,
        string? zonaHistorica = null)
    {
        InitializeComponent();
        _inicial = _puntoPreparado = inicial;
        _contexto = contexto;
        _puedeCambiarTerritorio = puedeCambiarTerritorio;
        _alConfirmar = alConfirmar;
        MostrarCoordenadas(_inicial);
        EstadoBusquedaLabel.Text = MensajeInicialBusqueda;
        TerritorioActual.Text = contexto is not null ? $"Territorio seleccionado · {PresentacionTexto.NombreTerritorial(contexto.Nombre)}"
            : !string.IsNullOrWhiteSpace(zonaHistorica) ? $"Zona histórica · {zonaHistorica}"
            : "Territorio por seleccionar en el formulario";
    }
    protected override async void OnAppearing()
    {
        base.OnAppearing();
#if ANDROID
        bool temaClaro = Application.Current?.RequestedTheme != AppTheme.Dark;
        if (Microsoft.Maui.ApplicationModel.Platform.CurrentActivity is MainActivity actividad)
            actividad.AplicarContrasteBarras(iconosEstadoOscuros: temaClaro, iconosNavegacionOscuros: temaClaro);
#endif
        await CargarMapaAsync();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
#if ANDROID
        if (Microsoft.Maui.ApplicationModel.Platform.CurrentActivity is MainActivity actividad)
            actividad.RestaurarBarrasShell();
#endif
    }

    private async Task CargarMapaAsync()
    {
        if (_iniciada || _cerrando)
            return;
        _iniciada = true;
        ReintentarMapa.IsVisible = false;
        SinMapa.IsVisible = false;
        bool internet = Connectivity.Current.NetworkAccess == NetworkAccess.Internet;
        ActualizarBotones();
        if (!internet)
            EstadoBusquedaLabel.Text = "Sin conexión. Puedes usar el GPS o continuar con la referencia.";
        try
        {
            var recursos = await Task.WhenAll(
                LeerRecursoAsync("selector.html"), LeerRecursoAsync("Leaflet/leaflet.css"),
                LeerRecursoAsync("Leaflet/leaflet.js"), LeerRecursoAsync("selector.js"));
            if (_cerrando)
                return;

            string config = JsonSerializer.Serialize(new
            {
                sesion = _sesion,
                inicial = _inicial is null ? null : new[] { _inicial.Latitud, _inicial.Longitud },
                internet
            });
            string html = recursos[0]
                .Replace("<!--LEAFLET_CSS-->", recursos[1])
                .Replace("/*LEAFLET_JS*/", recursos[2])
                .Replace("/*SELECTOR_JS*/", recursos[3])
                .Replace("/*CONFIG*/", config);
            Mapa.Source = new HtmlWebViewSource { Html = html, BaseUrl = OrigenLocal };
            await EsperarMapaAsync();
            if (internet && _lista && _inicial is null && _contexto is not null)
                await CargarEncuadreAsync(_contexto);
        }
        catch (OperationCanceledException) when (_cerrando)
        {
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException)
        {
            MostrarMapaNoDisponible();
        }
    }

    private static async Task<string> LeerRecursoAsync(string nombre)
    {
        using var recurso = await FileSystem.OpenAppPackageFileAsync("Mapa/" + nombre);
        using var lector = new StreamReader(recurso);
        return await lector.ReadToEndAsync();
    }

    private async void Mapa_Navigating(object? sender, WebNavigatingEventArgs e)
    {
        if (!_lista && (string.IsNullOrEmpty(e.Url) || e.Url == OrigenLocal))
            return;

        e.Cancel = true;
        if (e.Url == Atribucion)
            await AbrirEnNavegadorAsync(Atribucion);
    }

    private async Task EsperarMapaAsync()
    {
        // Android may omit Navigated for an inline HtmlWebViewSource.
        using var espera = CancellationTokenSource.CreateLinkedTokenSource(_vida.Token);
        espera.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            while (true)
            {
                await Task.Delay(250, espera.Token);
                var sesion = await Mapa.EvaluateJavaScriptAsync("window.ecoruta?.sesion")
                    .WaitAsync(espera.Token);
                if (sesion == _sesion || sesion == JsonSerializer.Serialize(_sesion))
                    break;
            }

            // Una posición obtenida durante la carga también debe llegar al marcador.
            while (_puntoSinMapa is { } punto && punto != _inicial)
            {
                if (!await ColocarPuntoAsync(punto))
                {
                    MostrarMapaNoDisponible();
                    return;
                }
                if (_puntoSinMapa == punto)
                    break;
            }
            _lista = true;
        }
        catch (OperationCanceledException) when (!_cerrando)
        {
            MostrarMapaNoDisponible();
            return;
        }
        ActualizarBotones();
        if (_puntoSinMapa is null)
            Estado.Text = "Toca el mapa o usa tu ubicación.";
    }

    private void MostrarMapaNoDisponible()
    {
        SinMapa.IsVisible = true;
        ReintentarMapa.IsVisible = !_cerrando;
        Estado.Text = "No se pudo cargar el mapa. Puedes usar el GPS o volver al formulario.";
        ActualizarBotones();
    }

    private async void ReintentarMapa_Clicked(object? sender, EventArgs e)
    {
        if (_cerrando || _ocupada)
            return;
        ReintentarMapa.IsEnabled = false;
        _iniciada = false;
        _lista = false;
        try { await CargarMapaAsync(); }
        finally { ReintentarMapa.IsEnabled = true; }
    }

    private async Task CargarEncuadreAsync(ContextoTerritorialMapa contexto)
    {
        using var espera = CancellationTokenSource.CreateLinkedTokenSource(_vida.Token);
        espera.CancelAfter(TimeSpan.FromSeconds(6));
        try
        {
            _encuadre = await BusquedaDirecciones.Instancia.ObtenerEncuadreAsync(
                contexto, await LeerClaveAsync(espera.Token), espera.Token);
            if (_encuadre is not { } encuadre || _cerrando || _ocupada || !string.IsNullOrWhiteSpace(Consulta.Text))
                return;
            string limites = JsonSerializer.Serialize(encuadre.Limites);
            string script = FormattableString.Invariant(
                $"window.ecoruta?.encuadrar({encuadre.Centro.Latitud:R}, {encuadre.Centro.Longitud:R}, {encuadre.Zoom}, {limites})");
            await Mapa.EvaluateJavaScriptAsync(script).WaitAsync(espera.Token);
        }
        catch (Exception ex) when (ex is OperationCanceledException or InvalidOperationException or IOException)
        {
            // El mapa ya dispone de un encuadre nacional.
        }
    }

    private void ActualizarBotones()
    {
        bool disponible = !_ocupada && !_cerrando && !_confirmandoSalida;
        Gps.IsEnabled = Consulta.IsEnabled = disponible;
        bool puedeElegir = (_lista || _puntoSinMapa is not null || _inicial is not null) && disponible;
        ConsultarZona.IsVisible = !PanelZona.IsVisible;
        ConsultarZona.IsEnabled = puedeElegir;
        ModoManual.IsVisible = Connectivity.Current.NetworkAccess == NetworkAccess.Internet && !PanelZona.IsVisible;
        ModoManual.IsEnabled = puedeElegir;
        Confirmar.IsEnabled = AplicarTerritorio.IsEnabled = puedeElegir;
    }

    private async Task<PuntoRecogida?> LeerPuntoAsync()
    {
        if (!_lista || SinMapa.IsVisible)
            return _puntoSinMapa ?? _inicial;

        string? mensaje = await Mapa.EvaluateJavaScriptAsync("window.ecoruta?.leer()")
            .WaitAsync(TimeSpan.FromSeconds(5), _vida.Token);
        return PuntoRecogida.LeerSeleccion(mensaje, _sesion);
    }

    private void PrepararPunto(PuntoRecogida punto)
    {
        _puntoPreparado = punto;
        MostrarCoordenadas(punto);
        _sugerencia = null;
        PanelZona.IsVisible = false;
    }

    private void MostrarCoordenadas(PuntoRecogida? punto)
    {
        Coordenadas.IsVisible = punto is not null;
        Coordenadas.Text = punto is null ? "" : FormattableString.Invariant(
            $"Punto seleccionado · {punto.Latitud:F6}, {punto.Longitud:F6}");
    }

    private async void ConsultarZona_Clicked(object? sender, EventArgs e) => await RevisarPuntoAsync(consultar: true);
    private async void ModoManual_Clicked(object? sender, EventArgs e) => await RevisarPuntoAsync(consultar: false);
    private async void Confirmar_Clicked(object? sender, EventArgs e) => await RevisarPuntoAsync(consultar: false, confirmar: true);
    private async void AplicarTerritorio_Clicked(object? sender, EventArgs e) =>
        await RevisarPuntoAsync(consultar: false, confirmar: true, aplicar: true);
    private void RevisarPunto_Clicked(object? sender, EventArgs e)
    {
        if (_ocupada || _cerrando || _confirmandoSalida)
            return;
        AvisarPuntoCambiado(_puntoPreparado);
        Estado.Text = "Ajusta el marcador o usa el GPS para elegir otro punto.";
        ActualizarBotones();
    }

    private async Task RevisarPuntoAsync(bool consultar, bool confirmar = false, bool aplicar = false)
    {
        if (_cerrando || _ocupada || _confirmandoSalida)
            return;
        _ocupada = true;
        DetenerBusqueda();
        OcultarResultados();
        ActualizarBotones();
        try
        {
            if (await LeerPuntoAsync() is not { } punto)
            {
                Estado.Text = "Elige primero un punto válido en el mapa.";
                return;
            }
            if (_cerrando || _confirmandoSalida)
                return;
            if (confirmar)
            {
                if (punto != _puntoPreparado)
                {
                    AvisarPuntoCambiado(punto);
                    return;
                }
                if (!aplicar || (_puedeCambiarTerritorio && _sugerencia is not null))
                    await CerrarAsync(punto, aplicar ? _sugerencia : null);
                return;
            }

            PrepararPunto(punto);
            if (!consultar || Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
            {
                await CerrarAsync(punto);
                return;
            }

            BuscandoZona.IsVisible = BuscandoZona.IsRunning = true;
            Estado.Text = "Consultando el territorio del punto…";
            var resultado = await BusquedaDirecciones.Instancia.SugerirTerritorioAsync(punto,
                await ServicioTerritorial.Instancia.CargarAsync(), await LeerClaveAsync(_vida.Token), _vida.Token);
            var vigente = await LeerPuntoAsync();
            if (_cerrando || _confirmandoSalida)
                return;
            if (vigente != punto)
            {
                AvisarPuntoCambiado(vigente);
                return;
            }
            MostrarTerritorio(resultado.Estado, resultado.Territorio);
        }
        catch (OperationCanceledException) when (_cerrando) { }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or TimeoutException)
        {
            if (!_cerrando)
                Estado.Text = "No se pudo consultar el punto. Intenta de nuevo o usa el punto sin consultar.";
        }
        finally
        {
            BuscandoZona.IsVisible = BuscandoZona.IsRunning = false;
            _ocupada = false;
            ActualizarBotones();
        }
    }

    private void MostrarTerritorio(EstadoBusqueda resultado, TerritorioGeocodificado? sugerencia)
    {
        bool coincide = _contexto is not null && sugerencia?.Coincide(_contexto) == true;
        bool cambio = sugerencia?.IndicaCambio(_contexto) == true;
        _sugerencia = _puedeCambiarTerritorio && sugerencia?.PermiteAplicar(_contexto) == true ? sugerencia : null;
        Estado.Text = "Revisa el punto antes de continuar.";
        TituloZona.Text = sugerencia is null ? "Territorio sin confirmar"
            : coincide ? "Coincide con tu selección" : cambio ? "Posible discrepancia territorial" : "Territorio sugerido";
        DetalleZona.Text = sugerencia is null
            ? resultado switch
            {
                EstadoBusqueda.Limite => "Se alcanzó el límite de consultas. Puedes conservar el punto y elegir el territorio manualmente.",
                EstadoBusqueda.SinResultados => "No encontramos una coincidencia clara. Puedes confirmar el territorio manualmente.",
                _ => "La consulta no está disponible. Puedes conservar el punto y elegir el territorio manualmente."
            }
            : $"{PresentacionTexto.NombreTerritorial(sugerencia.Nombre)}. " + (cambio && !_puedeCambiarTerritorio
                ? "El territorio está bloqueado en este formulario. Revisa el punto antes de continuar."
                : "Es una sugerencia geográfica. Puedes mantener tu selección o volver a ajustar el punto.");
        AplicarTerritorio.IsVisible = _sugerencia is not null;
        Confirmar.Text = _contexto is null ? "Usar solo el punto" : "Usar punto y mantener mi selección";
        PanelZona.IsVisible = true;
    }

    private void AvisarPuntoCambiado(PuntoRecogida? punto)
    {
        _puntoPreparado = punto;
        MostrarCoordenadas(punto);
        _sugerencia = null;
        PanelZona.IsVisible = false;
        Estado.Text = "El marcador cambió. Confirma el nuevo punto cuando esté listo.";
    }
    private async Task<bool> ColocarPuntoAsync(PuntoRecogida punto)
    {
        string operacion = Guid.NewGuid().ToString("N");
        long vence = DateTimeOffset.UtcNow.AddSeconds(4).ToUnixTimeMilliseconds();
        string script = string.Create(CultureInfo.InvariantCulture,
            $"window.ecoruta?.colocar('{operacion}', {punto.Latitud:R}, {punto.Longitud:R}, {vence})");
        try
        {
            var colocada = await Mapa.EvaluateJavaScriptAsync(script).WaitAsync(TimeSpan.FromSeconds(5), _vida.Token);
            if (PuntoRecogida.LeerSeleccion(colocada, _sesion) == punto)
                return true;
        }
        catch (Exception ex) when (ex is TimeoutException or InvalidOperationException or ArgumentException) { }

        try
        {
            await Mapa.EvaluateJavaScriptAsync($"window.ecoruta?.restaurar('{operacion}')")
                .WaitAsync(TimeSpan.FromSeconds(2), _vida.Token);
        }
        catch (Exception ex) when (ex is TimeoutException or InvalidOperationException or ArgumentException) { }
        return false;
    }

    private async Task AbrirEnNavegadorAsync(string url)
    {
        try { await Launcher.Default.OpenAsync(new Uri(url)); }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            Estado.Text = "No se pudo abrir el navegador. Puedes seguir usando el selector.";
        }
    }

    private async void Volver_Clicked(object? sender, EventArgs e) => await ConfirmarSalidaAsync();

    protected override bool OnBackButtonPressed()
    {
        _ = ConfirmarSalidaAsync();
        return true;
    }

    private async Task ConfirmarSalidaAsync()
    {
        if (_cerrando || _confirmandoSalida)
            return;
        _confirmandoSalida = true;
        ActualizarBotones();
        try
        {
            var punto = _puntoPreparado;
            try { punto = await LeerPuntoAsync(); }
            catch (Exception ex) when (ex is InvalidOperationException or TimeoutException or IOException) { }
            if (punto != _inicial && !await DisplayAlertAsync("Punto sin confirmar",
                "Si sales, conservarás la ubicación anterior del formulario.", "Descartar punto", "Seguir en el mapa"))
                return;

            await CerrarAsync(null);
        }
        catch (InvalidOperationException)
        {
            Estado.Text = "No se pudo cerrar el selector. Inténtalo de nuevo.";
        }
        finally
        {
            _confirmandoSalida = false;
            ActualizarBotones();
        }
    }

    private async Task CerrarAsync(PuntoRecogida? punto, TerritorioGeocodificado? sugerencia = null)
    {
        if (_cerrando || Navigation.ModalStack.LastOrDefault() != this)
            return;
        _cerrando = true;
        try { await Navigation.PopModalAsync(); }
        catch
        {
            _cerrando = false;
            throw;
        }
        DetenerBusqueda();
        _vida.Cancel();
        if (punto is not null)
            _alConfirmar(punto, sugerencia);
    }
}
