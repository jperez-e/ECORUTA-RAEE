namespace ECORUTA_RAEE.Models;

internal sealed class ResultadoParada
{
    public int SolicitudId { get; set; }
    public string Tipo { get; set; } = "";
    public string? Motivo { get; set; }
    public string? Observaciones { get; set; }
    public long FechaUtc { get; set; }
    public int RecolectorId { get; set; }
    public bool Recogida => Tipo == "Recogida";
    public string Estado => Recogida ? "Recogida pendiente de confirmación" : "Incidencia";
    public DateTime FechaLocal => new DateTime(FechaUtc, DateTimeKind.Utc).ToLocalTime();
}

internal sealed class ProgresoJornada
{
    public long? InicioUtc { get; set; }
    public long? FinUtc { get; set; }
    public int Recogidas { get; set; }
    public int Incidencias { get; set; }
    public int Atendidas => Recogidas + Incidencias;
    public DateTime? InicioLocal => InicioUtc is long ticks ? new DateTime(ticks, DateTimeKind.Utc).ToLocalTime() : null;
    public DateTime? FinLocal => FinUtc is long ticks ? new DateTime(ticks, DateTimeKind.Utc).ToLocalTime() : null;
}
