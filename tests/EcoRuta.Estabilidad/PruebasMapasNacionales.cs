using System.Net;
using System.Text.Json;
using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.Services;
using ECORUTA_RAEE.ViewModels;

internal static class PruebasMapasNacionales
{
    internal static async Task EjecutarAsync()
    {
        var catalogo = await ServicioTerritorial.Instancia.CargarAsync();
        var santiago = new ContextoTerritorialMapa(catalogo, catalogo.ObtenerPorId("p-25")!,
            catalogo.ObtenerPorId("m-2501"), null);
        var azua = new ContextoTerritorialMapa(catalogo, catalogo.ObtenerPorId("p-02")!,
            catalogo.ObtenerPorId("m-0204"), catalogo.ObtenerPorId("dm-020402"));

        TerritorioGeocodificado? Resolver(string json)
        {
            using var documento = JsonDocument.Parse(json);
            return ResolverTerritorioMapa.Resolver(documento.RootElement, catalogo);
        }

        var lagunasAzua = Resolver("""
            [{"country_code":"do","result_type":"street","state":"Provincia de Azua","city":"Padre Las Casas",
              "district":"Distrito Municipal de Las Lagunas","place_id":"identificador-del-proveedor"}]
            """);
        var lagunasEspaillat = Resolver("""
            [{"country_code":"do","result_type":"building","state":"Espaillat","city":"Moca","district":"Las Lagunas"}]
            """);
        Verificar(lagunasAzua?.Distrito?.Id == "dm-020402" && lagunasEspaillat?.Distrito?.Id == "dm-090105",
            "Los homónimos se resuelven por su jerarquía ONE.");
        Verificar(Resolver("""
            [{"country_code":"do","result_type":"street","state":"Santiago","city":"San Jose de las Matas"}]
            """)?.Municipio.Nombre == "SAN JOSÉ DE LAS MATAS", "La comparación omite acentos.");
        Verificar(Resolver("""
            [{"country_code":"do","result_type":"amenity","state":"Distrito Nacional","city":"Santo Domingo"}]
            """)?.Municipio.Id == "m-0101" && Resolver("""
            [{"country_code":"do","result_type":"amenity","state":"Santo Domingo","city":"Santo Domingo"}]
            """) is null, "Distrito Nacional requiere evidencia explícita del territorio padre.");
        Verificar(Resolver("""
            [{"country_code":"do","result_type":"street","state":"Santo Domingo","city":"Los Alcarrizos","suburb":"Pantoja"}]
            """)?.Distrito?.Id == "dm-320603", "Identifica Pantoja bajo su municipio, sin confundirlo con la zona histórica.");
        foreach (string caso in new[]
        {
            """[{"country_code":"do","result_type":"district","district":"Las Lagunas"}]""",
            """[{"country_code":"do","result_type":"state","state":"Santiago"}]""",
            """[{"country_code":"do","result_type":"street","state":"Azua","municipality":"Municipio posterior al catálogo","city":"Padre Las Casas"}]""",
            """[{"country_code":"do","result_type":"street","state":"Azua","city":"Padre Las Casas","district":"Distrito Municipal Inexistente"}]""",
            """
            [{"country_code":"do","result_type":"street","state":"Azua","city":"Padre Las Casas"},
             {"country_code":"do","result_type":"street","state":"Espaillat","city":"Moca"}]
            """
        })
            Verificar(Resolver(caso) is null, "Una respuesta genérica, conflictiva o fuera del catálogo deja la elección manual.");

        var incompleta = Resolver("""
            [{"country_code":"do","result_type":"street","state":"Azua","city":"Padre Las Casas"}]
            """)!;
        Verificar(!incompleta.IndicaCambio(azua) && !incompleta.PermiteAplicar(azua) &&
            lagunasEspaillat!.IndicaCambio(azua) && lagunasAzua!.Coincide(azua),
            "La falta de evidencia sobre el distrito no elimina una elección existente.");
        var original = new SolicitudRecoleccion { Zona = "Herrera", MunicipioTerritorialId = "m-0204",
            DistritoMunicipalId = "dm-020402", SectorLocalidad = "Sector del borrador", Latitud = 18.69, Longitud = -70.94 };
        var vm = new SolicitudFormViewModel { DireccionReferencia = "Referencia del borrador" };
        vm.Territorio.Cargar(catalogo, original);
        vm.AgregarEquipoCommand.Execute(null);
        var equipo = vm.Equipos.Single();
        var punto = PuntoRecogida.Crear(18.69, -70.94)!;
        vm.AplicarPuntoRecogida(punto);
        Verificar(vm.Territorio.Distrito?.Id == "dm-020402" && vm.ObtenerPuntoRecogida() == punto,
            "Mantener la selección aplica solo el punto.");
        vm.Territorio.AplicarSugerencia(lagunasEspaillat!);
        vm.AplicarPuntoRecogida(punto);
        Verificar(vm.Territorio.Distrito?.Id == "dm-090105" && vm.Territorio.Sector == "Sector del borrador" &&
            vm.DireccionReferencia == "Referencia del borrador" && vm.Equipos.Single() == equipo &&
            vm.ObtenerPuntoRecogida() == punto && !vm.RevisarPuntoTerritorial && original.Zona == "Herrera",
            "La confirmación explícita conserva el borrador, las coordenadas y la etiqueta histórica persistida.");
        await VerificarConsultasAsync(santiago);
    }

