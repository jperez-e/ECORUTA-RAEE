# EcoRuta RAEE

![Logotipo](ECORUTA-RAEE/Resources/AppIcon/appicon.svg)

**Proyecto académico de Ingeniería de Software · INF-4316 Programación de Aplicaciones Móviles · UFHEC**

EcoRuta RAEE es un prototipo móvil local para registrar residuos de aparatos eléctricos y electrónicos (RAEE), agrupar solicitudes, planificar jornadas y seguir los intentos de recogida. Usa .NET MAUI, .NET 10, C#, XAML, MVVM y SQLite v11.

## Contexto y objetivo

En República Dominicana, el Decreto 253-23 regula la gestión integral de RAEE bajo responsabilidad extendida del productor. El Ministerio de Medio Ambiente citó una estimación de 67.000 toneladas generadas en 2019 por Global E-waste Monitor 2020; es referencia histórica, no un cálculo de esta app ([fuente](https://ambiente.gob.do/republica-dominicana-fortalece-su-marco-regulatorio-para-gestionar-los-aparatos-electricos-y-electronicos-en-desuso/)).

Objetivo: apoyar registro de equipos/ubicación, planificación territorial y ejecución/seguimiento de jornadas. Es un prototipo local, no un servicio nacional conectado ni sincronizado.

## Funcionalidades e innovaciones

- Tres roles locales: ciudadano, gestor y recolector.
- Solicitudes, registros de equipos, peso estimado, territorio y ubicación opcional.
- Paginación de 20, búsqueda y filtros.
- Asignación/reasignación de recolectores, jornadas, resultados, incidencias y confirmación ciudadana.
- Mapas, estadísticas territoriales y seguimiento histórico.
- Innovaciones: umbrales de cantidad **o** peso; orden heurístico vecino más cercano/Haversine; dashboard ambiental y alertas territoriales.
- Haversine no calcula distancias viales ni garantiza óptimo global. Peso no significa recogida real ni reciclaje certificado.

## Tecnologías y arquitectura

.NET MAUI Controls 10.0.110 sobre .NET 10, C#, XAML, CommunityToolkit.Mvvm 8.4.2, sqlite-net-pcl 1.11.285, SQLiteAsyncConnection, esquema v11, Leaflet 1.9.4, OpenStreetMap, Geoapify y Manrope SIL OFL 1.1. La versión MAUI se contrastó con el restore local; no hay global.json. Arquitectura: Models, Views, ViewModels, Services, Resources y Platforms; servicios mayormente singleton estáticos.

| Rol | Alcance |
|---|---|
| Ciudadano | Sus solicitudes, equipos, seguimiento y respuesta al intento vigente. |
| Gestor | Administración global, jornadas, asignaciones, estadísticas y casos. |
| Recolector | Jornadas asignadas a su identidad y operaciones autorizadas. |

Ver [arquitectura](docs/arquitectura.md), [funcionalidades](docs/funcionalidades.md), [innovaciones](docs/innovaciones.md).

## Ejecución

Requiere Windows, Visual Studio con workload MAUI Android, SDK .NET 10 y Android SDK/JDK compatibles. Internet para servicios cartográficos.

~~~powershell
git clone <remoto-autorizado-por-el-curso>
cd <repositorio>
git switch Unidad-6
dotnet restore .\ECORUTA-RAEE.slnx
dotnet build .\ECORUTA-RAEE\ECORUTA-RAEE.csproj -c Debug -f net10.0-android
~~~

Configure localmente ECORUTA-RAEE/Resources/Raw/Mapa/geoapify-key.txt, sin publicarlo. Abra ECORUTA-RAEE.slnx y ejecute en un destino Android. Instalación nueva permite configurar el primer gestor; no hay credenciales predeterminadas. Guía: [instalación](docs/instalacion.md).

## Pruebas y limitaciones

La evidencia proporcionada EcoRuta-Pruebas-20261202-222741 registra 14/14 ejecuciones automatizadas de escritorio con código 0; no equivale a pruebas físicas. Ver [pruebas](docs/pruebas.md).

El APK ARM64 independiente instala pero queda en “Preparando el acceso”. Este bloqueo continúa pendiente; la ejecución desde Visual Studio se reportó funcional. No se declara aceptado el APK.

SQLite es local/sin sincronización; catálogo ONE edición 2021; mapas dependen de red/permisos/proveedor; peso estimado; clave Geoapify incluida es extraíble; no se halló licencia propia del proyecto. Ver [limitaciones](docs/limitaciones-y-mejoras.md).

## Estructura y créditos

~~~text
ECORUTA-RAEE/                 Aplicación MAUI
tests/EcoRuta.Estabilidad/    Suite de escritorio
docs/                         Documentación
ECORUTA-RAEE.slnx             Solución
~~~

Atribuciones: ONE División Territorial 2021; OpenStreetMap contributors (ODbL); Leaflet 1.9.4 (BSD-2-Clause); Manrope (SIL OFL 1.1); Geoapify según términos/cuota/atribución. Revisar licencias transitivas antes de distribuir. No se asigna licencia al proyecto EcoRuta RAEE.

## Documentacion

- [Arquitectura](docs/arquitectura.md) · [Base de datos](docs/base-de-datos.md) · [Funcionalidades](docs/funcionalidades.md)
- [Innovaciones](docs/innovaciones.md) · [Seguridad](docs/seguridad.md) · [Pruebas](docs/pruebas.md)
- [Instalacion](docs/instalacion.md) · [Limitaciones](docs/limitaciones-y-mejoras.md) · [Evolucion academica](docs/evolucion-academica.md)
- [Atribuciones](docs/atribuciones.md)
