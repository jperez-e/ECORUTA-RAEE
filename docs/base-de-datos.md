# Base de datos SQLite v11

## Inicialización

Paquete sqlite-net-pcl 1.11.285; SQLiteAsyncConnection en EcoRutaDatabase. Ruta local ecoruta-raee.db3 dentro de AppDataDirectory. Instancia diferida con Lazy; SemaphoreSlim evita inicialización concurrente. Catálogo local se carga antes de migrar; migración completa en RunInTransactionAsync. Cada conexión activa y verifica PRAGMA foreign_keys. user_version se actualiza por paso y llega a 11 dentro de la transacción.

## Entidades y relaciones

~~~mermaid
erDiagram
 USUARIOS ||--o{ SESIONES : tiene
 USUARIOS ||--o{ SOLICITUDES : posee
 USUARIOS ||--o{ HISTORIAL_RECOLECTORES_JORNADA : actor
 USUARIOS ||--o{ RESULTADOS_PARADA : registra
 USUARIOS ||--o{ RESPUESTAS_CIUDADANAS : responde
 USUARIOS ||--o{ RESOLUCIONES_PARADA : resuelve
 SOLICITUDES ||--o{ RESIDUOS : contiene
 JORNADAS ||--o{ JORNADA_SOLICITUDES : asocia
 SOLICITUDES ||--o{ JORNADA_SOLICITUDES : participa
 JORNADAS ||--o{ HISTORIAL_RECOLECTORES_JORNADA : asigna
 JORNADAS ||--o| EJECUCION_JORNADAS : ejecuta
 JORNADA_SOLICITUDES ||--o| RESULTADOS_PARADA : resultado
 RESULTADOS_PARADA ||--o| RESPUESTAS_CIUDADANAS : respuesta
 RESULTADOS_PARADA ||--o| RESOLUCIONES_PARADA : resolucion
 TERRITORIOS_JORNADA ||--o{ TERRITORIOS_JORNADA : padre
 TERRITORIOS_JORNADA ||--o{ JORNADAS : municipio
 SESIONES {
  blob Huella PK
  int UsuarioId FK
  date VenceUtc
  date RevocadaUtc
 }
 USUARIOS {
  int Id PK
  string Correo UK
  string Rol
  boolean Activo
  blob Hash
  blob Salt
 }
 SOLICITUDES {
  int Id PK
  string CodigoSolicitud UK
  int UsuarioId FK
  string Estado
  string MunicipioTerritorialId
  float PesoTotalEstimado
 }
 RESIDUOS {
  int Id PK
  int SolicitudId FK
  string Categoria
  int Cantidad
  float PesoEstimado
 }
 JORNADAS {
  int Id PK
  string Zona
  string MunicipioTerritorialId FK
  date FechaProgramada
  int MetodoRuta
  string HuellaRuta
 }
 JORNADA_SOLICITUDES {
  int JornadaId PK, FK
  int SolicitudId PK, FK
  boolean Activa
  int OrdenRuta
 }
 HISTORIAL_RECOLECTORES_JORNADA {
  int JornadaId PK, FK
  int Revision PK
  int RecolectorId FK
  int GestorId FK
  int AnteriorId FK
  date FechaUtc
 }
 EJECUCION_JORNADAS {
  int JornadaId PK, FK
  date InicioUtc
  int IniciadaPor FK
  date FinUtc
  int FinalizadaPor FK
 }
 RESULTADOS_PARADA {
  int JornadaId PK, FK
  int SolicitudId PK, FK
  string Tipo
  date FechaUtc
  int RecolectorId FK
  string Motivo
 }
 RESPUESTAS_CIUDADANAS {
  int JornadaId PK, FK
  int SolicitudId PK, FK
  int CiudadanoId FK
  string Tipo
  date FechaUtc
 }
 RESOLUCIONES_PARADA {
  int JornadaId PK, FK
  int SolicitudId PK, FK
  int GestorId FK
  string Tipo
  date FechaUtc
  string Justificacion
 }
 TERRITORIOS_JORNADA {
  string Id PK
  string MunicipioPadreId FK
 }
 CONFIGURACION_JORNADAS {
  int Id PK
  int Cantidad
  float Peso
 }
 SECUENCIA_CODIGO_SOLICITUD {
  int Id PK
  int UltimoNumero
 }
~~~

Tablas complementarias: SecuenciaCodigoSolicitud (una fila Id=1), ConfiguracionJornadas (una fila Id=1 con cantidad/peso), TerritoriosJornada (ID y padre). Columnas de Solicitudes evolucionan: contacto, UsuarioId, municipio/distrito/sector; Jornadas incorpora municipio, método/huella; JornadaSolicitudes incorpora orden/distancia.

Vistas: RecolectorJornadaVigente (máxima revisión), JornadasOperativas (estado derivado de ejecución más Programada/Cancelada), EventosEjecucionJornada, SeguimientoIntentos y CasosRecogida.

## Constraints, índices y triggers

PK autoincrementales en usuarios/solicitudes/residuos/jornadas. UNIQUE correo, código NOCASE, único gestor inicial parcial, asociación PK compuesta, UNIQUE parcial de reserva activa por solicitud, orden único por jornada cuando informado, y revisión por jornada. Ejecución tiene jornada única y un índice parcial que limita a una ejecución sin FinUtc por recolector. Resultados/respuestas/resoluciones usan claves compuestas por jornada/solicitud.

FK RESTRICT preservan identidad e intentos; residuos y algunas asociaciones históricas usan CASCADE conforme al esquema legado. Índices incluyen IX_Residuos_SolicitudId, IX_JornadaSolicitudes_SolicitudId, IX_Sesiones_UsuarioId, IX_Solicitudes_UsuarioId, IX_Solicitudes_MunicipioTerritorialId, índice de historial por responsable y resultados por solicitud/jornada.

Triggers validan elegibilidad/territorio, protegen asociaciones/datos de jornadas ejecutadas, responsables y cuentas, inicio/finalización/resultados, respuestas del propietario, resoluciones justificadas y liberación limitada de reservas para reprogramación. Ver SQL fuente EcoRutaDatabase.cs y parciales.

## Migraciones

v1 solicitudes/residuos/secuencia/código único; v2 jornadas/asociaciones/umbrales/triggers; v3 rutas/huella/orden; v4 sector histórico; v5 contacto; v6 usuarios/sesiones/propietario; v7 IDs territoriales; v8 tabla territorial y jornadas municipales; v9 historial/asignación de recolectores; v10 ejecución/resultados; v11 respuestas ciudadanas, resoluciones, vistas de seguimiento y reprogramación controlada.

Una DB nueva crea v1 y atraviesa la misma cadena hasta v11. El esquema preserva resultados y asociaciones históricas; reprogramación solo libera reserva bajo condiciones del trigger. La suite verifica fixtures de escritorio, no bases de dispositivos.

**Fuentes:** Services/EcoRutaDatabase.cs, EcoRutaDatabase.Recolectores.cs, .Ejecucion.cs, .Seguimiento.cs; Models/*.cs.
