using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.Services;
using ECORUTA_RAEE.ViewModels;
using static ECORUTA_RAEE.Views.TarjetasDemo;

namespace ECORUTA_RAEE.Views;

internal sealed class PortadaDemoPage : ContentPage
{
    private readonly RolUsuario _perfil;
    private readonly PortadaDemoViewModel _vm;
    private readonly VerticalStackLayout _contenido = new() { Padding = MargenPantalla, Spacing = EspacioGrupo };
    private MensajeVisual? _avisoGestor;
    private bool _cargando;

    internal PortadaDemoPage(RolUsuario perfil)
    {
        _perfil = perfil;
        BindingContext = _vm = new(perfil);
        Title = perfil.ToString();
        Style = Estilo("CanvasVisual");
        Content = new ScrollView { Content = _contenido };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_cargando)
            return;
        _cargando = true;
        try
        {
            var (titulo, detalle) = _perfil switch
            {
                RolUsuario.Ciudadano => ("Pequeñas acciones, grandes cambios.", "Dale una segunda vida a tus equipos electrónicos."),
                RolUsuario.Gestor => ("Centro de operaciones", "Supervisa las solicitudes y organiza las jornadas de recogida."),
                _ => ("Cada recogida cuenta.", "Consulta las jornadas disponibles y organiza tus paradas.")
            };
            var nuevaSolicitud = _perfil == RolUsuario.Ciudadano
                ? Boton("Nueva solicitud", () => NavegacionCuenta.AbrirNuevaSolicitudAsync(this), true)
                : null;
            if (nuevaSolicitud is not null)
                nuevaSolicitud.Style = Estilo("HeroAction");
            string? nombre = Autenticacion.Instancia.Actual?.Nombre;
            View cabecera = _perfil == RolUsuario.Gestor ? CabeceraGestor(titulo, detalle)
                : Cabecera(titulo, detalle, nuevaSolicitud, nombre);
            bool primeraCarga = _contenido.Children.Count == 0;
            var estado = Texto("Cargando…");
            var cargaGestor = _perfil == RolUsuario.Gestor
                ? new IndicadorCargaVisual { Ocupado = true, Mensaje = "Actualizando el centro de operaciones…" }
                : null;
            if (cargaGestor is not null)
            {
                if (_avisoGestor is not null)
                {
                    _contenido.Remove(_avisoGestor);
                    _avisoGestor = null;
                }
                if (primeraCarga)
                    _contenido.Add(cabecera);
                _contenido.Insert(primeraCarga ? 1 : 0, cargaGestor);
            }
            else if (primeraCarga)
            {
                _contenido.Add(cabecera);
                _contenido.Add(estado);
            }
            if (!await _vm.CargarAsync())
            {
                if (cargaGestor is not null)
                {
                    _contenido.Remove(cargaGestor);
                    _avisoGestor = new MensajeVisual
                    {
                        Titulo = "No se pudieron actualizar los datos",
                        Descripcion = "Vuelve a Inicio para consultar la información más reciente.",
                        Tono = TonoVisual.Ambar
                    };
                    _contenido.Insert(1, _avisoGestor);
                }
                else
                {
                    estado.Text = "No se pudieron actualizar los datos.";
                    if (!_contenido.Children.Contains(estado))
                        _contenido.Insert(0, estado);
                }
                return;
            }
            if (_perfil == RolUsuario.Recolector)
            {
                var resumenCampo = CrearCuadricula();
                resumenCampo.Add(new MetricaVisual { EnCabecera = true, Etiqueta = "Jornadas disponibles", Icono = "calendario",
                    Valor = _vm.PortadaCampo.Count });
                resumenCampo.Add(new MetricaVisual { EnCabecera = true, Etiqueta = "Paradas programadas", Icono = "punto",
                    Valor = _vm.PortadaCampo.Sum(j => j.Paradas) }, 1, 0);
                cabecera = Cabecera(titulo, detalle, resumenCampo, nombre);
            }
            _contenido.Clear();
            _contenido.Add(cabecera);
            switch (_perfil)
            {
                case RolUsuario.Ciudadano: MostrarSolicitudes(); break;
                case RolUsuario.Gestor: MostrarPanel(); break;
                case RolUsuario.Recolector:
                    _contenido.Add(Boton("Ver jornadas disponibles", () => Shell.Current.GoToAsync(RutasCuenta.JornadasCampo), true));
                    break;
            }
        }
        finally { _cargando = false; }
    }

    private void MostrarSolicitudes()
    {
        var resumen = CrearCuadricula();
        resumen.Add(new MetricaVisual { Etiqueta = "Solicitudes registradas", Icono = "panel", Valor = _vm.TotalSolicitudes }, 0, 0);
        resumen.Add(new MetricaVisual { Etiqueta = "Peso registrado", Icono = "peso", Tono = "verde",
            Valor = $"{_vm.PesoSolicitudes:0.##} kg" }, 1, 0);
        _contenido.Add(resumen);
        var recientes = CrearCuadricula();
        recientes.Add(Texto("Solicitudes recientes", "TituloVisual"));
        recientes.Add(Boton("Ver todas", () => Shell.Current.GoToAsync(RutasCuenta.SolicitudesCiudadano)), 1, 0);
        _contenido.Add(recientes);
        if (_vm.VistaCiudadana.Count == 0)
            _contenido.Add(Tarjeta(ConIcono("equipo", Texto("Todavía no hay solicitudes registradas."))));
        foreach (var fila in _vm.VistaCiudadana)
            _contenido.Add(ConsultaCiudadanaPage.TarjetaSolicitud(fila, Navigation));
        _contenido.Add(Boton("¿Qué equipos puedo registrar?", () => DisplayAlertAsync(
            "Categorías disponibles", string.Join(", ", DatosEquipo.Categorias) +
            ". Elige la categoría y describe los equipos que quieres entregar.", "Entendido")));
        _contenido.Add(Boton("¿Cómo funciona EcoRuta?", () => DisplayAlertAsync(
            "Cómo funciona EcoRuta", "Registra tus equipos y añade un punto en el mapa. Sin internet puedes guardar la referencia y completar el punto después. Consulta aquí la fecha si se programa una jornada.", "Entendido")));
    }

    private void MostrarPanel()
    {
        if (_vm.Panel is not { } panel)
            return;
        var resumen = Tarjeta(new EncabezadoSeccionVisual { Titulo = "Resumen operativo" },
            Distribuir(
                MetricaGestor("Solicitudes registradas", "panel", panel.Indicadores.Solicitudes),
                MetricaGestor("Peso estimado registrado", "peso", $"{panel.Indicadores.PesoVigente:0.##} kg", "violeta")),
            new FilaInformacionVisual
            {
                Icono = "umbral", Titulo = panel.ElegiblesVisibles,
                Descripcion = $"{panel.PesoElegible:0.##} kg elegibles para jornadas"
            });
        resumen.Style = Estilo("ElevatedCard");
        resumen.Loaded += MostrarResumen;
        _contenido.Add(resumen);
        _contenido.Add(new EncabezadoSeccionVisual { Titulo = "Disponibilidad de recogida" });
        _contenido.Add(Distribuir(
            MetricaGestor("Municipios listos", "listo", panel.MunicipiosDisponibles),
            MetricaGestor("Grupos próximos", "umbral", panel.Alertas.Count(a => a.Nivel == NivelAlertaZona.Proxima), "ambar"),
            MetricaGestor("Jornadas programadas", "calendario", panel.Jornadas.Programadas, "azul"),
            MetricaGestor("Ubicaciones pendientes", "sin_ubicacion", panel.UbicacionesPendientes, "ambar")));

        _contenido.Add(new EncabezadoSeccionVisual { Titulo = "Requieren atención" });
        if (_vm.AlertasGestion.Count == 0)
            _contenido.Add(new MensajeVisual { Titulo = "No hay alertas operativas", Icono = "listo" });
        var grupos = panel.Alertas.ToLookup(a => (a.Disponibilidad.MunicipioId,
            a.Disponibilidad.MunicipioId is null ? a.Zona : null));
        foreach (var alerta in _vm.AlertasGestion)
        {
            var fila = new FilaInformacionVisual { Titulo = alerta.Titulo, Descripcion = alerta.Detalle, Icono = alerta.Icono };
            var contenido = new VerticalStackLayout { Spacing = DisenoVisual.Espacio, Children = { fila } };
            var grupo = grupos[(alerta.MunicipioId, alerta.MunicipioId is null ? alerta.Zona : null)].FirstOrDefault();
            if (grupo is { } disponible)
            {
                contenido.Add(new EtiquetaEstadoVisual { Estado = disponible.EsLista
                    ? EstadoOperativoVisual.Disponible : EstadoOperativoVisual.ProximaAlUmbral });
                var zona = disponible.Disponibilidad;
                contenido.Add(new MedidorUmbralesVisual
                {
                    Cantidad = zona.Cantidad, MetaCantidad = zona.Umbrales.Cantidad,
                    Peso = zona.Peso, MetaPeso = zona.Umbrales.Peso
                });
            }
            contenido.Add(Boton(alerta.Accion, () => Shell.Current.GoToAsync(alerta.Ruta,
                new ShellNavigationQueryParameters { [alerta.Clave] = alerta.Valor! })));
            _contenido.Add(Tarjeta(contenido));
        }
        _contenido.Add(new EncabezadoSeccionVisual { Titulo = "Accesos rápidos" });
        var enlaces = new[] { ("Solicitudes", RutasCuenta.SolicitudesGestion, "panel"), ("Residuos", "//residuos", "equipo"),
            ("Jornadas", "//principal/jornadas", "calendario"), ("Estadísticas", "//principal/estadisticas", "estadisticas") };
        _contenido.Add(Distribuir(enlaces.Select(enlace =>
        {
            var (texto, ruta, icono) = enlace;
            var boton = Boton(texto, () => Shell.Current.GoToAsync(ruta));
            boton.ImageSource = $"ui_{icono}.png";
            boton.ContentLayout = new Button.ButtonContentLayout(Button.ButtonContentLayout.ImagePosition.Top, 3);
            return (View)boton;
        }).ToArray()));

        void MostrarResumen(object? sender, EventArgs e)
        {
            resumen.Loaded -= MostrarResumen;
            _ = DisenoVisual.MostrarCambioAsync(resumen);
        }
    }

    private static VerticalStackLayout CabeceraGestor(string titulo, string detalle)
    {
        var principal = Texto(titulo, "PageTitle");
        SemanticProperties.SetHeadingLevel(principal, SemanticHeadingLevel.Level1);
        return new VerticalStackLayout { Spacing = 4, Children = { principal, Texto(detalle) } };
    }

    private static MetricaVisual MetricaGestor(string titulo, string icono, object valor, string tono = "verde") => new()
    {
        Etiqueta = titulo, Icono = icono, Valor = valor, Tono = tono, IconoEnmarcado = true
    };

    private static Grid Distribuir(params View[] vistas)
    {
        var grid = new Grid { ColumnSpacing = DisenoVisual.Espacio, RowSpacing = DisenoVisual.Espacio };
        int columnas = 0;
        Colocar(DisenoVisual.TextoAmpliado ? 1 : 2);
        grid.SizeChanged += (_, _) => Colocar(DisenoVisual.TextoAmpliado || grid.Width < 300 ? 1 : 2);
        return grid;

        void Colocar(int nuevasColumnas)
        {
            if (nuevasColumnas == columnas)
                return;
            columnas = nuevasColumnas;
            grid.ColumnDefinitions.Clear();
            grid.RowDefinitions.Clear();
            for (int col = 0; col < columnas; col++)
                grid.ColumnDefinitions.Add(new(GridLength.Star));
            for (int fila = 0; fila < (vistas.Length + columnas - 1) / columnas; fila++)
                grid.RowDefinitions.Add(new(GridLength.Auto));
            for (int i = 0; i < vistas.Length; i++)
            {
                if (!grid.Children.Contains(vistas[i]))
                    grid.Add(vistas[i]);
                Grid.SetRow(vistas[i], i / columnas);
                Grid.SetColumn(vistas[i], i % columnas);
            }
        }
    }

    private static Grid CrearCuadricula() => new()
    {
        ColumnDefinitions = { new(GridLength.Star), new(GridLength.Star) },
        RowDefinitions = { new(GridLength.Auto), new(GridLength.Auto) }, ColumnSpacing = 8, RowSpacing = 8
    };

}
