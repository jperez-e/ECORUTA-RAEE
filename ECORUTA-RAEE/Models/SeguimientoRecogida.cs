namespace ECORUTA_RAEE.Models;

internal class IntentoRecogida
{
    public int JornadaId { get; set; }
    public int SolicitudId { get; set; }
    public string? Tipo { get; set; }
    public string EstadoJornada { get; set; } = "";
    public DateTime FechaProgramada { get; set; }
    public long? InicioUtc { get; set; }
    public long? FinUtc { get; set; }
    public string? Recolector { get; set; }
    public long? FechaUtc { get; set; }
    public string? Motivo { get; set; }
    public string? Observaciones { get; set; }
    public string? Respuesta { get; set; }
    public long? FechaRespuestaUtc { get; set; }
    public string? DescripcionCiudadana { get; set; }
    public string? Resolucion { get; set; }
    public long? FechaResolucionUtc { get; set; }
    public string? Justificacion { get; set; }
}

internal sealed class CasoRecogida : IntentoRecogida
{
    public string Codigo { get; set; } = "";
    public string TipoCaso { get; set; } = "";
    public string Zona { get; set; } = "";
    public string? Gestor { get; set; }
    public bool PuedeReprogramar => Resolucion is null && EstadoJornada == JornadaRecoleccion.Finalizada
        && TipoCaso != "Recogida sin propietario";
}