    private static async Task VerificarConsultasAsync(ContextoTerritorialMapa santiago)
    {
        int peticiones = 0;
        using var http = new HttpClient(new MapaHttp((peticion, _) =>
        {
            peticiones++;
            string consulta = Uri.UnescapeDataString(peticion.RequestUri!.Query);
            Verificar(consulta.Contains("filter=countrycode:do") && !consulta.Contains("-70.005,18.51"),
                "Mantiene el filtro nacional y elimina la preferencia fija.");
            if (consulta.Contains("format=geojson"))
            {
                Verificar(consulta.Contains("text=SANTIAGO, SANTIAGO"), "Envía el nombre del territorio para encuadrar.");
                return Responder("""
                    {"features":[{"bbox":[-70.80,19.35,-70.57,19.57],"properties":{"lat":19.46,"lon":-70.7,
                    "country_code":"do","state":"Santiago","city":"Santiago de los Caballeros",
                    "result_type":"city","name":"Santiago de los Caballeros"}}]}
                    """);
            }
            Verificar(consulta.Contains("text=Parque nacional") && consulta.Contains("limit=6") &&
                (peticiones == 2 ? consulta.Contains("bias=rect:") : consulta.Contains("bias=countrycode:none")),
                "El contexto prioriza sin filtrar fuera del territorio y no cambia lo escrito.");
            return Responder("""
                {"results":[
                  {"country_code":"do","result_type":"amenity","state":"Puerto Plata","city":"Puerto Plata",
                    "lat":19.8,"lon":-70.7,"name":"Parque en Puerto Plata"},
                  {"country_code":"do","result_type":"amenity","state":"Santiago","city":"Santiago de los Caballeros",
                    "lat":19.5,"lon":-70.7,"name":"Parque en Santiago"}]}
                """);
        }));
        var reloj = new RelojFijo(DateTimeOffset.UtcNow);
        var servicio = new BusquedaDirecciones(http, reloj);
        var encuadre = await servicio.ObtenerEncuadreAsync(santiago, "fixture", default);
        Verificar(encuadre is { Limites.Length: 4 } && encuadre.Centro == PuntoRecogida.Crear(19.46, -70.7),
            "La vista territorial usa la posición y la extensión del resultado coincidente.");
        reloj.Avanzar(TimeSpan.FromSeconds(2));
        var contextual = await servicio.AutocompletarAsync("Parque nacional", "fixture", default, santiago, encuadre);
        reloj.Avanzar(TimeSpan.FromSeconds(2));
        var nacional = await servicio.BuscarAsync("Parque nacional", "fixture", default);
        Verificar(contextual.Direcciones.Select(d => d.Nombre).SequenceEqual(["Parque en Santiago", "Parque en Puerto Plata"]) &&
            nacional.Direcciones[0].Nombre == "Parque en Puerto Plata",
            "La prioridad contextual conserva los resultados de otras provincias.");

        int intentos = 0;
        using var cuota = new HttpClient(new MapaHttp((peticion, _) =>
        {
            intentos++;
            Verificar(peticion.RequestUri!.Query.Contains("countrycodes=do"),
                "La geocodificación inversa utiliza el parámetro de país admitido por el proveedor.");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.TooManyRequests));
        }));
        var limitado = new BusquedaDirecciones(cuota, reloj);
        var inversa = await limitado.SugerirTerritorioAsync(PuntoRecogida.Crear(19.5, -70.7)!,
            santiago.Catalogo, "fixture", default);
        var directa = await limitado.AutocompletarAsync("Parque nacional", "fixture", default, santiago);
        Verificar(inversa.Estado == EstadoBusqueda.Limite && inversa.Territorio is null &&
            directa.Estado == EstadoBusqueda.Limite && intentos == 1,
            "HTTP 429 activa la misma pausa para la búsqueda directa e inversa.");

        var iniciada = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var lenta = new HttpClient(new MapaHttp(async (_, token) =>
        {
            iniciada.SetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }));
        using var cancelar = new CancellationTokenSource();
        var pendiente = new BusquedaDirecciones(lenta, reloj).SugerirTerritorioAsync(
            PuntoRecogida.Crear(19.5, -70.7)!, santiago.Catalogo, "fixture", cancelar.Token);
        await iniciada.Task;
        cancelar.Cancel();
        try { await pendiente; }
        catch (OperationCanceledException) { return; }
        throw new InvalidOperationException("Cerrar el selector debe cancelar la consulta inversa pendiente.");
    }

    private static Task<HttpResponseMessage> Responder(string json) =>
        Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) });

    private static void Verificar(bool condicion, string mensaje)
    {
        if (!condicion)
            throw new InvalidOperationException(mensaje);
    }
}
