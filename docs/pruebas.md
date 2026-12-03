# Pruebas y evidencia

La evidencia aportada por el usuario (carpeta `EcoRuta-Pruebas-20261202-222741`) contiene `Resumen.csv` con 14/14 ejecuciones APROBADA, código 0. Esta documentación registra los resultados; no volvió a ejecutar pruebas. EcoRuta.Estabilidad es un ejecutable .NET de escritorio con fixtures SQLite temporales y fuentes seleccionadas de Models/Services/ViewModels, no una UI test Android.

## Grupos

| Modo | Cobertura principal |
|---|---|
| sin argumentos | Suite integrada: acciones de campo, arranque, territorio/persistencia, jornadas, mapas, estadísticas, paginación y flujos de roles/históricos. |
| --acciones-campo | destinos Maps y WhatsApp preparado. |
| --arranque | DB nueva, gestor inicial, concurrencia, reapertura y recuperación. |
| --territorio | formato/jerarquía/códigos/homónimos/carga. |
| --persistencia-territorial | persistencia territorial. |
| --jornadas-territoriales | migración, elegibilidad y programación territorial. |
| --mapas-nacionales | territorio y búsquedas/autocompletado. |
| --estadisticas-territoriales | agregados y filtros ambientales. |
| --paginacion | tamaños 0/1/19/20/21/100/1000/5000, consulta/página y reapertura. |
| --asignacion-recolectores | asignación, reasignación, historial, aislamiento/ruta. |
| --ejecucion-jornadas | inicio, resultado/incidencia, cierre y reservas. |
| --confirmacion-ciudadana | propietario, inconformidad, resolución, reprogramación e históricos. |
| --estadisticas-territoriales --medir | métricas de consulta y dispersión. |
| --paginacion --medir | tiempos y número de consultas. |

## Comandos

Desde la raíz:

~~~powershell
$p = ".\tests\EcoRuta.Estabilidad\EcoRuta.Estabilidad.csproj"
dotnet run --project $p
dotnet run --project $p -- --acciones-campo
dotnet run --project $p -- --arranque
dotnet run --project $p -- --territorio
dotnet run --project $p -- --persistencia-territorial
dotnet run --project $p -- --jornadas-territoriales
dotnet run --project $p -- --mapas-nacionales
dotnet run --project $p -- --estadisticas-territoriales
dotnet run --project $p -- --paginacion
dotnet run --project $p -- --asignacion-recolectores
dotnet run --project $p -- --ejecucion-jornadas
dotnet run --project $p -- --confirmacion-ciudadana
dotnet run --project $p -- --estadisticas-territoriales --medir
dotnet run --project $p -- --paginacion --medir
~~~

## Mediciones observadas

Según salidas 13/14, fixtures de 5.000 solicitudes. Milisegundos:

| Operación | Mediana | Máximo/p95 |
|---|---:|---:|
| Página admin con búsqueda/filtro | 131.833 | máx 194.047 |
| Página ciudadana | 4.509 | máx 5.485 |
| Estadística global | 27.069 | máx 35.875 |
| Estadística distrito | 28.896 | máx 36.867 |
| Dispersión 10/50/100/500/1000 candidatas | 0.026/0.701/2.727/26.590/106.973 | 0.031/0.735/3.119/69.048/108.755 máx |
| Paginación gestor 100/1000/5000 | 3.074/16.540/61.017 | p95 4.312/23.344/66.219 |
| Página final ciudadano 100/1000/5000 | 0.888/2.893/12.952 | p95 1.141/3.710/19.394 |

Paginación reportó 3 consultas por caso no vacío. Planes usaron índices de UsuarioId, MunicipioTerritorialId y Residuos.SolicitudId; algunas agregaciones usan temporal B-tree. Dispersión O(n²); los resultados de escritorio no predicen hardware móvil.

## Alcance

Se registraron migraciones/rollback a v11, aislamiento/roles, catálogo, asignación, ejecución, confirmación y conservación histórica. Son pruebas automatizadas de escritorio. No verifican layout/TalkBack, proveedores externos reales, hardware Android ni el arranque del APK autónomo. El modo escritorio --arranque aprobado no resuelve el bloqueo reportado del APK.
