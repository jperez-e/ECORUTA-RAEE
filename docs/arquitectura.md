# Arquitectura

La solución MAUI se organiza en Models, Views, ViewModels, Services, Resources y Platforms. Conviven vistas XAML y C#. CommunityToolkit.Mvvm da soporte a propiedades observables y comandos.

~~~mermaid
flowchart LR
 U[Usuario] --> V[Views MAUI]
 V <--> VM[ViewModels]
 V --> N[AppShell / NavegacionCuenta]
 VM --> S[Services]
 N --> A[Autenticacion]
 S --> A
 S --> D[EcoRutaDatabase]
 D --> DB[(SQLite local v11)]
 S --> T[Catalogo territorial]
 S --> R[PlanificadorRutas]
 S --> G[Geoapify]
 V --> W[WebView Leaflet]
 W --> O[OpenStreetMap]
~~~

- **Models:** entidades SQLite y tipos de dominio/resumen; propiedades visuales no persistidas usan Ignore.
- **Views:** presentación, bindings, navegación, ciclo de vida cartográfico y acciones de plataforma.
- **ViewModels:** estado, comandos, validación inline y coordinación asíncrona con servicios.
- **Services:** autorización, CRUD, consultas, territorio, jornadas, ejecución, estadísticas y seguimiento.
- **Resources:** estilos, iconos, Manrope, catálogo JSON y Leaflet local.
- **Platforms:** arranque/handlers específicos; Android mantiene MainActivity y renderer Shell.
- **Tests:** ejecutable escritorio que incluye fuentes seleccionadas de Models/Services/ViewModels, no UI testing Android.

## MVVM, DI y ciclo de vida

Vista → ViewModel → servicio → SQLite; los servicios revalidan identidad/rol/estado y transaccionan cambios sensibles. No toda vista es MVVM puro: code-behind adapta mapas y ciclo de vida.

MauiProgram configura UseMauiApp, Manrope, logging Debug y handler Android. Los servicios principales exponen Instancia estática; no existe registro general de servicios de dominio en IServiceCollection. Algunas vistas instancian sus ViewModels.

EcoRutaDatabase usa Lazy, SQLiteAsyncConnection y SemaphoreSlim para inicialización. Carga catálogo y migra bajo transacción; activa/verifica foreign_keys al abrir conexión.

## Navegación

App.CreateWindow empieza en NavigationPage(LoginPage). NavegacionCuenta decide configuración de primer gestor, login o AppShell por rol. Shell conserva Flyout/tabs inferiores. RutasCuenta y AppShell verifican perfil para navegar; los servicios aplican autorización de datos aparte.

~~~mermaid
sequenceDiagram
 actor U as Usuario
 participant L as Login
 participant N as NavegacionCuenta
 participant A as Autenticacion
 participant D as Database
 participant H as Shell
 participant VM as ViewModel
 participant S as Servicio
 U->>L: abrir
 L->>N: preparar/restaurar
 N->>D: inicializar SQLite
 N->>A: gestor/sesión
 alt primer inicio
  A-->>U: configurar gestor
 else sin sesión
  A-->>U: login
 else autenticado
  N->>H: Shell de rol
  U->>VM: comando
  VM->>S: operación async
  S->>D: transacción autorizada
  D-->>S: resultado
  S-->>VM: modelos
  VM-->>U: vista actualizada
 end
~~~

Referencias: MauiProgram, App, AppShell, NavegacionCuenta, EcoRutaDatabase y Autenticacion. No hay backend ni sincronización.
