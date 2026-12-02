using ECORUTA_RAEE.Models;
using static ECORUTA_RAEE.Views.DisenoVisual;
using static ECORUTA_RAEE.Views.TarjetasDemo;

namespace ECORUTA_RAEE.Views;

internal static class JornadasVisuales
{
    internal static Border Ficha(ResumenJornadaCampo jornada, bool cancelada, Func<Task>? abrir = null, bool mostrarResponsable = false)
    {
        var territorio = new FilaInformacionVisual { Titulo = jornada.ZonaVisible, Descripcion = jornada.TipoAgrupacion, Icono = "camion" };
        var cuerpo = new VerticalStackLayout
        {
            Spacing = Espacio,
            Children =
            {
                Fila(new BloqueFechaVisual { Fecha = jornada.Fecha }, territorio),
                new EtiquetaEstadoVisual { Estado = cancelada ? EstadoOperativoVisual.Cancelada : EstadoOperativoVisual.Programada },
                Resumen(jornada.Paradas, jornada.Unidades, jornada.Peso),
                Orden(jornada.Orden, jornada.Metodo, cancelada)
            }
        };
        if (mostrarResponsable)
            cuerpo.Add(new FilaInformacionVisual { Titulo = jornada.Recolector ??
                (cancelada ? "Sin responsable registrado" : "Pendiente de asignación"),
                Descripcion = "Recolector responsable", Icono = "persona" });
        if (abrir is not null)
            cuerpo.Add(Boton(cancelada ? "Ver historial" : "Ver jornada", abrir));
        return Tarjeta(cuerpo);
    }

    internal static View Resumen(int paradas, long unidades, double peso, string etiqueta = "Paradas") => Distribuir(3,
        MensajeVisual.Crear(paradas.ToString("N0"), etiqueta, "punto", TonoVisual.Neutro, compacto: true),
        MensajeVisual.Crear(unidades.ToString("N0"), "Unidades físicas", "equipo", TonoVisual.Neutro, compacto: true),
        MensajeVisual.Crear($"{peso:0.##} kg", "Peso estimado", "peso", TonoVisual.Neutro, compacto: true));

    internal static View Orden(EstadoOrdenCampo orden, MetodoRuta? metodo = null, bool historico = false) =>
        (orden, metodo, historico) switch
        {
            (EstadoOrdenCampo.Vigente, MetodoRuta.Antiguedad, _) =>
                MensajeVisual.Crear(historico ? "Orden histórico por antigüedad" : "Orden alternativo por antigüedad", "",
                    "reloj", TonoVisual.Azul, compacto: true),
            (EstadoOrdenCampo.Vigente, _, true) =>
                MensajeVisual.Crear("Orden histórico disponible", "", "ruta", TonoVisual.Azul, compacto: true),
            (EstadoOrdenCampo.Vigente, _, _) => new EtiquetaEstadoVisual { Estado = EstadoOperativoVisual.RutaDisponible },
            (EstadoOrdenCampo.Desactualizado, _, _) => new EtiquetaEstadoVisual { Estado = EstadoOperativoVisual.RutaDesactualizada },
            _ => MensajeVisual.Crear(historico ? "Sin orden histórico guardado" : "Orden pendiente de generación", "",
                "ruta", TonoVisual.Neutro, compacto: true)
        };

    internal static string DetalleParada(SolicitudRecoleccion solicitud, long unidades, string? nota = null) =>
        string.Join("\n", new[] { solicitud.LugarRecogida, solicitud.DireccionReferencia,
            $"{ParadaCampo.UnidadesVisibles(unidades)} · {solicitud.PesoTotalEstimado:0.##} kg estimados", nota }
            .Where(s => !string.IsNullOrWhiteSpace(s)));
}
