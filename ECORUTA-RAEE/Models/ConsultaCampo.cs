namespace ECORUTA_RAEE.Models;

internal enum EstadoOrdenCampo { Pendiente, Vigente, Desactualizado }

internal sealed record PortadaRecolector(int Jornadas, int Paradas, ResumenJornadaCampo? Proxima, long Unidades = 0, double Peso = 0);

internal sealed record ResumenJornadaCampo(int Id, string Zona, DateTime Fecha, int Paradas,
    long Unidades, double Peso, EstadoOrdenCampo Orden, int UbicacionesIncompletas, int SinTelefono,
    string? MunicipioId = null, MetodoRuta? Metodo = null, int? RecolectorId = null, string? Recolector = null)
{
    internal string TipoAgrupacion => MunicipioId is null ? "Zona histórica" : "Jornada municipal";
    internal string ZonaVisible => MunicipioId is null ? Zona : PresentacionTexto.NombreTerritorial(Zona);
    internal string ParadasVisibles => PresentacionTexto.Cantidad(Paradas, "parada", "paradas");
    internal string EstadoOrden => Orden switch
    {
        EstadoOrdenCampo.Vigente when Metodo == MetodoRuta.Antiguedad => "Orden por antigüedad",
        EstadoOrdenCampo.Vigente => "Orden de paradas disponible",
        EstadoOrdenCampo.Desactualizado => "Orden desactualizado",
        _ => "Orden de paradas pendiente"
    };
}

internal sealed record ParadaCampo(SolicitudRecoleccion Solicitud, long Unidades)
{
    internal static string UnidadesVisibles(long cantidad) =>
        PresentacionTexto.Cantidad(cantidad, "unidad", "unidades");
}

internal sealed record ConsultaCampo(ResumenJornadaCampo Resumen, bool OrdenVigente,
    IReadOnlyList<ParadaCampo> Paradas, IReadOnlyList<ResiduoElectronico> Equipos)
{
    internal int Indice(int solicitudId)
    {
        for (int i = 0; i < Paradas.Count; i++)
            if (Paradas[i].Solicitud.Id == solicitudId)
                return i;
        return -1;
    }

    internal int? Adyacente(int solicitudId, int desplazamiento)
    {
        int indice = Indice(solicitudId);
        int destino = indice + desplazamiento;
        return indice >= 0 && destino >= 0 && destino < Paradas.Count
            ? Paradas[destino].Solicitud.Id : null;
    }
}
