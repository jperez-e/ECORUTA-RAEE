
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.Services;

namespace ECORUTA_RAEE.ViewModels;

public partial class SolicitudesViewModel : ListadoPaginadoViewModel<SolicitudGestion>
{
    [ObservableProperty, NotifyPropertyChangedFor(nameof(FiltroActivo), nameof(TieneFiltroActivo))]
    private int filtroSeleccionado;

    public IReadOnlyList<string> Filtros { get; } =
    [
        "Todas las solicitudes", "Disponibles para jornada", "Recogidas programadas",
        "Ubicación por completar", "Otra zona", "Programadas sin teléfono",
        "Recogidas por confirmar", "En revisión o con incidencia", "Pendientes de reprogramación", "Completadas",
        "Cerradas sin recogida confirmada"
    ];

    protected override bool HayFiltros => FiltroSeleccionado > 0;
    public bool TieneFiltroActivo => FiltroSeleccionado > 0 && FiltroSeleccionado < Filtros.Count;
    public string FiltroActivo => TieneFiltroActivo ? Filtros[FiltroSeleccionado] : "";

    internal void AbrirFiltro(FiltroGestion filtro) => RestablecerCriterios(() => FiltroSeleccionado = (int)filtro);

    partial void OnFiltroSeleccionadoChanged(int value)
    {
        if (!RestableciendoFiltros)
            CambiarCriterios();
    }

    protected override void RestablecerCriteriosExtra() => FiltroSeleccionado = 0;

    public Task CargarSolicitudesAsync() => RecargarAsync();

    private protected override Task<PaginaSolicitudes<SolicitudGestion>> BuscarAsync(
        int pagina, string texto, CancellationToken cancelar) =>
        SolicitudService.Instancia.ObtenerPaginaGestionAsync(pagina, texto,
            (FiltroGestion)Math.Max(0, FiltroSeleccionado), cancelar, Territorio.Ambito);

    protected override bool Equivalentes(IReadOnlyList<SolicitudGestion> anterior, IReadOnlyList<SolicitudGestion> nueva) =>
        anterior.Select(ValoresVisibles).SequenceEqual(nueva.Select(ValoresVisibles));

    private static object ValoresVisibles(SolicitudGestion s) =>
        (s.Id, s.CodigoSolicitud, s.ZonaVisible, s.DireccionReferencia, s.EstadoGestion, s.Unidades,
            s.PesoTotalEstimado, s.TieneTelefono, s.FechaProgramada, s.RegistrosEquipos, s.AvisoTerritorio,
            s.UbicacionPendiente, s.ProtegidaPorHistorial);

    // CREATE: navegar al formulario vacío.
    [RelayCommand]
    private async Task NuevaSolicitud()
    {
        await Shell.Current.GoToAsync(
            nameof(ECORUTA_RAEE.Views.SolicitudFormPage),
            new ShellNavigationQueryParameters { ["VolverAListadoGestion"] = true });
    }

    // UPDATE: abrir el formulario con los datos seleccionados.
    [RelayCommand]
    private Task Editar(SolicitudRecoleccion solicitud) => OperacionBaseDatos.EjecutarAsync(async () =>
    {
        if (solicitud is null || !await VerificarParaNavegarAsync(solicitud.Id))
            return;

        var parametros = new Dictionary<string, object>
        {
            ["SolicitudId"] = solicitud.Id,
            ["VolverAListadoGestion"] = true
        };

        await Shell.Current.GoToAsync(
            nameof(ECORUTA_RAEE.Views.SolicitudFormPage),
            parametros);
    });

    // DELETE: eliminar directamente desde la lista, con advertencia
    // de eliminación en cascada cuando existan residuos asociados.
    [RelayCommand]
    private Task Eliminar(SolicitudRecoleccion solicitud) => OperacionBaseDatos.EjecutarAsync(async () =>
    {
        if (solicitud == null)
            return;

        var existente = await SolicitudService.Instancia.ObtenerPorIdAsync(solicitud.Id);

        if (existente == null)
        {
            await Shell.Current.DisplayAlertAsync(
                "Solicitud no disponible",
                "La solicitud ya no existe.",
                "Aceptar");

            await CargarSolicitudesAsync();
            return;
        }

        int cantidadResiduos = await ResiduoElectronicoService.Instancia
            .ContarPorSolicitudIdAsync(solicitud.Id);

        string mensaje = cantidadResiduos > 0
            ? $"¿Deseas eliminar la solicitud {existente.CodigoSolicitud}?\n\n" +
              $"También se eliminarán sus {cantidadResiduos} residuos electrónicos asociados.\n\n" +
              "Esta acción no se puede deshacer."
            : $"¿Deseas eliminar la solicitud {existente.CodigoSolicitud}?\n\n" +
              "Esta acción no se puede deshacer.";

        if (await JornadaService.Instancia.TieneJornadasAsync(solicitud.Id))
            mensaje += "\n\nTambién se quitará de sus jornadas. Si era la última solicitud de una jornada activa, esa jornada se cancelará.";

        bool confirmar = await Shell.Current.DisplayAlertAsync(
            "Eliminar solicitud",
            mensaje,
            "Sí, eliminar",
            "Cancelar");

        if (!confirmar)
            return;

        // El servicio ya se encarga de eliminar los residuos asociados.
        bool eliminado = await SolicitudService.Instancia.EliminarAsync(solicitud.Id);

        if (!eliminado)
        {
            await CargarSolicitudesAsync();
            await Shell.Current.DisplayAlertAsync(
                "Solicitud no disponible",
                "La solicitud ya no existe.",
                "Aceptar");

            return;
        }

        await CargarSolicitudesAsync();

        await Shell.Current.DisplayAlertAsync(
            "Solicitud eliminada",
            "La solicitud y sus residuos asociados se eliminaron correctamente.",
            "Aceptar");
    });

    // Consultar los residuos asociados a una solicitud.
    [RelayCommand]
    private Task VerResiduos(SolicitudRecoleccion solicitud) => OperacionBaseDatos.EjecutarAsync(async () =>
    {
        if (solicitud is null || !await VerificarParaNavegarAsync(solicitud.Id))
            return;

        var parametros = new Dictionary<string, object>
        {
            ["SolicitudId"] = solicitud.Id
        };

        await Shell.Current.GoToAsync(
            nameof(ECORUTA_RAEE.Views.ResiduosSolicitudPage),
            parametros);
    });

    private async Task<bool> VerificarParaNavegarAsync(int id)
    {
        if (await SolicitudService.Instancia.ObtenerPorIdAsync(id) is not null)
            return true;
        await Shell.Current.DisplayAlertAsync("Solicitud no disponible", "La solicitud ya no existe.", "Aceptar");
        await CargarSolicitudesAsync();
        return false;
    }
}
