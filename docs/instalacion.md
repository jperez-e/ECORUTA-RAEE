# Instalación y empaquetado

## Desarrollo

Windows, Visual Studio con workload .NET MAUI Android, SDK .NET 10, Android SDK/JDK compatibles y restauración NuGet. El proyecto usa net10.0-android y mínimo declarado Android API 21; el target real depende del toolchain instalado. No se fija SDK con global.json.

Abra ECORUTA-RAEE.slnx. Configure localmente Resources/Raw/Mapa/geoapify-key.txt, que está excluido de Git; no comparta el valor. Seleccione Debug y destino Android desde Visual Studio para compilar/ejecutar. Mapas/búsqueda requieren permisos, conectividad y cuota del proveedor.

## Mapas

Leaflet 1.9.4, HTML/JS/CSS locales en Resources/Raw/Mapa. OpenStreetMap tiene atribución en los mapas. Geoapify se utiliza para servicios configurados y requiere una clave de cliente/Internet. GPS depende del permiso concedido. Leaflet local no implica que las teselas estén disponibles sin conexión.

## APK autónomo y bloqueo conocido

En 6.6F se generó Debug android-arm64, formato APK, con EmbedAssembliesIntoApk=true, AndroidUseAssemblyStore=true y Fast Deployment desactivado. Se inspeccionaron ensamblados y bibliotecas nativas. El comando, hash y comprobaciones exactas están en Verificacion-APK.json/Informe-Empaquetado.md de la entrega externa, no se asumen aquí.

**Problema conocido:** APK independiente instala, pero queda en “Preparando el acceso”. No está resuelto por compilación ni pruebas escritorio. La ejecución desde Visual Studio fue reportada funcional. Aceptación física pendiente.

## Actualizar y conservar datos

Si Android ofrece actualizar, instale en sitio con el mismo application ID/certificado; normalmente conserva el sandbox y SQLite local. No desinstale como primer recurso: desinstalar suele borrar datos privados. Ante incompatibilidad de firma/version, cancele y diagnostique sin borrar. Instalación nueva crea base local y configura primer gestor, sin credenciales predeterminadas.

La clave cartográfica dentro de APK puede extraerse. No incluya datos de pruebas, cuentas ni sesiones en artefactos.
