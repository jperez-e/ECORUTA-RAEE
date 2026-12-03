# Fuentes, atribuciones y licencias

Este inventario separa licencias verificables de permisos todavía por aclarar. No concede una licencia al proyecto EcoRuta RAEE.

| Elemento | Uso/fuente en el proyecto | Estado |
|---|---|---|
| ONE División Territorial 2021 | JSON local de nombres, códigos y parentescos; publicación oficial: [ONE](https://www.one.gob.do/publicaciones/2021/division-territorial-2021/). | El JSON declara CC BY-NC 4.0 para publicación ([licencia](https://creativecommons.org/licenses/by-nc/4.0/)); su metadato advierte que capas geoespaciales consultadas no especifican licencia. Autorización de redistribución del extracto/capas requiere revisión antes de publicar. No se redistribuyen geometrías en el JSON. |
| OpenStreetMap | Cartografía/teselas y atribución en mapas. | Datos OSM bajo ODbL; mostrar crédito a OpenStreetMap contributors y respetar [copyright/licencia](https://www.openstreetmap.org/copyright). La política del proveedor de teselas también aplica. |
| Leaflet 1.9.4 | JS/CSS local bajo Resources/Raw/Mapa/Leaflet. | BSD-2-Clause en el [LICENSE del tag](https://github.com/Leaflet/Leaflet/blob/v1.9.4/LICENSE); conservar aviso y atribución. |
| Geoapify | Búsqueda/servicios cartográficos configurados. | Aplican [términos](https://www.geoapify.com/terms-and-conditions/), documentación de API y cuota; OSM attribution siempre y Geoapify attribution requerida en plan gratuito. Clave cliente empaquetada es extraíble. |
| Manrope | TTFs empaquetados y Manrope-OFL.txt incluido. | SIL Open Font License 1.1, ver [OFL upstream](https://github.com/google/fonts/blob/main/ofl/manrope/OFL.txt) y archivo local. |
| CommunityToolkit.Mvvm 8.4.2 | Paquete directo del csproj. | .NET Community Toolkit usa MIT; revisar [licencia del proyecto](https://github.com/CommunityToolkit/dotnet/blob/main/License.md) y notices de versión restaurada. |
| sqlite-net-pcl 1.11.285 | Paquete directo del csproj. | El upstream sqlite-net publica MIT; revisar [repo](https://github.com/praeclarum/sqlite-net), paquete y dependencias transitivas exactas antes de redistribuir. |
| .NET MAUI / runtime | Framework de aplicación. | .NET es software open source; los componentes/repo llevan notices propios. Consultar [licencias .NET](https://dotnet.microsoft.com/en-us/platform/open-source) y ThirdPartyNotices del SDK instalado. |
| EcoRuta RAEE | Código de este trabajo. | No existe archivo LICENSE ni autorización del titular en el repositorio inspeccionado; no se asigna licencia y no se afirma permiso de redistribución pública. |

## Atribución visible y distribución

La aplicación conserva atribuciones cartográficas dentro de los mapas y créditos de About. Antes de distribución pública, validar textos y enlaces requeridos por cada plan/API, revisar notices de dependencias directas/transitivas desde paquetes efectivamente restaurados y obtener claridad institucional sobre datos ONE. No publicar claves, datos personales, sesiones ni base de desarrollo.

Fuentes consultadas durante la documentación: ONE (publicación 2021); OpenStreetMap Foundation; repositorio oficial Leaflet; términos/ayuda Geoapify; Google Fonts/Manrope OFL; repositorios CommunityToolkit y sqlite-net; proyecto .NET.
