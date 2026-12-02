using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.Services;
using ECORUTA_RAEE.Views;

namespace ECORUTA_RAEE.ViewModels;

internal partial class JornadasViewModel : ObservableObject
{
    private static readonly FiltroJornadas Todos = new("Todos los grupos");
    private IReadOnlyList<AvanceZona> _grupos = [];
    internal IReadOnlyDictionary<int, ResumenJornadaCampo> Resumenes { get; private set; } = new Dictionary<int, ResumenJornadaCampo>();
    [ObservableProperty] private string errorCarga = "";

    [ObservableProperty] private IReadOnlyList<FiltroJornadas> filtrosTerritoriales = [Todos];
    [ObservableProperty] private FiltroJornadas? filtroTerritorial = Todos;

    [ObservableProperty]
    private IReadOnlyList<AvanceZona> zonas = Array.Empty<AvanceZona>();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeInteractuar))]
    private bool ocupado;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayAvisoUmbrales))]
    private string avisoUmbrales = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(JornadasProgramadas), nameof(JornadasCanceladas))]
    private IReadOnlyList<JornadaRecoleccion> jornadas = Array.Empty<JornadaRecoleccion>();

    [ObservableProperty] private string criteriosVigentes = string.Empty;

    [ObservableProperty]
    private string cantidadTexto = string.Empty;

    [ObservableProperty]
    private string pesoTexto = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayErrorUmbrales))]
    private string errorUmbrales = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HaySolicitudesSinZona), nameof(SolicitudesSinZonaVisibles))]
    private int sinZonaEspecifica;

    public bool HaySolicitudesSinZona => SinZonaEspecifica > 0;
    public string SolicitudesSinZonaVisibles => PresentacionTexto.Cantidad(SinZonaEspecifica,
        "solicitud histórica requiere confirmar su territorio", "solicitudes históricas requieren confirmar su territorio");
    [ObservableProperty] private int ubicacionesPendientes;
    public bool HayAvisoUmbrales => AvisoUmbrales.Length > 0;
    public bool HayErrorUmbrales => ErrorUmbrales.Length > 0;
    public bool PuedeInteractuar => !Ocupado;
    public int ZonasListas => _grupos.Count(z => z.Lista);
    public int ZonasProximas => _grupos.Count(z => z.Proxima);
    public int JornadasProgramadas => Jornadas.Count(j => j.Estado == JornadaRecoleccion.Programada);
    public int JornadasCanceladas => Jornadas.Count(j => j.Estado == JornadaRecoleccion.Cancelada);
    internal IReadOnlyList<FiltroRecolectorJornada> FiltrosRecolectores =>
        [new("Todos los recolectores"), new("Pendientes de asignación", SoloPendientes: true),
            .. Resumenes.Values.Where(j => j.RecolectorId.HasValue).DistinctBy(j => j.RecolectorId)
                .OrderBy(j => j.Recolector).ThenBy(j => j.RecolectorId).Select(j => new FiltroRecolectorJornada(j.Recolector!, j.RecolectorId))];

    public Task CargarPantallaAsync() => EjecutarAsync(CargarAsync);

    private async Task CargarAsync()
    {
        var panel = await JornadaService.Instancia.ObtenerPanelAsync();
        CriteriosVigentes = $"{PresentacionTexto.Cantidad(panel.Umbrales.Cantidad, "solicitud elegible", "solicitudes elegibles")} o {panel.Umbrales.Peso:0.##} kg elegibles.";
        CantidadTexto = panel.Umbrales.Cantidad.ToString(CultureInfo.InvariantCulture);
        PesoTexto = panel.Umbrales.Peso.ToString(CultureInfo.InvariantCulture);
        _grupos = panel.Zonas.Select(z => new AvanceZona(z)).OrderByDescending(z => z.Lista)
            .ThenByDescending(z => z.Proxima).ToList();
        OnPropertyChanged(nameof(ZonasListas));
        OnPropertyChanged(nameof(ZonasProximas));
        var vigente = FiltroTerritorial;
        var catalogo = ServicioTerritorial.Instancia.CatalogoCargado!;
        FiltrosTerritoriales = [Todos, new("Zonas históricas", SoloHistoricas: true),
            .. catalogo.ObtenerProvincias().Select(p => new FiltroJornadas(p.NombreVisible, p.Id))];
        FiltroTerritorial = FiltrosTerritoriales.FirstOrDefault(f => f == vigente) ?? Todos;
        AplicarFiltro();
        Resumenes = panel.Resumenes;
        Jornadas = panel.Jornadas;
        SinZonaEspecifica = panel.SinZonaEspecifica;
        UbicacionesPendientes = panel.UbicacionesPendientes;
        ErrorUmbrales = string.Empty;
    }

    [RelayCommand]
    private Task GuardarUmbrales() => EjecutarAsync(async () =>
    {
        AvisoUmbrales = string.Empty;
        string pesoNormalizado = (PesoTexto ?? string.Empty).Trim().Replace(',', '.');
        if (!int.TryParse(CantidadTexto, NumberStyles.Integer, CultureInfo.InvariantCulture, out int cantidad)
            || cantidad <= 0
            || !double.TryParse(pesoNormalizado, NumberStyles.Float, CultureInfo.InvariantCulture, out double peso)
            || !double.IsFinite(peso) || peso <= 0)
        {
            ErrorUmbrales = "Introduce una cantidad entera y un peso, ambos mayores que cero.";
            return;
        }

        await JornadaService.Instancia.GuardarUmbralesAsync(new UmbralesJornada(cantidad, peso));
        await CargarAsync();
        AvisoUmbrales = "Umbrales guardados.";
    });

    partial void OnCantidadTextoChanged(string value) => LimpiarAvisos();
    partial void OnPesoTextoChanged(string value) => LimpiarAvisos();
    partial void OnFiltroTerritorialChanged(FiltroJornadas? value) => AplicarFiltro();

    private void AplicarFiltro() => Zonas = FiltroTerritorial switch
    {
        { SoloHistoricas: true } => _grupos.Where(z => z.Datos.MunicipioId is null).ToArray(),
        { ProvinciaId: { } id } => _grupos.Where(z => z.Datos.ProvinciaId == id).ToArray(),
        _ => _grupos
    };

    private void LimpiarAvisos()
    {
        ErrorUmbrales = string.Empty;
        AvisoUmbrales = string.Empty;
    }

    private async Task EjecutarAsync(Func<Task> operacion)
    {
        if (Ocupado)
            return;

        Ocupado = true;
        try
        {
            ErrorCarga = "";
            if (!await OperacionBaseDatos.EjecutarAsync(operacion))
                ErrorCarga = "No se pudieron actualizar las jornadas. Reintenta para obtener datos recientes.";
        }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private Task Previsualizar(ZonaDisponible zona) =>
        Shell.Current.GoToAsync(nameof(JornadaDetallePage), new ShellNavigationQueryParameters
        {
            [zona.MunicipioId is null ? "Zona" : "MunicipioId"] = zona.MunicipioId ?? zona.Zona
        });

    [RelayCommand]
    private Task Abrir(JornadaRecoleccion jornada) =>
        Shell.Current.GoToAsync(nameof(JornadaDetallePage), new ShellNavigationQueryParameters
        {
            ["JornadaId"] = jornada.Id
        });
}

