# Seguridad y privacidad

## Autenticación local

Usuarios almacena hash, salt, iteraciones y versión, no contraseña en claro. Autenticacion usa PBKDF2-HMAC-SHA-256, 600.000 iteraciones, salida de 32 bytes y salt aleatorio de 24 bytes. La comparación es constant-time. El esquema requiere hash 32 bytes, salt de al menos 16 y versión de derivación 1. Se pausa el login 30 segundos tras cinco fallos consecutivos, estado mantenido en memoria.

No hay credenciales predeterminadas. El aprovisionamiento inicial verifica dentro de servicio/transacción que no exista gestor; ciudadano se registra y gestor crea recolectores.

## Sesiones

Al recordar sesión se genera token aleatorio de 32 bytes; SQLite conserva huella SHA-256, UsuarioId, vencimiento y revocación, no el token original. Vigencia configurada: 14 días. SecureStorage de MAUI guarda el token localmente. Restauración verifica huella, fecha, revocación y cuenta activa. Logout, desactivación/restablecimiento revocan sesiones según flujo.

## Autorización y aislamiento

Ciudadanos consultan/modifican datos propios. Gestor accede a operaciones administrativas globales. Recolector consulta jornadas asignadas a identidad autenticada vigente. AppShell/RutasCuenta filtran rutas, pero servicios y transacciones revalidan identidad, rol, estado activo, propiedad/asignación y estado operativo. Constraints/triggers SQLite refuerzan integridad.

Validaciones inline de interfaz no sustituyen validación de servicio ni constraints. Los registros históricos se protegen frente a borrados/modificaciones ordinarias.

## Privacidad y límites

Datos personales, contacto, direcciones, coordenadas, equipos y sesiones residen localmente. No hay sincronización, revocación remota ni base central. La protección física depende del dispositivo/SO y sus respaldos; no se documenta cifrado adicional de toda la DB.

No publicar dumps, datos personales, credenciales, tokens, keystores ni claves. .gitignore excluye DB locales y geoapify-key.txt; revisar historial Git previo a publicación.

La clave cliente Geoapify incluida en paquete móvil puede extraerse y no es un secreto. Aplicar restricciones/cuotas del proveedor y planificar rotación. Valor omitido aquí.

**Código:** Autenticacion.cs, Autenticacion.Perfil.cs, NavegacionCuenta.cs, RutasCuenta.cs y EcoRutaDatabase*.cs.
