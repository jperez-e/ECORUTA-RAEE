
using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.Services;

namespace ECORUTA_RAEE.ViewModels;

public partial class SolicitudesViewModel : ListadoPaginadoViewModel<SolicitudGestion>
{
    [ObservableProperty] private int filtroSeleccionado;
    private bool _abriendoFiltro;

    public IReadOnlyList<string> Filtros { get; } =
    [
        "Todas las solicitudes", "Disponibles para jornada", "Incluidas en jornada activa",
        "Ubicación por completar", "Otra zona", "Programadas sin teléfono"
    ];

    protected override bool HayFiltros => FiltroSeleccionado > 0;

    internal void AbrirFiltro(FiltroGestion filtro)
    {
        _abriendoFiltro = true;
        TextoBusqueda = "";
        FiltroSeleccionado = (int)filtro;
        _abriendoFiltro = false;
        CambiarCriterios();
    }

    partial void OnFiltroSeleccionadoChanged(int value)
    {
        if (!_abriendoFiltro)
            CambiarCriterios();
    }

    protected override void AlCambiarBusqueda()
    {
        if (!_abriendoFiltro)
            base.AlCambiarBusqueda();
    }

    public Task CargarSolicitudesAsync() => RecargarAsync();

    private protected override Task<PaginaSolicitudes<SolicitudGestion>> BuscarAsync(
        int pagina, string texto, CancellationToken cancelar) =>
        SolicitudService.Instancia.ObtenerPaginaGestionAsync(pagina, texto,
            (FiltroGestion)Math.Max(0, FiltroSeleccionado), cancelar);

    protected override bool Equivalentes(IReadOnlyList<SolicitudGestion> anterior, IReadOnlyList<SolicitudGestion> nueva) =>
        anterior.Select(ValoresVisibles).SequenceEqual(nueva.Select(ValoresVisibles));

    private static object ValoresVisibles(SolicitudGestion s) =>
        (s.Id, s.CodigoSolicitud, s.ZonaVisible, s.DireccionReferencia, s.EstadoGestion, s.Unidades,
            s.PesoTotalEstimado, s.TieneTelefono, s.FechaProgramada);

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
    private async Task Editar(SolicitudRecoleccion solicitud)
    {
        if (solicitud == null)
            return;

        var parametros = new Dictionary<string, object>
        {
            ["SolicitudId"] = solicitud.Id,
            ["VolverAListadoGestion"] = true
        };

        await Shell.Current.GoToAsync(
            nameof(ECORUTA_RAEE.Views.SolicitudFormPage),
            parametros);
    }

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
            ? $"¿Deseas eliminar la solicitud {solicitud.CodigoSolicitud}?\n\n" +
              $"También se eliminarán sus {cantidadResiduos} residuos electrónicos asociados.\n\n" +
              "Esta acción no se puede deshacer."
            : $"¿Deseas eliminar la solicitud {solicitud.CodigoSolicitud}?\n\n" +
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
    private async Task VerResiduos(SolicitudRecoleccion solicitud)
    {
        if (solicitud == null)
            return;

        var parametros = new Dictionary<string, object>
        {
            ["SolicitudId"] = solicitud.Id
        };

        await Shell.Current.GoToAsync(
            nameof(ECORUTA_RAEE.Views.ResiduosSolicitudPage),
            parametros);
    }
}