internal sealed record FiltroJornadas(string Nombre, string? ProvinciaId = null, bool SoloHistoricas = false);
internal sealed record FiltroRecolectorJornada(string Nombre, int? Id = null, bool SoloPendientes = false);

internal sealed record AvanceZona(ZonaDisponible Datos)
{
    public double AvanceCantidad => Proporcion(Datos.Cantidad, Datos.Umbrales.Cantidad);
    public double AvancePeso => Proporcion(Datos.Peso, Datos.Umbrales.Peso);
    public bool Lista => Datos.AlcanzaUmbral;
    public bool Proxima => ZonaAmbiental.Clasificar(Datos, Math.Max(AvanceCantidad, AvancePeso)) == NivelAlertaZona.Proxima;
    public bool MostrarFaltantes => !Lista;
    public string Faltantes => $"Por cantidad: {Datos.FaltanSolicitudes} para el mínimo. Por peso: {Datos.FaltanKilogramos:0.##} kg para el mínimo.";
    public string Estado => Lista ? "Lista para generar" : Proxima ? "Próxima al umbral" : "Por debajo del umbral";
    public string Cantidad => $"{Datos.Cantidad} de {PresentacionTexto.Cantidad(Datos.Umbrales.Cantidad, "solicitud", "solicitudes")}";
    public string Peso => $"{Datos.Peso:0.##} de {Datos.Umbrales.Peso:0.##} kg";
    public string Accion => Lista ? "Programar jornada" : "Ver solicitudes";

    private static double Proporcion(double valor, double umbral) =>
        umbral > 0 ? Math.Clamp(valor / umbral, 0, 1) : 0;
}
