namespace ECORUTA_RAEE.Models;

internal sealed class RecolectorDisponible
{
    public int Id { get; set; }
    public string Nombre { get; set; } = "";
    public int Jornadas { get; set; }
    public string Etiqueta => $"{Nombre} · {PresentacionTexto.Cantidad(Jornadas, "jornada", "jornadas")}";
}

internal sealed class HistorialRecolector
{
    public int Revision { get; set; }
    public int RecolectorId { get; set; }
    public string Recolector { get; set; } = "";
    public string? Anterior { get; set; }
    public string Gestor { get; set; } = "";
    public long FechaUtc { get; set; }
    public string? Motivo { get; set; }
}

internal sealed class JornadaAsignada
{
    public int Id { get; set; }
    public string Zona { get; set; } = "";
    public DateTime FechaProgramada { get; set; }
}

internal sealed class RecolectorConJornadasException(IReadOnlyList<JornadaAsignada> jornadas) : InvalidOperationException
{
    internal IReadOnlyList<JornadaAsignada> Jornadas { get; } = jornadas;
}

internal sealed record ResumenProgramacion(long Unidades, double Peso, UmbralesJornada Umbrales);
