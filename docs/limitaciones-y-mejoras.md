# Limitaciones y mejoras futuras

## Limitaciones verificadas

- SQLite/SecureStorage locales por instalación; no existe servidor, sincronización ni notificación remota.
- Catálogo basado en ONE División Territorial 2021, con fecha de corte fuente declarada 2021-06-30; no se actualiza automáticamente.
- El JSON declara CC BY-NC 4.0 para publicación ONE, pero metadatos de las capas geoespaciales citadas indican licencia no especificada. La autorización para redistribuir este extracto/capas requiere revisión institucional antes de publicación.
- Geoapify, GPS, teselas y apps externas dependen de permiso, Internet, disponibilidad, cuota y términos.
- Clave cliente incluida en paquete móvil es extraíble; tratarla como pública, restringir y monitorear.
- Vecino más cercano/Haversine es heurístico y geodésico, no distancia vial ni óptimo garantizado.
- Peso proviene de estimaciones, no báscula; no prueba recogida/reciclaje.
- APK ARM64 autónomo instala pero bloquea en “Preparando el acceso”; diagnóstico y validación física pendientes.
- Build Debug candidato académico; no validación de tienda ni Release.
- No se encontró LICENSE que autorice redistribuir el proyecto EcoRuta RAEE.

## Mejoras futuras propuestas (no implementadas)

Backend autenticado y sincronización; estrategia de conflictos/retención; cifrado local evaluado; gestión de clave por ambientes; revisión de autorización del extracto territorial y actualización versionada; medición real del peso; integración de rutas viales con proveedor autorizado; UI tests/accesibilidad y pruebas en dispositivos modestos; auditoría de dependencias/licencias y canal Release firmado.

Estas propuestas no se implementan en esta documentación.
