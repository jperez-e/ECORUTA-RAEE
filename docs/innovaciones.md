# Innovaciones

## 1. Umbrales territoriales

**Problema:** ordenar la demanda manualmente no da criterio común para priorizar municipios. JornadaService filtra solicitudes pendientes, elegibles y no reservadas; considera territorio/ubicación. ConfiguracionJornadas persiste cantidad y peso. Disponibilidad se cumple por cantidad **o** peso; la selección y condiciones se revalidan en transacción.

**Ejemplo ilustrativo:** mínimo 3 solicitudes o 50 kg: 2 solicitudes/54 kg cumplen por peso; 2/40 kg no. Ejemplo, no dato real.

**Beneficios:** priorización municipal explicable. **Límites:** no modela horarios/capacidad vehicular ni sincronización. Responsables: JornadaService parciales, JornadaRecoleccionViewModel, DisponibilidadJornada, EcoRutaDatabase.

## 2. Vecino más cercano/Haversine

PlanificadorRutas ordena primero por fecha de registro, código case-insensitive e ID. Con coordenadas válidas inicia en primer candidato y elige sucesivamente el menor Haversine desde punto actual; radio medio 6371.0088 km; orden inicial resuelve empates. Si una coordenada no es válida, usa orden alternativo por antigüedad. Método, orden, distancias entre paradas y huella se persisten.

**Ejemplo:** A inicia; desde A se elige vecino más cercano; se repite desde el último. No garantiza minimizar distancia total.

**Beneficio:** orden reproducible y alternativa por antigüedad. **Límite:** Haversine es distancia geodésica, no carretera/tiempo; la heurística no garantiza óptimo global. Dispersión es máxima distancia por pares, no recorrido, y cálculo cuadrático O(n²).

Responsables: PlanificadorRutas, JornadaService, PlanificacionRuta, MapaJornadaPage y campos de ruta de Jornadas/JornadaSolicitudes.

## 3. Estadísticas/alertas

EstadisticasAmbientalesService agrega solicitudes únicas y peso estimado, pendientes persistidas, registros/unidades/peso de equipos, jornadas, asignaciones, intentos, resultados, respuestas, incidencias/resoluciones/reprogramaciones. Usa filtros territoriales; alertas reutilizan elegibilidad y umbrales de jornadas; históricos sin municipio se separan.

Una solicitud con dos registros de equipos sigue siendo una solicitud; unidades vienen de Cantidad. Una reprogramación puede tener varios intentos pero una solicitud única. El peso es estimado, no pesaje real.

**Beneficios:** distingue medidas que se solapan y permite análisis agregado. **Límites:** datos locales, no estadísticas oficiales ni certificación de reciclaje.

Responsables: EstadisticasAmbientalesService, EstadisticasViewModel/Page, DonaCategorias, JornadaService y modelos de métricas.
