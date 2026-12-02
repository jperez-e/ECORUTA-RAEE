using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.Services;
using ECORUTA_RAEE.Views;

namespace ECORUTA_RAEE;

public partial class AppShell : Shell
{
    internal const string TituloEstadisticas = "Estadísticas";
    private static bool _rutasRegistradas;
    private readonly IdentidadUsuario _identidad;
    private bool _confirmando;

    internal AppShell(IdentidadUsuario identidad)
    {
        _identidad = identidad;
        InitializeComponent();
        NombreUsuario.Text = identidad.Nombre;
        RolUsuarioLabel.Text = identidad.Rol.ToString();
        if (!_rutasRegistradas)
        {
            Routing.RegisterRoute(nameof(SolicitudFormPage), typeof(SolicitudFormPage));
            Routing.RegisterRoute(nameof(ResiduoFormPage), typeof(ResiduoFormPage));
            Routing.RegisterRoute(nameof(ResiduosSolicitudPage), typeof(ResiduosSolicitudPage));
            Routing.RegisterRoute(nameof(JornadaDetallePage), typeof(JornadaDetallePage));
            _rutasRegistradas = true;
        }

        var principal = new FlyoutItem
        {
            Route = "principal",
            FlyoutDisplayOptions = FlyoutDisplayOptions.AsMultipleItems
        };
        principal.Items.Add(CrearPestana("Inicio", "inicio", "inicio", () => new PortadaDemoPage(identidad.Rol)));
        switch (identidad.Rol)
        {
            case RolUsuario.Ciudadano:
                principal.Items.Add(CrearPestana("Solicitudes", "mis-solicitudes", "panel", () => new SolicitudesCiudadanasPage(),
                    iconoBarra: "nav_solicitudes.png"));
                break;
            case RolUsuario.Gestor:
                principal.Items.Add(CrearPestana("Solicitudes", "solicitudes", "panel", () => new SolicitudesPage(),
                    iconoBarra: "nav_solicitudes.png"));
                principal.Items.Add(CrearPestana("Jornadas", "jornadas", "calendario", () => new JornadasPage(),
                    iconoBarra: "nav_jornadas.png"));
                principal.Items.Add(CrearPestana(TituloEstadisticas, "estadisticas", "estadisticas", () => new EstadisticasPage()));
                break;
            case RolUsuario.Recolector:
                principal.Items.Add(CrearPestana("Jornadas", "jornadas-campo", "camion", () => new JornadasCampoPage(),
                    iconoBarra: "nav_jornadas.png"));
                break;
        }
        principal.Items.Add(CrearPestana("Perfil", "cuenta", "persona", () => new PerfilUsuarioPage(CerrarSesionAsync),
            iconoBarra: "nav_perfil.png"));
        Items.Add(principal);
        CurrentItem = principal;

        if (identidad.Rol == RolUsuario.Gestor)
        {
            AgregarEntradaLateral("Residuos electrónicos", "residuos", "equipo", () => new ResiduosPage());
            AgregarEntradaLateral("Recolectores", "recolectores", "camion", () => new RecolectoresPage());
            AgregarEntradaLateral("Incidencias de recogida", "casos-recogida", "advertencia", () => new CasosRecogidaPage());
        }
    }

    private static Tab CrearPestana(string titulo, string ruta, string icono, Func<Page> fabrica, string? iconoBarra = null)
    {
        ImageSource iconoFlyout = $"ui_{icono}.png";
        ImageSource iconoPestana = iconoBarra is null ? iconoFlyout : ImageSource.FromFile(iconoBarra);
        var tab = new Tab { Title = titulo, Route = ruta, Icon = iconoPestana, FlyoutIcon = iconoFlyout };
        tab.Items.Add(new ShellContent
        {
            Title = titulo, Route = ruta + "-contenido", Icon = iconoPestana, FlyoutIcon = iconoFlyout,
            ContentTemplate = new DataTemplate(fabrica)
        });
        return tab;
    }

    internal void ActualizarEncabezado(IdentidadUsuario cuenta)
    {
        if (cuenta.Id == _identidad.Id && cuenta.Rol == _identidad.Rol)
            NombreUsuario.Text = cuenta.Nombre;
    }

    private void AgregarEntradaLateral(string titulo, string ruta, string icono, Func<Page> fabrica)
    {
        var opcion = new FlyoutItem { Title = titulo, Route = ruta, Icon = $"ui_{icono}.png" };
        opcion.Items.Add(CrearPestana(titulo, ruta + "-modulo", icono, fabrica));
        Items.Add(opcion);
    }

    protected override async void OnNavigating(ShellNavigatingEventArgs args)
    {
        base.OnNavigating(args);
        if (!args.CanCancel)
            return;
        var actual = Autenticacion.Instancia.Actual;
        if (actual?.Id != _identidad.Id || actual.Rol != _identidad.Rol ||
            !RutasCuenta.Permite(_identidad.Rol, args.Target.Location.OriginalString))
        {
            args.Cancel();
            return;
        }
        if (CurrentPage is SolicitudFormPage { AbriendoModalAuxiliar: true } && args.Source == ShellNavigationSource.Push)
            return;
        if (CurrentPage is not IFormularioDemostracion formulario || formulario.SalidaConfirmada)
            return;
        if (formulario.Ocupado || _confirmando)
        {
            args.Cancel();
            return;
        }
        if (!formulario.HayBorrador)
            return;

        var espera = args.GetDeferral();
        try
        {
            if (!await ConfirmarSalidaAsync())
                args.Cancel();
        }
        finally { espera.Complete(); }
    }

    private async Task<bool> ConfirmarSalidaAsync()
    {
        if (_confirmando || Navigation.ModalStack.Count > 0)
            return false;
        _confirmando = true;
        try
        {
            if (CurrentPage is not IFormularioDemostracion formulario || formulario.SalidaConfirmada)
                return true;
            if (formulario.Ocupado)
                return false;
            return !formulario.HayBorrador || await DisplayAlertAsync(
                "Cambios sin guardar", "Si sales de este formulario se perderá el borrador.", "Descartar", "Seguir editando");
        }
        finally { _confirmando = false; }
    }

    private async void CerrarSesion_Clicked(object? sender, EventArgs e) => await CerrarSesionAsync();

    private async Task CerrarSesionAsync()
    {
        FlyoutIsPresented = false;
        if (!await ConfirmarSalidaAsync() ||
            !await DisplayAlertAsync("Cerrar sesión", "¿Deseas salir de EcoRuta-RAEE?", "Sí", "No"))
            return;
        try { await NavegacionCuenta.SalirAsync(); }
        catch (Exception)
        {
            await DisplayAlertAsync("No se pudo cerrar la sesión", "Vuelve a intentarlo.", "Entendido");
        }
    }
}
