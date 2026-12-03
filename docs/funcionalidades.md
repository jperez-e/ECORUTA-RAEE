# Funcionalidades por rol

## Gestor
Administra solicitudes y equipos globales; consulta territorios y grupos elegibles; configura umbrales; selecciona candidatas, fecha y recolector activo; programa/reasigna con historial; consulta mapa, orden y resultados; revisa estadísticas, incidencias e inconformidades; registra resoluciones justificadas/reprogramación autorizada.

## Ciudadano
Registro y login local; crea/edita solicitudes propias; registra equipos, cantidades y pesos estimados; selecciona territorio y punto opcional; consulta programación/responsable/seguimiento; confirma recogida o reporta inconformidad del intento vigente.

## Recolector
Consulta solo jornadas asignadas a su identidad activa; ve paradas/orden guardado; abre Google Maps con coordenadas reales, marcador telefónico, WhatsApp con texto preparado o mapa interno; inicia/finaliza y registra resultados/incidencias permitidos; consulta historial. Abrir apps externas no registra recogida.

## Ciclo

~~~mermaid
stateDiagram-v2
 [*] --> Pendiente: solicitud registrada
 Pendiente --> Programada: gestor programa/asigna
 Programada --> En_recoleccion: recolector inicia
 En_recoleccion --> Recogida_pendiente: recoge y registra
 En_recoleccion --> Incidencia: registra motivo
 Recogida_pendiente --> Completada: propietario confirma
 Recogida_pendiente --> En_revision: inconformidad ciudadana
 Incidencia --> En_revision: revisión
 En_revision --> Pendiente_reprogramacion: gestor autoriza
 Pendiente_reprogramacion --> Programada: nuevo intento
 En_revision --> Cerrada_sin_confirmacion: cierre justificado
~~~

Estado de jornada (Programada/En curso/Finalizada/Cancelada) no es estado de solicitud/intento. Finalizar jornada no confirma entrega; incidencia atendida no equivale a recogida. No se crean respuestas ficticias para registros históricos sin propietario.
