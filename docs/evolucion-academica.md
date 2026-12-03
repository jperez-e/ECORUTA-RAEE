# Evolución académica y trazabilidad

Inspección de ramas/refs locales. Se citan los commits de punta y una selección de hitos verificables; las ramas previas no se modificaron.

| Unidad | Rama / commit observado | Evolución |
|---|---|---|
| 2 | Unidad-2 · f5af523 | Proyecto MAUI, pantallas iniciales y AppShell. En historial: 21497b1 y 420008d como pasos iniciales. |
| 3 | Unidad-3 · 97819d0 | Login/navegación por roles, entidades, formulario/listado, almacenamiento en memoria. c63e6b8 incorpora MVVM y validaciones inline. |
| 4 | Unidad-4 · dc5d6ea | Mejoras de UI/UX. |
| 5 | Unidad-5 · aaf5648 | CRUD, búsqueda, edición/eliminación y estilo. Hitos: f68a368, 27552a5, e2d586d (SQLite), f84032f (CRUD async), baa81ed (UNIQUE). |

## Unidad 6

Hitos cronológicos visibles en el historial:

- 76bbba2 jornadas por zona; 0923fb9 planificación de rutas; 153ce75 panel ambiental.
- 7d0e37b equipos integrados; 59dbaa2 búsqueda Geoapify; a2c5d30 mapa de jornada.
- e7ce495 perfiles; 986f216 autenticación/roles/sesiones; e5b53cd design system; 91bf474 navegación híbrida.
- b4b1c2a paginación; 63ae7fb catálogo territorial; 428c7a4 persistencia territorial/SQLite v7; 6a9d88b mapas nacionales; d180855 jornadas territoriales/rutas/SQLite v8; cadbaa8 estadísticas territoriales.
- 5c9f21b asignación/recolectores/SQLite v9; 9b6f0c4 ejecución/SQLite v10; b7041ca seguimiento y reprogramación/SQLite v11.
- 740193b rediseño integral; 2ae537351efba29561e13c9298e6c0a7e85a0c0a cierre de estabilidad funcional.

## Trazabilidad de requisitos

Formularios y navegación se originan en U2–U3; MVVM/validación inline en U3; CRUD persistente y UNIQUE en U5; catálogo, persistencia territorial, agrupación, rutas, dashboard, sesiones, asignación y ciclo de recogida se incorporan progresivamente en U6. El estado actual conserva tres roles y SQLite v11.

La documentación representa la evidencia Git existente, no una evaluación docente ni prueba que el APK autónomo esté aceptado. Referencias consultables: ramas Unidad-2, Unidad-3, Unidad-4, Unidad-5, Unidad-6 y git log; HEAD documentado: 2ae5373.
