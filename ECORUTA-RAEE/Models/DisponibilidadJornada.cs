namespace ECORUTA_RAEE.Models;

internal sealed record UmbralesJornada(int Cantidad, double Peso);

internal sealed class TotalesSolicitudesZona
{
    public string Zona { get; set; } = string.Empty;
    public string? MunicipioId { get; set; }
    public int Cantidad { get; set; }
    public double Peso { get; set; }
}

internal sealed record ZonaDisponible(
    string Zona, int Cantidad, double Peso, UmbralesJornada Umbrales,
    string? MunicipioId = null, string? ProvinciaId = null)
{
    public string TipoAgrupacion => MunicipioId is null ? "Zona histórica" : "Jornada municipal";
    public string ZonaVisible => MunicipioId is null ? Zona : PresentacionTexto.NombreTerritorial(Zona);
    public string CantidadVisible => PresentacionTexto.Cantidad(Cantidad, "solicitud para programar", "solicitudes para programar");
    public int FaltanSolicitudes => Math.Max(0, Umbrales.Cantidad - Cantidad);
    public double FaltanKilogramos => Math.Max(0, Umbrales.Peso - Peso);
    public bool AlcanzaUmbral => FaltanSolicitudes == 0 || FaltanKilogramos == 0;
    public string EstadoUmbral => AlcanzaUmbral
        ? "Alcanza el umbral"
        : $"{(FaltanSolicitudes == 1 ? "Falta" : "Faltan")} {PresentacionTexto.Cantidad(FaltanSolicitudes, "solicitud", "solicitudes")} o {FaltanKilogramos:0.##} kg";
}

internal sealed record PanelJornadas(
    UmbralesJornada Umbrales,
    IReadOnlyList<ZonaDisponible> Zonas,
    IReadOnlyList<JornadaRecoleccion> Jornadas,
    int SinZonaEspecifica, int UbicacionesPendientes)
{
    internal IReadOnlyDictionary<int, ResumenJornadaCampo> Resumenes { get; init; } = new Dictionary<int, ResumenJornadaCampo>();
}

internal sealed record VistaPreviaJornada(
    ZonaDisponible Disponibilidad,
    IReadOnlyList<SolicitudRecoleccion> Solicitudes)
{
    internal IReadOnlyDictionary<int, long> Unidades { get; init; } = new Dictionary<int, long>();
}
