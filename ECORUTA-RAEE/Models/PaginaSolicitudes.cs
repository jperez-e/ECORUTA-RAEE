namespace ECORUTA_RAEE.Models;

internal sealed record PaginaSolicitudes<T>(IReadOnlyList<T> Registros, int Total, int Numero, int Tamano)
{
    internal const int TamanoPredeterminado = 20;
    internal int TotalPaginas => CalcularTotalPaginas(Total, Tamano);
    internal bool HayAnterior => Numero > 1;
    internal bool HaySiguiente => Numero < TotalPaginas;
    internal long Desplazamiento => (long)(Numero - 1) * Tamano;

    internal static PaginaSolicitudes<T> Preparar(int total, int solicitada, int tamano = TamanoPredeterminado) =>
        new([], total, Math.Clamp(solicitada, 1, Math.Max(1, CalcularTotalPaginas(total, tamano))), tamano);

    private static int CalcularTotalPaginas(int total, int tamano) => total == 0 ? 0 : (total - 1) / tamano + 1;
}

internal sealed record PortadaSolicitudesCiudadanas(int Total, double Peso, int Pendientes, int Programadas,
    int PorCompletar, IReadOnlyList<ResumenSolicitudCiudadana> Recientes,
    IReadOnlyList<ResumenSolicitudCiudadana> RequierenAtencion, ResumenSolicitudCiudadana? Proxima)
{
    internal int Recogidas { get; init; }
    internal int Incidencias { get; init; }
    internal int EnRecoleccion { get; init; }
    internal int EnRevision { get; init; }
    internal int Completadas { get; init; }
    internal IReadOnlyList<ResumenSolicitudCiudadana> PorConfirmar { get; init; } = [];
}
