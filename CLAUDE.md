# NEXO ERP — Guía de Contexto para Claude

Este archivo es la fuente principal de contexto del proyecto. Léelo antes de cualquier tarea.

**Otros documentos**: `docs/architecture.md` (mapa técnico de los 19 módulos y sus endpoints), `docs/database.md` (esquema completo de BD tabla por tabla), `docs/AUDITORIA_2026.md` (evaluación crítica: qué falta, qué mejorar, prioridades — leer antes de proponer un módulo nuevo o un cambio grande, para no repetir un hallazgo ya identificado). `docs/session-summary.md` es histórico/superado, no consultar como fuente de verdad.

## Índice — dónde buscar cada cosa (para no releer el archivo completo)

**Fundamentos** (rara vez cambian, leer una sola vez): [1](#1-descripción-general) Descripción · [2](#2-arquitectura-general) Arquitectura · [3](#3-stack-tecnológico) Stack · [4](#4-estructura-de-carpetas) Carpetas · [5](#5-convenciones-de-nombres) Nombres · [6](#6-patrones-de-diseño) Patrones de diseño · [7](#7-flujo-de-autenticación) Auth · [8](#8-organización-de-la-api) API · [9](#9-organización-del-frontend) Frontend · [10](#10-paleta-de-colores--tema-morado--gris-moderno-rediseño-agosto-2026) Colores/Tema · [11](#11-convenciones-sql) SQL · [12](#12-convenciones-blazor) Blazor · [13](#13-reglas-que-nunca-deben-romperse) **Reglas que nunca deben romperse** · [17](#17-cómo-agregar-un-nuevo-módulo) Cómo agregar un módulo nuevo

**Operación** (cómo correr/compilar/publicar): [14](#14-cómo-ejecutar-el-proyecto) Ejecutar · [15](#15-cómo-compilar) Compilar · [16](#16-cómo-publicar) Publicar · [18](#18-nexosyncagent--integración-con-visions) NexoSyncAgent/Visions · [22](#22-limpieza-completa-tras-tocar-nexoapinexoweb--cache-de-imágenes--hot-reload-vs-reinicio-real-agosto-2026) Limpieza/rebuild/procesos huérfanos

**Antes de tocar código — bugs ya resueltos, no los repitas**: [20](#20-lecciones-aprendidas--bugs-recurrentes-leer-antes-de-tocar-código-similar) Lecciones aprendidas (⚠️ **20.30 Dapper+ValueTuple** es el más repetido — verificar siempre antes de un `Query*Async<T>` nuevo) · [29](#29-bugs-reales-reportados-por-el-usuario-y-corregidos-agosto-2026) Bugs reales de UX (ShowAsync no espera cierre de diálogo, topbar tapando contenido, decimales)

**Módulos por fase de construcción** (qué existe, qué se decidió y por qué): [23](#23-expansión-a-erpcrm-completo--fases-1-y-2-agosto-2026) RRHH+CRM v1, Planificación · [24](#24-bi--logística-tms--gestión-de-proyectos-agosto-2026) BI, Logística, Proyectos v1 · [25](#25-crm-v2-nivel-profesional-agosto-2026) CRM v2 · [26](#26-rrhh-v2--planificación-v2-nivel-profesional-agosto-2026) RRHH v2 + Planificación v2 · [27](#27-sidebar-con-submenús-flotantes-flyout--favoritos-agosto-2026) Sidebar/Favoritos (⚠️ ver 27.2, el flyout se REVIRTIÓ a acordeón) · [28](#28-proyectos-v2-nivel-profesional-el-último-módulo-pendiente-agosto-2026) Proyectos v2 · [30](#30-facturación-agosto-2026--módulo-nuevo-tipo-guardado) Facturación

**Pendientes / próximos pasos**: [19](#19-pendientes-conocidos-phase-3) Pendientes conocidos · `docs/AUDITORIA_2026.md` sección "Roadmap sugerido" (más completo y priorizado que la sección 19 de este archivo)

**Octubre 2026**: [42](#42-combos-visions-sync--fix-bajas-inventario-octubre-2026) Combos Visions sync + Fix bajas (SP FIFO lotes + UI stock por bodega) — patch SQL pendiente en producción · [46](#46-auditoría-y-fix-horario-y-asistencia-octubre-2026) Auditoría Asistencia (11 bugs) · [47](#47-subproductos-anclados-a-orden-de-producción-octubre-2026) Subproductos en OP (tablas+SP+API) — patch SQL pendiente en producción · [50](#50-pdf-de-facturas-y-órdenes-de-compra-octubre-2026) PDF Facturas+OC (QuestPDF, sin cambios BD) · [51](#51-cuadrar-horario-octubre-2026) Cuadrar Horario (plantillas + restricciones + generador + PDF/Excel) — SQL pendiente · [52](#52-nexovisions-tipdoctipomovimieto--limpieza-de-menú-octubre-2026) TipDoc/TipoMov VISIONS + limpieza menú · [53](#53-grupos-base-de-conocimiento-octubre-2026) Grupos Base de Conocimiento — SQL pendiente en prod · [54](#54-devoluciones-octubre-2026) Devoluciones (CLIENTE/PROVEEDOR, stock+kardex) · [55](#55-bugs-corregidos-oct-2026--barras--comisiones) Bugs: Barras XML + Comisiones 500 — SQL pendiente en prod · [56](#56-mejoras-base-de-conocimiento-imágenes--excerpt--búsqueda-oct-2026) Base Conocimiento: proxy imágenes + thumbnails + búsqueda en contenido · [57](#57-fixes-reportes--canal-visions--estado-facturas-oct-2026) Fixes Reportes: CanalPrincipal Visions, chip "Pag. Visions", Excel+PDF con fechas, títulos dark mode — **patch SQL cotizaciones ejecutado en prod** · [58](#58-fix-doble-descuento-entregafactura-oct-2026) Fix ENTREGA+FACTURA doble stock — **patch SQL pendiente en prod**

---

## 1. Descripción General

**NEXO ERP** es un sistema ERP industrial orientado a la gestión de producción multi-planta. Controla el ciclo completo: planificación → producción → inventario → compras, con integración al sistema externo de punto de venta **Visions**.

### Objetivo del sistema

Digitalizar y auditar el flujo de producción en múltiples centros de costo (plantas/bodegas), manteniendo trazabilidad completa de materiales, costos, lotes y movimientos de inventario.

---

## 2. Arquitectura General

```
SQL Server (NEXO_ERP)
        ↕ Dapper / SQL raw
    NexoApi (.NET 10 Web API)
        ↕ HTTP + JWT Bearer
    NexoWeb (Blazor Server .NET 10)
        ↕ SignalR (Blazor Server circuit)
       Navegador del usuario

    NexoSyncAgent (.NET 10 Worker Service)
        ↕ X-Api-Key / HTTP
       NexoApi  ←→  Visions ERP (externo)
```

Tres proyectos en `C:\Produccion\`:

| Proyecto | Puerto dev | Descripción |
|---|---|---|
| `NexoApi` | https://localhost:7144 | REST API, toda la lógica de negocio y acceso a datos |
| `NexoWeb` | https://localhost:7089 | Blazor Server, UI interactiva |
| `NexoSyncAgent` | Worker (sin HTTP expuesto) | Agente de sincronización con Visions |

### Arquitectura multi-tenant (producción)

En producción la API es **una sola instancia** que sirve a todos los clientes. La BD de cada cliente se resuelve por subdominio:

```
vecco.insumar.com.co  →  Host: vecco.insumar.com.co
                         TenantMiddleware extrae "vecco"
                         Consulta admin_services (45.171.180.181):
                           Companie_Services WHERE service_id=13 AND subdomain_name='vecco'
                         Resuelve conexion → BD "vecco" en 45.171.180.181
                         IDbConnectionFactory ya conecta al "vecco" de ese request
```

**Archivos clave del multi-tenant:**
| Archivo | Rol |
|---|---|
| `Common/Data/TenantConnectionService.cs` | Singleton. Consulta `admin_services`, cachea `subdomain → connStr` |
| `Common/Middleware/TenantMiddleware.cs` | Extrae subdominio, resuelve connStr, la guarda en `HttpContext.Items` |
| `Common/Data/TenantSqlConnectionFactory.cs` | Lee de `HttpContext.Items`, crea `SqlConnection`. Dev: usa `NexoDb` local |

**Constantes importantes:**
- `NexoServiceId = 13` en `TenantConnectionService` (id del servicio NEXO en `admin_services`)
- `AdminDb` connection string: `Server=45.171.180.181;Database=admin_services;User Id=protected_sas;...`
- En desarrollo (`localhost`): sigue usando `NexoDb` local de `appsettings.json` — sin cambios en el flujo de dev

**NexoSyncAgent:** no conecta directo a NEXO, llama a la API via HTTP. Su `NexoApi:BaseUrl` ya contiene el subdominio del cliente (`https://vecco.insumar.com.co`). El agente no necesita cambios para multi-tenant.

---

## 3. Stack Tecnológico

### NexoApi
- **.NET 10** (ASP.NET Core Web API)
- **Dapper 2.1.79** — acceso a datos, SQL raw, sin ORM
- **Microsoft.Data.SqlClient 7.0.2** — driver SQL Server
- **JWT Bearer** — autenticación de usuarios (`Microsoft.AspNetCore.Authentication.JwtBearer`)
- **ApiKey custom scheme** — autenticación del agente sync (`ApiKeyAuthenticationHandler`)
- **Swashbuckle / OpenAPI** — Swagger en desarrollo
- No hay Entity Framework. No hay LINQ-to-SQL.

### NexoWeb
- **.NET 10** (Blazor Server — render interactivo en servidor)
- **MudBlazor 7.15.0** — componentes visuales (tablas, formularios, diálogos)
- **ProtectedSessionStorage** — sesión cifrada en el navegador (no cookies planas)
- No hay JavaScript propio significativo; solo interop mínimo de MudBlazor

### Base de datos
- **SQL Server** — instancia `DESKTOP-V83PQ7M\JONATHAN`, base `NEXO_ERP`
- **Autenticación Windows** (`Trusted_Connection=true`)
- Esquemas separados por dominio (ver sección 7)

---

## 4. Estructura de Carpetas

```
C:\Produccion\
├── NexoApi\
│   ├── Common\
│   │   ├── Data\           ← IDbConnectionFactory, SqlConnectionFactory
│   │   ├── Middleware\     ← ExceptionHandlingMiddleware (manejo central de errores)
│   │   └── Security\      ← IJwtService, JwtService, PasswordHasher, ApiKeyAuthenticationHandler
│   ├── Features\           ← Un directorio por módulo de negocio
│   │   ├── Auth\           ← Login, registro primer admin, gestión de usuarios
│   │   ├── Catalogo\       ← Artículos, Bodegas, CC, Clientes, Proveedores, Centros de Trabajo
│   │   ├── Compras\        ← Órdenes de compra
│   │   ├── Dashboard\      ← KPIs y gráficas
│   │   ├── Integracion\    ← Eventos entrantes/salientes con Visions
│   │   ├── Inventario\     ← Stock, bajas, kardex
│   │   ├── Notificaciones\ ← Resumen agregado para la campana del topbar
│   │   ├── Produccion\     ← Órdenes de producción, consumos, recetas BOM
│   │   ├── Recetas\        ← CRUD de recetas BOM
│   │   └── Traspasos\      ← Traspasos entre bodegas
│   ├── appsettings.json    ← Connection string + JWT config
│   └── Program.cs
│
├── NexoWeb\
│   ├── Common\
│   │   ├── ApiClient\      ← INexoApiClient, NexoApiClient (cliente HTTP tipado)
│   │   ├── Auth\           ← AuthStateService, CustomAuthStateProvider
│   │   └── Dtos\           ← DTOs espejo de NexoApi, por módulo
│   ├── Components\
│   │   ├── Layout\         ← MainLayout, AuthLayout, NavMenu, InicializadorSesion
│   │   ├── Shared\         ← MudMoneyField, MudHorasField (componentes de formulario reutilizables)
│   │   ├── Pages\
│   │   │   ├── Admin\      ← Usuarios (CRUD)
│   │   │   ├── Auth\       ← Login
│   │   │   ├── Catalogo\   ← Artículos, Bodegas, CC, Centros de Trabajo, Clientes, Proveedores
│   │   │   ├── Compras\    ← Órdenes de compra
│   │   │   ├── Dashboard\  ← Dashboard con gráficas (filtros por rango de fecha, no por "dias")
│   │   │   ├── Inventario\ ← Stock, Bajas, Kardex, Ajuste de Inventario
│   │   │   ├── Produccion\ ← Órdenes (crear/editar/cancelar), Recetas, Ajuste de consumo
│   │   │   └── Traspasos\  ← Lista y recepción de traspasos
│   │   ├── NexoTheme.cs    ← Paleta visual centralizada (MudTheme)
│   │   └── _Imports.razor
│   ├── appsettings.json    ← BaseUrl de NexoApi
│   └── Program.cs
│
├── NexoSyncAgent\          ← Worker Service de sincronización con Visions
├── ScriptsSQL\             ← Scripts SQL completos y por proceso
│   └── ScriptsCompletos\
│       └── sqlportablenexo.sql   ← Script maestro portable (re-ejecutable)
└── docs\                   ← Documentación técnica
    ├── architecture.md
    ├── database.md
    └── session-summary.md
```

---

## 5. Convenciones de Nombres

### C# / API
- Clases de servicio: `{Entidad}Service` implementando `I{Entidad}Service`
- Controladores: `{Modulo}Controller` con `[Route("api/{modulo}")]`
- DTOs: `record` positional — `{Accion}{Entidad}Request`, `{Entidad}Item`, `{Entidad}Resumen`
- Métodos de servicio: verbos en español — `ListarAsync`, `CrearAsync`, `ObtenerAsync`, `ActualizarAsync`, `EliminarAsync`

### Blazor
- Páginas: `{Nombre}.razor` con `@page "/ruta"` y `@attribute [Authorize(Roles="...")]`
- Diálogos: `{Nombre}Dialog.razor` — siempre usan `[CascadingParameter] MudDialogInstance`
- Variables de estado: prefijo `_` en minúscula (`_cargando`, `_errorCarga`, `_lista`)

### SQL
- Objetos: PascalCase, sin espacios
- Esquemas: PascalCase (excepto `catalogo` — minúscula, por compatibilidad legacy)
- SPs: `sp_{Verbo}{Entidad}` en PascalCase
- Vistas: `vw_{Descripcion}` en PascalCase
- Funciones: `fn_{Descripcion}` en camelCase

---

## 6. Patrones de Diseño

### API — Patrón de servicio

```csharp
// 1. Interface en el mismo archivo que la implementación
public interface IInventarioService
{
    Task<IEnumerable<StockConsolidadoItem>> ConsultarStockAsync(...);
}

// 2. Implementación usa IDbConnectionFactory (Singleton)
public class InventarioService : IInventarioService
{
    private readonly IDbConnectionFactory _db;
    public InventarioService(IDbConnectionFactory db) { _db = db; }

    public async Task<IEnumerable<StockConsolidadoItem>> ConsultarStockAsync(...)
    {
        using var connection = _db.CreateConnection();
        const string sql = @"SELECT ... FROM ...";
        return await connection.QueryAsync<StockConsolidadoItem>(sql, new { ... });
    }
}
```

### API — Stored procedures

```csharp
var parametros = new DynamicParameters();
parametros.Add("OrdenProduccionID", id);
parametros.Add("UsuarioID", usuarioId);
await connection.ExecuteAsync("Produccion.sp_LiberarOrdenProduccion",
    parametros, commandType: CommandType.StoredProcedure);
```

### API — Extracción del UsuarioID del JWT

```csharp
// En el controlador:
var usuarioId = int.Parse(User.FindFirst("sub")?.Value ?? "0");
```

### Web — Patrón de página

```razor
@page "/modulo/pantalla"
@attribute [Authorize(Roles = "Administrador,SupervisorPlanta")]
@inject INexoApiClient ApiClient
@inject ISnackbar Snackbar

@code {
    private bool _cargando = true;
    private string? _errorCarga;
    private List<MiDto> _lista = new();

    protected override async Task OnInitializedAsync()
    {
        try
        {
            _lista = await ApiClient.GetAsync<List<MiDto>>("api/modulo/ruta") ?? new();
        }
        catch (Exception ex)
        {
            _errorCarga = ex.Message;
        }
        finally
        {
            _cargando = false;
        }
    }
}
```

### Web — Patrón de diálogo

```razor
@code {
    [CascadingParameter] private MudDialogInstance MudDialog { get; set; } = default!;
    [Parameter] public MiDto? Entidad { get; set; }  // null = crear, !null = editar

    private void Confirmar() => MudDialog.Close(DialogResult.Ok(resultado));
    private void Cancelar() => MudDialog.Cancel();
}
```

### Web — Invocar un diálogo

```csharp
var options = new DialogOptions { MaxWidth = MaxWidth.Small, FullWidth = true };
var dialog = await DialogService.ShowAsync<MiDialog>("Título", parametros, options);
var result = await dialog.Result;
if (result is { Canceled: false })
{
    var dato = (MiDto)result.Data!;
    // usar dato
}
```

### Web — Confirmación antes de acción destructiva

```csharp
var confirmar = await DialogService.ShowMessageBox(
    "Confirmar Acción",
    "¿Está seguro de que desea proceder? Esta acción es irreversible.",
    yesText: "Sí, proceder", cancelText: "Cancelar");

if (confirmar != true) return;
```

### Web — ApiClient

El `NexoApiClient` es el único punto de acceso a la API. No hacer `HttpClient` directamente en componentes.

```csharp
// GET
var lista = await ApiClient.GetAsync<List<MiDto>>("api/modulo/ruta");

// POST con respuesta
var creado = await ApiClient.PostAsync<CrearRequest, MiDto>("api/modulo", request);

// POST sin respuesta
await ApiClient.PostAsync("api/modulo/accion");

// PUT
await ApiClient.PutAsync<ActualizarRequest, MiDto>("api/modulo/{id}", request);

// PATCH
await ApiClient.PatchAsync<PatchRequest, object?>("api/modulo/{id}", request);

// DELETE
await ApiClient.DeleteAsync("api/modulo/{id}");
```

---

## 7. Flujo de Autenticación

### Login

```
Usuario → POST /api/auth/login
        ← { accessToken (JWT 60 min), refreshToken (7 días), rol, centroCostoId }
        → AuthStateService.IniciarSesionAsync()   [guarda en ProtectedSessionStorage]
        → CustomAuthStateProvider notifica cambio
        → NavMenu / AuthorizeView se actualiza
```

### JWT Claims
- `sub` → UsuarioID
- `unique_name` → Username
- `role` → Nombre del rol
- `CentroCostoId` → ID del centro de costo asignado (puede ser null)

### Roles del sistema

Roles canonicos (unicos que existen en instalaciones base):

| Rol | Acceso general |
|---|---|
| `Administracion` | Acceso total. Gestion de usuarios, roles, configuracion, integracion Visions. |
| `Jefes` | Produccion (liberar/iniciar/cerrar OPs), RRHH supervision, CRM completo, inventario. |
| `Empleados` | Operacion diaria: facturas, despachos, traspasos, ordenes de compra, kiosco RRHH. |
| `Subempleados` | Acceso reducido; solo lectura en la mayoria de modulos. |

**Roles opcionales (en codigo, NO creados por defecto):**
`RRHH`, `Ventas`, `Produccion` aparecen en `[Authorize(Roles="...")]` de ComisionesController
y OrdenesProduccionController. Si se crean en Seguridad.Roles y se asignan, activan esos endpoints.

**Regla para nuevos roles:** arrancan con todos los modulos ocultos (Visible=0).
El administrador activa explicitamente los modulos que necesita (ver SeguridadService.CrearRolAsync).

### Sistema de permisos granulares (Fases 2 y 3, nov 2026)

**Tablas:**
- `Seguridad.PermisosAccion (PermisoAccionID, ModuloID, RolID, Accion)` — restriccion opt-in por accion
- `Seguridad.PermisosAccionUsuario (PermisoAccionUsuarioID, ModuloID, UsuarioID, Accion, Permitido)` — override por usuario
- `Seguridad.AuditoriaPermisos (AuditoriaID, UsuarioID, Accion, EntidadTipo, EntidadID, Detalle, IP, FechaHora)` — log de cambios

**Logica de acciones (default-allow opt-in):**
- Si un modulo NO tiene filas en `PermisosAccion` para el rol: todas las acciones estan permitidas (default allow).
- Si tiene al menos una fila: solo las acciones listadas son permitidas para ese rol.
- Override de usuario (`PermisosAccionUsuario`) tiene prioridad sobre la config del rol.
- Helper inyectable: `IAccionesAuthService.TieneAccionAsync(ClaimsPrincipal, moduloCodigo, accion)`.

**Plantillas predefinidas (estaticas en SeguridadService):**
`comercial`, `bodega`, `produccion_op`, `solo_lectura`

**Endpoints Phase 3:**
- `GET api/seguridad/auditoria?rolId=&usuarioId=&top=` — historial de cambios
- `GET api/seguridad/usuarios/{id}/permisos-efectivos` — vista combinada de visibilidad+acciones por usuario
- `GET api/seguridad/plantillas` — lista plantillas disponibles
- `POST api/seguridad/roles/{id}/aplicar-plantilla` — aplica plantilla (body: `{ plantillaId }`)

**UI:** `GestionRoles.razor` tiene 3 tabs: Roles, Override por usuario (con boton "Permisos efectivos"), Auditoria.
Dialogs: `ConfigModulosRolDialog`, `ConfigAccionesRolDialog`, `PermisosEfectivosDialog`.
Al crear un rol desde `CrearEditarRolDialog`, se puede elegir una plantilla que se aplica automaticamente.

**[Implementado] Gaps de seguridad adicionales (nov 2026):**

*Gap A — Ghost roles eliminados:* `ComisionesController` y `OrdenesProduccionController` ya no usan roles fantasma (`RRHH`, `Ventas`, `Produccion`). Mapeo: `RRHH/Ventas → Jefes/Empleados`, `Produccion → Jefes`.

*Gap C — Attribute `[RequiereAccion]`:* `NexoApi/Common/Security/RequiereAccionAttribute.cs` — `TypeFilterAttribute` que resuelve `IAccionesAuthService` via DI. Aplicado en:
- `OrdenesProduccionController.Crear` → `("PRODUCCION.ORDENES","Crear")`
- `OrdenesProduccionController.Actualizar` → `("PRODUCCION.ORDENES","Editar")`
- `LogisticaController.CrearDespacho` → `("OPERACIONES.DESPACHOS","Crear")`
- `LogisticaController.ConfirmarEntrega` → `("OPERACIONES.DESPACHOS","Aprobar")`
- `LogisticaController.AnularDespacho` → `("OPERACIONES.DESPACHOS","Eliminar")`

*Gap F — Invalidacion de JWT obsoletos:* Tabla `Seguridad.TokenVersiones (UsuarioID PK, Version INT, FechaActualizacion DATETIME2)`. Claim `tv` en el JWT. `TokenVersionMiddleware` valida el claim contra DB (cache 30 s). `ITokenVersionService` / `TokenVersionService` en `NexoApi/Common/Security/`. Cuando admin cambia permisos de rol/usuario, `SeguridadService` llama `IncrementarPorRolAsync`/`IncrementarAsync` → tokens anteriores quedan inválidos en ≤30 s. JWT sin claim `tv` (tokens viejos) siguen funcionando hasta su expiración natural (retrocompat).

**SQL pendiente de ejecutar en producción:**
```sql
-- Solo si aún no se ejecutó la migration de AuditoriaPermisos: ejecutar primero esa parte.
-- Luego ejecutar el bloque de TokenVersiones al final de nexosql_compat2016.sql.
```

### Primer usuario

```
POST /api/auth/registrar
Body: { nombres, apellidos, email, username, password, rolID, centroCostoID }
```

Solo funciona si no existe ningún usuario en la BD. Luego queda deshabilitado.

Credenciales actuales del entorno de desarrollo: `admin` / `Admin123!`

---

## 8. Organización de la API

### Endpoints por módulo

| Prefijo | Controlador | Descripción |
|---|---|---|
| `/api/auth` | `AuthController` | Login, registro, gestión de usuarios, `/perfil` y `/perfil/foto` (self-service: nombre y foto propios, cualquier rol) |
| `/api/catalogo` | `ArticulosController`, `BodegasController`, `CentroCostoController`, `ClientesYCentrosTrabajoController` | CRUD de catálogos maestros. `articulos/{id}/imagen` (GET anónimo, PUT/DELETE Admin+SupervisorPlanta) para la imagen opcional del artículo |
| `/api/configuracion` | `ConfiguracionController` | `GET empresa` (todos), `PUT empresa` / `PUT` / `DELETE empresa/logo` (solo Administrador) — nombre y logo globales del sidebar |
| `/api/produccion/ordenes` | `OrdenesProduccionController` | CRUD + ciclo de vida de OPs |
| `/api/produccion/recetas` | `RecetasController` | CRUD de recetas BOM |
| `/api/inventario` | `InventarioController` | Stock, bajas, kardex |
| `/api/inventario/traspasos` | `TraspasosController` | Traspasos entre bodegas |
| `/api/compras` | `OrdenesCompraController` | Órdenes de compra |
| `/api/dashboard` | `DashboardController` | KPIs y series de datos |
| `/api/notificaciones` | `NotificacionesController` | Resumen agregado (sin stock, bajo stock, producción en proceso) para la campana del topbar |
| `/api/busqueda` | `BusquedaController` | Búsqueda global de la barra superior (artículos, clientes, proveedores, centros de costo, bodegas, OP, OC), filtrada por rol |
| `/api/preferencias` | `PreferenciasController` | Preferencias personales por usuario (tema oscuro, vista lista/tarjetas por pantalla) — `GET` trae todas, `PUT /{clave}` crea o actualiza una |
| `/api/integracion` | `IntegracionController` | Eventos con Visions (para NexoSyncAgent) |

### Manejo de errores — ExceptionHandlingMiddleware

Los errores SQL de regla de negocio (rango 50000–59999) se mapean automáticamente:

| Número SQL | HTTP Status | Casos |
|---|---|---|
| 51020 | 404 Not Found | Registro no encontrado |
| 51001, 51002, 51010, 51011, 51030, 52001, 53000, 53010 | 409 Conflict | Estado inválido, transición no permitida |
| Resto 50000–59999 | 400 Bad Request | Validación de negocio |
| 2627, 2601 | 409 Conflict | Violación UNIQUE |
| 547 | 400 Bad Request | Violación FK |
| `KeyNotFoundException` | 404 Not Found | Registro no encontrado (en servicios) |

La respuesta siempre es `{ "error": "mensaje legible" }`.

---

## 9. Organización del Frontend

### Layouts

- `AuthLayout` → solo para `/login`. Fondo oscuro con imagen hero.
- `MainLayout` → todas las demás rutas. AppBar + Drawer + contenido.
- `InicializadorSesion` → componente que recupera la sesión de `ProtectedSessionStorage` al inicio del circuito.

### Rutas registradas

| Ruta | Componente | Roles |
|---|---|---|
| `/` | `Dashboard.razor` | Admin, SupervisorPlanta, Bodeguero |
| `/produccion/ordenes` | `ListaOrdenes.razor` | Admin, SupervisorPlanta, Operario |
| `/produccion/ordenes/crear` | `CrearOrden.razor` (modo crear) | Admin, SupervisorPlanta |
| `/produccion/ordenes/{id}/editar` | `CrearOrden.razor` (modo editar — misma pagina, `@page` doble) | Admin, SupervisorPlanta |
| `/produccion/recetas` | `Recetas.razor` | Admin, SupervisorPlanta |
| `/produccion/recetas/crear` | `CrearReceta.razor` (modo crear) | Admin, SupervisorPlanta |
| `/produccion/recetas/{id}/nueva-version` | `CrearReceta.razor` (modo nueva version — misma pagina) | Admin, SupervisorPlanta |
| `/inventario/stock` | `ConsultaStock.razor` | Todos autenticados |
| `/inventario/kardex` | `ConsultaKardex.razor` | Admin, SupervisorPlanta, Bodeguero |
| `/inventario/bajas` | `RegistrarBaja.razor` | Admin, Bodeguero |
| `/inventario/ajustes` | `AjustarInventario.razor` — carga de stock inicial / correccion por conteo fisico | Admin, Bodeguero |
| `/inventario/traspasos` | `ListaTraspasos.razor` | Admin, Bodeguero |
| `/compras/ordenes` | `ListaOrdenesCompra.razor` — acepta `?articuloId=N` ([SupplyParameterFromQuery]) para abrir "Nueva Orden de Compra" con ese artículo precargado (usado por el chip "Requiere pedido" de Consulta de Stock) | Admin, Bodeguero |
| `/catalogo/articulos` | `Articulos.razor` — acepta `?texto=` ([SupplyParameterFromQuery]) precargado desde la búsqueda global | Admin, SupervisorPlanta |
| `/catalogo/centros-costo` | `CentrosCosto.razor` | Admin |
| `/catalogo/centros-trabajo` | `CentrosTrabajo.razor` — linea/maquina dentro de un Centro de Costo, con costo hora MOD/CIF | Admin |
| `/catalogo/bodegas` | `Bodegas.razor` | Admin |
| `/catalogo/clientes` | `Clientes.razor` | Admin |
| `/catalogo/proveedores` | `Proveedores.razor` | Admin |
| `/admin/usuarios` | `Usuarios.razor` | Admin |
| `/settings` | `Settings.razor` — preferencias personales (tema oscuro, vista de listados, mostrar ayuda) | Todos autenticados |
| `/settings/ayuda` | `Ayuda.razor` — flujo de trabajo (placeholder, el usuario agrega el diagrama después) + contacto por correo/WhatsApp reales de la empresa | Todos autenticados |

**Patrón "una página sirve para crear y editar"**: `CrearOrden.razor` y `CrearReceta.razor` registran **dos** `@page` (uno literal `/crear`, otro con parámetro `{id:int}/editar` o `/nueva-version`). El componente expone `[Parameter] public int? XxxId` y una propiedad `EsEdicion => XxxId.HasValue` que controla precarga de datos, textos y si hace POST o PUT/nueva versión. Seguir este patrón para no duplicar formularios grandes.

---

## 10. Paleta de Colores — Tema "Morado + Gris moderno" (rediseño agosto 2026)

Definida en `NexoWeb/Components/NexoTheme.cs` y aplicada en ambos layouts con `<MudThemeProvider Theme="NexoTheme.Theme" />`. Reemplazó al tema anterior "Grafito + Beige" (obsoleto, no usar como referencia).

| Elemento | Color | Hex |
|---|---|---|
| Fondo general | Gris muy claro | `#EDEFF5` (agosto 2026, antes `#F4F5F9` — se oscureció un poco junto con Superficie, ver abajo) |
| Superficie / tarjetas | Blanco roto (NO puro) | `#FAFBFD` (agosto 2026, antes `#FFFFFF` — el usuario lo vio "demasiado luminoso"; se ajustaron `NexoTheme.cs` Background/Surface/AppbarBackground Y `app.css` `--n-bg`/`--n-card` a la vez, deben moverse juntos) |
| AppBar (barra superior) | Casi negro (igual que el sidebar, desde agosto 2026) | `#13131F`, altura `76px` |
| Drawer/Sidebar | Casi negro | `#13131F` |
| Color primario (degradado, botones, activo en menú) | Morado | `#7C5CFF` → `#5A3BFF` (gradiente 135deg) |
| Texto principal | Casi negro | `#1A1C2E` |
| Texto secundario | Gris azulado | `#6B6B8A` |
| Bordes / líneas | Gris muy claro | `#E8E9EF` |
| Success / Warning / Error / Info | `#10B981` / `#F59E0B` / `#EF4444` / `#0EA5E9` | |

**Regla**: nunca sobreescribir el tema con CSS hardcodeado en los componentes. Usar siempre las variables de MudBlazor, las clases utilitarias en `wwwroot/app.css` (`.nexo-*`), o agregar propiedades en `NexoTheme.cs`.

**Excepción documentada**: `Components/Pages/Auth/Login.razor` y `Login.razor.css` mantienen su estructura visual completamente separada (login page tiene su propio AuthLayout).

### Arquitectura CSS — cómo funciona el sistema de estilos

**Tres capas en orden de carga:**
1. `MudBlazor.min.css` — base framework, NO tocar
2. `wwwroot/app.css` — estilos globales y overrides de tema. **Aplica sin rebuild** (solo recargar el navegador). Usa selectores con ID `#nexo-app-root` para ganar especificidad.
3. `NexoWeb.styles.css` — bundle compilado de todos los `*.razor.css`. **Requiere F5 en VS** para regenerarse.

**Regla de especificidad crítica:**
- `#nexo-app-root.nexo-tema-oscuro .mud-appbar` → especificidad `1,2,0` → **SIEMPRE GANA**
- `::deep .mud-appbar.nexo-topbar` (compilado de scoped CSS) → especificidad `0,2,0` → pierde

**Dónde hacer cada tipo de cambio:**
| Cambio | Archivo |
|---|---|
| Fondo de página (gradiente) | `app.css` §FONDO MODO OSCURO / §FONDO MODO CLARO |
| Glass topbar / sidebar | `app.css` §Glass TopBar y Sidebar |
| Colores de texto del topbar (modo claro) | `app.css` debajo del §Glass TopBar claro |
| Padding, height, estructura del topbar | `MainLayout.razor.css` |
| Nav links / estructura interna del sidebar | `MainLayout.razor.css` |
| Estilos de una página específica | `<Pagina>.razor.css` (requiere rebuild) |
| Variables de tema MudBlazor | `NexoTheme.cs` + variables en `app.css` §MODO OSCURO |

**Truco para el efecto glass visible:**
`backdrop-filter: blur()` solo es VISIBLE si hay algo colorido/diferente detrás del elemento. El gradiente de fondo **debe tener glows del lado izquierdo** para que el sidebar (que está a la izquierda) tenga algo que difuminar. Si el sidebar se ve "sólido" sin glass, revisar que los glows `at 0% 45%` y `at 18% 0%` estén en el gradiente de `app.css`.

### Sistema de Secciones de Formulario — `nexo-section` (agosto 2026)

Diseño unificado para todas las páginas completas de creación/edición. Definido globalmente en `app.css` §Sistema de Secciones de Formulario. Aplica sin rebuild (solo recargar navegador).

**Páginas ya migradas:** `CrearArticulo.razor`, `EditarArticulo.razor`, `CrearOrden.razor`, `CrearReceta.razor`

**Clases globales disponibles:**

| Clase | Propósito |
|---|---|
| `nexo-page-header` | Contenedor del encabezado de página (breadcrumb + título) |
| `nexo-page-header__breadcrumb` | Nav con links de migas de pan |
| `nexo-page-header__crumb-link` | Link de miga (morado, hover con opacity) |
| `nexo-page-header__crumb-sep` | Separador `›` entre migas |
| `nexo-page-header__crumb-cur` | Texto de la miga actual (sin link) |
| `nexo-page-header__body` | Flex row: título a la izquierda, acciones opcionales a la derecha |
| `nexo-page-header__title` | H1 del encabezado (1.65rem, 800, `--n-text-1`) |
| `nexo-page-header__sub` | Subtítulo descriptivo (0.875rem, `--n-text-3`) |
| `nexo-form-layout` | Columna con `gap:1.25rem` y `padding-bottom:5rem` (espacio para action bar) |
| `nexo-form-row-2` | Grid de 2 columnas (`1fr 1fr`, colapsa a 1 col bajo 900px) |
| `nexo-section` | Card con borde, sombra y hover |
| `nexo-section__header` | Header de la card (flex, acento morado izquierdo, `border-bottom`) |
| `nexo-section__icon` | Icono 2.4rem × 2.4rem (redondeado, fondo con opacidad del color del tema) |
| `nexo-section__title` | Título de la sección (0.95rem, 700) |
| `nexo-section__sub` | Subtítulo de la sección (0.78rem, `--n-text-3`) |
| `nexo-section__body` | Cuerpo de la card (`padding:1.4rem`) |
| `nexo-action-bar` | Barra fija en el bottom con blur (z-index 100) |
| `nexo-action-bar__inner` | Inner centrado (`max-width:1200px`), flex-end, gap |

**Patrón mínimo de una sección:**
```html
<div class="nexo-section mb-4">
    <div class="nexo-section__header">
        <div class="nexo-section__icon" style="background:rgba(124,92,255,0.10);">
            <MudIcon Icon="@Icons.Material.Filled.Info" Style="color:var(--n-purple); font-size:1.25rem;" />
        </div>
        <div>
            <div class="nexo-section__title">Título de sección</div>
            <div class="nexo-section__sub">Descripción opcional</div>
        </div>
    </div>
    <div class="nexo-section__body">
        <!-- contenido -->
    </div>
</div>
```

**Cuando la sección tiene un botón a la derecha del header**, agregar `style="justify-content:space-between;"` al `nexo-section__header` y envolver icono+texto en `<div class="d-flex align-center" style="gap:0.85rem;">`.

**Barra de acción estándar:**
```html
<div class="nexo-action-bar">
    <div class="nexo-action-bar__inner">
        <MudButton Variant="Variant.Outlined" Color="Color.Default" Href="...">Cancelar</MudButton>
        <MudButton Variant="Variant.Filled" Color="Color.Primary" OnClick="...">Guardar</MudButton>
    </div>
</div>
```

**Dialogs**: NO usar `nexo-section` en dialogs (GestionFacturaDialog, etc.) — los dialogs tienen sus propias restricciones de layout (max-width, backdrop).

**CSS de página específica** (`*.razor.css`): después de migrar, el scoped CSS solo debe contener clases exclusivas de esa página (badges únicos, grids especiales). Las clases de layout/card/action-bar YA NO van en el scoped CSS.

### Componentes compartidos de formulario (`Components/Shared/`)

- **`MudMoneyField.razor`** — campo de dinero: se ve como texto con separador de miles (punto) en vivo mientras escribes, prefijo `$`. Internamente expone un `decimal` limpio vía `@bind-Value`, nunca guarda el símbolo. Usar en cualquier campo de Precio/Costo en vez de `MudNumericField`.
- **`MudHorasField.razor`** — campo de horas: se ve como dos inputs "Horas" y "Minutos" en vez de forzar a escribir un decimal ("1.75"). Expone un `decimal` de horas totales vía `@bind-Value`.

### Convención de formato numérico (actualizada, agosto 2026)

- **Cantidades** (inventario, recetas, producción): `Format="N2"` en `MudNumericField`, `.ToString("N2")` en tablas. **No usar N3/N4** — se decidió reducir a 2 decimales en toda la app porque los decimales extra confundían a los usuarios; internamente la BD sigue en `decimal(18,4)`, es solo presentación.
- **Dinero** (Precio, Costo, Total, Valor): `MudMoneyField` en formularios editables, `.ToString("C2")` en tablas de solo lectura.
- **Cultura global**: `Program.cs` de `NexoWeb` fuerza `es-CO` (`CultureInfo.DefaultThreadCurrentCulture` + `UseRequestLocalization`), así que todo `ToString("C2")`/`("N2")` ya sale con formato colombiano (punto miles, coma decimal, `$`) sin tener que tocar cada pantalla.

---

## 11. Convenciones SQL

- Esquemas en PascalCase (excepto `catalogo` — legacy)
- PKs: `{Entidad}ID` de tipo `int IDENTITY(1,1)`
- FechaCreacion: siempre `datetime2(7) NOT NULL DEFAULT SYSUTCDATETIME()`
- Campos de auditoría de usuario: `{Rol}ID` referenciando `Seguridad.Usuarios`
- SPs de negocio lanzan errores con `THROW 5XXXX, 'mensaje', 1`
- Vistas: solo lectura, siempre con `WITH SCHEMABINDING` si son críticas
- No usar `SELECT *` en ningún SP ni consulta del API

---

## 12. Convenciones Blazor

- Siempre usar `@attribute [Authorize(Roles="...")]` en páginas protegidas
- El estado de autenticación viene de `AuthStateService` — no leer el JWT directamente en componentes
- Para obtener el UsuarioID en el servidor: extraer el claim desde el controlador API, no desde el frontend
- `@inject IDialogService DialogService` — necesario para abrir diálogos
- `@inject ISnackbar Snackbar` — para notificaciones de éxito/error
- No mezclar lógica de negocio en los componentes; toda la lógica va en el API
- El `StateHasChanged()` es necesario después de operaciones asíncronas que modifiquen UI si no estás en el flujo normal de Blazor

---

## 13. Reglas que Nunca Deben Romperse

1. **No Entity Framework**. Dapper + SQL raw siempre.
2. **No lógica de negocio en el frontend**. Los componentes Blazor solo llaman al API.
3. **No usar `IMudDialogInstance`** — el tipo correcto en MudBlazor 7.x es `MudDialogInstance`.
4. **Toda operación de escritura que pueda fallar por regla de negocio va en un SP**. Las consultas pueden ser SQL inline.
5. **Siempre llamar `AgregarTokenAsync()` antes de cualquier request HTTP** (ya encapsulado en `NexoApiClient`; no bypasear).
6. **No usar `GET /api/auth/registrar` si ya existe un usuario** — el endpoint lo bloqueará con excepción.
7. **El connection string usa Windows Authentication** — no agregar usuario/contraseña SQL.
8. **Los SPs deben lanzar `THROW 5XXXX`** — el middleware mapea estos números a HTTP status codes. No cambiar la numeración.
9. **Datos decimales**: precisión `(18,4)` en BD (no cambia). En UI usar `"N2"` para cantidades (ver sección 10 — se bajó de N4 a N2 en agosto 2026 porque confundía a los usuarios) y `"C2"` para valores monetarios (usar `MudMoneyField` en formularios editables).
10. **Confirmación obligatoria** antes de cualquier operación irreversible en UI (iniciar OP, recibir traspaso, registrar baja).

---

## 14. Cómo Ejecutar el Proyecto

### Prerrequisitos
- .NET 10 SDK
- SQL Server con instancia `DESKTOP-V83PQ7M\JONATHAN`
- Base de datos creada con `ScriptsSQL/ScriptsCompletos/sqlportablenexo.sql`
- Datos semilla insertados con `ScriptsSQL/ScriptsProcesos/DatosSemilla.sql`

> **IMPORTANTE**: `sqlportablenexo.sql` crea solo la estructura (tablas, vistas, SPs).
> Las tablas de catálogo quedan vacías. Sin ejecutar `DatosSemilla.sql` el primer
> registro de usuario falla con FK violation en `Seguridad.Roles`.

### Opción A — Visual Studio / Rider
Abrir `NexoApi.slnx` o `NexoWeb.slnx` y ejecutar el perfil `https`.

### Opción B — CLI

```bash
# Terminal 1 — API
cd C:\Produccion\NexoApi
dotnet run

# Terminal 2 — Web
cd C:\Produccion\NexoWeb
dotnet run
```

La API queda en `https://localhost:7144` y la web en su puerto de launchSettings.

### Verificar que la API apunta al URL correcto

`NexoWeb/appsettings.json`:
```json
{
  "NexoApi": {
    "BaseUrl": "https://localhost:7144/"
  }
}
```

---

## 15. Cómo Compilar

```bash
dotnet build C:\Produccion\NexoApi\NexoApi.csproj
dotnet build C:\Produccion\NexoWeb\NexoWeb.csproj
```

Sin errores esperados. Hay 8 advertencias `MUD0002` de MudBlazor (comportamiento heredado, no críticas).

---

## 16. Cómo Publicar

Usar siempre el script maestro en `C:\Produccion\deploy.ps1`:

```powershell
# Publicar todo (Api + Web + Agente bundled automáticamente via MSBuild)
.\deploy.ps1

# Solo un componente
.\deploy.ps1 -Solo Api
.\deploy.ps1 -Solo Web
.\deploy.ps1 -Solo Agentes
```

La salida queda en `C:\Produccion\Publish\`. El script imprime al final qué valores hay que editar en `appsettings.Production.json` de cada proyecto antes de desplegar al cliente.

**Configuración por cliente** — solo UN valor que cambiar en `Publish\Api\appsettings.Production.json`:
- `ApiBaseUrl` — URL pública de la API (ej: `https://apinexo.colombiasis.com`)

`ConnectionStrings.NexoDb` ya **no se configura** — la API resuelve la BD de cada cliente dinámicamente desde `admin_services` usando el subdominio del Host header (ver sección 2 — Arquitectura multi-tenant).

**`Jwt.Key` ya NO es por cliente** (decisión sept-2026): la clave JWT es una sola fija para todos los clientes, ya embebida en `appsettings.Production.json`. No generar ni configurar una clave distinta por cliente.

**NexoSyncAgent**: publicado automáticamente dentro del paso `Api` via MSBuild `PublicarAgentes` target — queda en `Publish\Api\Agent\`. El cliente debe reinstalar el `.exe` del agente para recibir nuevas versiones del SQL de sync.

Para actualizar solo el agente en local (sin tocar Api/Web):
```powershell
.\deploy-agente.ps1
```

---

## 17. Cómo Agregar un Nuevo Módulo

Seguir exactamente este orden y estructura:

### 1. BD — Crear tablas y SPs en `ScriptsProcesos/`

```sql
-- Nuevo archivo: ScriptsProcesos/MiModulo.sql
CREATE TABLE MiEsquema.MiTabla ( ... );
GO
CREATE PROCEDURE MiEsquema.sp_CrearMiEntidad @Param1 INT, ...
AS BEGIN ... THROW 51099, 'error especifico', 1; END
```

### 2. API — Crear la Feature

```
NexoApi/Features/MiModulo/
    Dtos/
        MiModuloDtos.cs     ← records positional
    MiModuloService.cs      ← interface + implementación Dapper
    MiModuloController.cs   ← [ApiController][Route("api/mi-modulo")]
```

Registrar en `Program.cs`:
```csharp
builder.Services.AddScoped<IMiModuloService, MiModuloService>();
```

### 3. Web — Crear los DTOs espejo

```
NexoWeb/Common/Dtos/MiModuloDtos.cs
```

### 4. Web — Crear las páginas y diálogos

```
NexoWeb/Components/Pages/MiModulo/
    ListaMiEntidad.razor
    MiEntidadDialog.razor
```

### 5. Web — Agregar al NavMenu

```razor
<MudNavGroup Title="Mi Módulo" Icon="@Icons.Material.Filled.Icono" Expanded="false">
    <AuthorizeView Roles="Administrador">
        <Authorized>
            <MudNavLink Href="/mi-modulo/lista">Mi Entidad</MudNavLink>
        </Authorized>
    </AuthorizeView>
</MudNavGroup>
```

---

## 18. NexoSyncAgent — Integración con Visions

Worker service que corre como servicio de Windows. Lee eventos pendientes de `Integracion.EventosSalientes` y los envía a Visions, y también recibe eventos de Visions y los procesa en NEXO vía `Integracion.sp_ProcesarEventoEntrante`.

Se autentica en NexoApi usando el header `X-Api-Key` (SHA256 del API key almacenado en `Integracion.AgentesSync`).

**Clientes/Proveedores: Visions manda (noviembre 2026)**: el agente nunca hace empuje masivo NEXO -> `dbo.USUARIOS` sobre NITs existentes. Clientes: delta por `Crm.Clientes.FechaModificacion`; con `desde=null` (primera vez o 'Reprocesar clientes') lee Visions primero y solo inserta NITs faltantes. Proveedores: huella SHA-256 por NIT, solo actualiza Visions si el proveedor cambio en NEXO. El estado vive en `sync-state.json` junto al exe (`SyncStateStore.cs`); si se borra, vuelve al modo solo-insertar. Defaults (TIPOID, NITVERIFICA calculado, PAIS, placeholders) solo se escriben al insertar o si Visions tiene el campo vacio. Detalle en `mapeo_nexo_visions.txt` seccion CLIENTES BIDIRECCIONAL.

**Config UI (agosto 2026)**: en `Catalogo > Centros de Costo` (`CentroCostoDialog.razor`, solo modo edición), el Administrador puede:
- Activar `TieneVisions` (switch "Este cliente tiene Visions") + `IdentificadorClienteVisions` (campo numérico, etiqueta "Código CENTROCOSTO en Visions") + `BodegaVentaVisionsID` (`MudSelect`, bodegas de ese mismo Centro de Costo). Estos 3 campos solo se guardan/envían si `TieneVisions=true` (si se desactiva, se limpian a `null` en el request).
- **`IdentificadorClienteVisions` (columna nvarchar por flexibilidad, pero SIEMPRE debe ser numérico) NO es un identificador de cliente — es el código `CENTROCOSTO` (smallint) que identifica esa sucursal DENTRO de la base de datos de Visions de ese cliente** (columna `CENTROCOSTO` en `dbo.TARJETA`/`dbo.MOVDETALLES`/`dbo.CENTROSDECOSTO` de Visions). Es un error de nombre heredado del diseño inicial — no renombrar la columna sin actualizar todos los usos (`IntegracionService`, `TareaSincronizarConfiguracion`, `TareaExportarVentas`, el dialog). Si un cliente tiene una sola sucursal, casi siempre es `1`.
- Botón "API Key" (solo visible si `TieneVisions=true`) que llama `POST api/integracion/agentes/api-key` y muestra la clave generada UNA sola vez en un `MudMessageBox` (no se persiste en claro en NEXO, solo su hash en `Integracion.AgentesSync`).

**Topología: varias sucursales (varios Centros de Costo) en Visions (agosto 2026)**: la relación es **un Agente (un `.exe`/servicio de Windows, una API Key) = un Centro de Costo = un código `CENTROCOSTO`**, nunca 1 agente para varias sucursales. Dos escenarios reales, ambos soportados:
- **Cada sucursal tiene su propia base de Visions separada**: 1 Centro de Costo en NEXO por sucursal, 1 instalación del agente por sucursal, cada una con su propio `ConnectionStrings:VisionsDb` (apuntando a su propia base) y su propia API Key. No hay riesgo de cruce, cada agente ve solo su base.
- **Varias sucursales comparten UNA sola base de Visions** (típico: instalación central con varios `CENTROCOSTO`): se crea 1 Centro de Costo en NEXO por sucursal, cada uno con su propio código `CENTROCOSTO` real y su propia API Key — pero se instalan **varios agentes** (varios servicios de Windows, uno por sucursal) todos con el **mismo** `ConnectionStrings:VisionsDb` (la base compartida) y cada uno con su **propia** `NexoApi:ApiKey`. `TareaExportarVentas` filtra explícitamente por `m.CENTROCOSTO = @CentroCostoVisions` (el código que le devolvió `TareaSincronizarConfiguracion` para esa API Key) — así, aunque los 3 agentes lean la misma base `MOVDETALLES`, cada uno solo procesa y reporta las ventas de SU propia sucursal. Antes de agosto 2026 esta query no tenía ese filtro y hubiera podido cruzar/atribuir mal las ventas entre sucursales que comparten base — corregido.

**Descuento real de stock por venta en Visions (agosto 2026)**: `Integracion.sp_ProcesarEventoEntrante` ya NO solo acumula en `Integracion.InventarioReportadoVisions` — también descuenta stock real (FEFO) de `Inventario.InventarioStock` y genera `Kardex.KardexMovimientos` (tipo `SALIDA_VENTA_VISIONS`) en la bodega fija `Organizacion.CentrosCosto.BodegaVentaVisionsID` del Centro de Costo. A propósito NO bloquea por stock insuficiente (la venta en Visions ya ocurrió, es un hecho consumado) — si no alcanza, el stock queda en negativo como señal de revisión manual. Los movimientos de Kardex generados por el sync se atribuyen al usuario de sistema `sistema.sync` (`Seguridad.Usuarios`, `Estado=0`, no puede iniciar sesión, existe solo como FK de auditoría).

**Decisión consciente**: se evaluó reemplazar el agente .NET por sincronización pura SQL (Linked Server) y se descartó — las instalaciones de Visions de cada cliente suelen estar en máquinas/redes separadas de `NEXO_ERP`, lo que un Linked Server no maneja de forma robusta. Se mantiene el Worker Service + API Key.

**Instalación en un cliente nuevo**: `docs/sql/InstalarSincronizacionVisions.sql` — script idempotente (`IF NOT EXISTS`) que crea únicamente las 3 tablas de sincronización (`dbo.NEXO_ConfiguracionSync`, `dbo.NEXO_EntradasInventario`, `dbo.NEXO_VentasExportadas`) sobre la base de datos de Visions YA EXISTENTE del cliente, sin tocar sus tablas nativas. Se ejecuta una sola vez por cliente antes de instalar el NexoSyncAgent.

**Prefijos de documento de venta (agosto 2026)**: antes `NEXO_ConfiguracionSync.TiposDocumentoVenta` (en la base de Visions) solo se podía editar por SQL directo contra Visions — sin control de acceso. Ahora es 100% administrado desde NEXO:
- Nueva columna `Organizacion.CentrosCosto.PrefijosDocumentoVentaVisions` (nvarchar(200), lista de códigos separados por coma, ej. `"POS,FV"`), editable solo por Administrador en `CentroCostoDialog.razor` mediante un checklist fijo (`POS`, `FV`, `FE`, `NC`, `ND` — codificado en el propio componente; si aparece un tipo nuevo hay que agregarlo ahí).
- Nuevo endpoint `GET api/integracion/configuracion` (auth por API Key, igual que el resto del agente) que devuelve `ConfiguracionAgenteResponse(CentroCostoVisions, Activo, PrefijosDocumentoVenta)` — `CentroCostoVisions` es `TRY_CAST(IdentificadorClienteVisions AS INT)` (puede ser `null` si el Admin no lo ha configurado todavía, en cuyo caso el agente se salta la ronda con un warning en vez de reventar).
- Nueva tarea `NexoSyncAgent.Tareas.TareaSincronizarConfiguracion` — corre primera en cada ronda del Worker (antes de aplicar entradas o exportar ventas), llama ese endpoint, hace `MERGE` sobre `dbo.NEXO_ConfiguracionSync` en Visions (`CENTROCOSTO`, `Activo`, `TiposDocumentoVenta`) y devuelve el código `CentroCostoVisions` para que `Worker.cs` se lo pase a `TareaExportarVentas` (ver topología multi-sucursal arriba). Así ese valor en Visions queda como un espejo de solo lectura de lo que el Administrador configuró en NEXO Web — nadie más lo debería tocar directo por SQL.

**Mapeo de Articulos bidireccional NEXO <-> Visions (agosto 2026)**: antes solo existía la tabla `Integracion.MapeoArticulos` sin ninguna UI (se cargaba por SQL directo) y no había forma de crear/actualizar el maestro de artículos en Visions desde NEXO. Ahora:
- **Alcance**: solo `Catalogo.Articulos` con `TipoArticulo = 'Producto Terminado'` se sincronizan — Visions es un sistema de punto de venta, Materia Prima/Insumos/Servicios nunca se venden ahí y nunca se mapean (`IntegracionService.CrearMapeoAsync` lo valida y rechaza cualquier otro tipo).
- **NEXO → Visions**: pantalla `catalogo/mapeo-articulos-visions` (Admin-only) — al crear un mapeo (`POST api/integracion/mapeos`), se encola un `Integracion.EventosSalientes` con `TipoEvento='SINCRONIZAR_ARTICULO'`. El agente (`TareaAplicarEntradasInventario.SincronizarArticulo`) hace `MERGE` sobre `dbo.TARJETA` en Visions. Campos sincronizados (con COALESCE — solo sobreescribe si el valor viene no-null): `DETALLE`, `COSTO`, `PPUBLICO`, `EXISTENCIASMINIMAS`, `EXISTENCIAS` (stock actual de NEXO), `MARCA`, `PRESENTACION`, `FRACCIONES`, `GRUPOMENOR`, `IVASINO` ("SI"/"NO" de NEXO → "S"/"N" en Visions), `IVAVALOR`, `IVADESCRIPCION`, `VF4` (← Iva2), `UBICA4` (← IvaDescripcion2). `EXISTENCIAS` se actualiza con el stock actual de `Inventario.InventarioStock` porque en SINCRONIZAR_ARTICULO la Cantidad del evento ya es el stock total del artículo — no acumular como en las entradas de inventario.
- **Visions → NEXO (artículo desconocido)**: si Visions reporta la venta de una `REFERENCIA` sin mapeo, `sp_ProcesarEventoEntrante` YA NO hace `THROW` — deja el evento `Procesado=0` (se reintenta solo cada ronda) y registra/actualiza una fila en la nueva tabla `Integracion.ArticulosPendientesMapeo` con el nombre/costo/precio que Visions tenía en `dbo.TARJETA` al momento de la venta (viajan en `RegistrarEventoEntranteRequest.NombreArticuloVisions/CostoArticuloVisions/PrecioArticuloVisions`, que `TareaExportarVentas` obtiene con un `LEFT JOIN` a `dbo.TARJETA`). El Administrador los revisa en la misma pantalla y con un clic decide **vincular a un Producto Terminado ya existente** o **crear uno nuevo** (precargado con los datos que sugirió Visions, editable antes de confirmar) — decisión consciente de NO crear automáticamente sin revisión humana, para no meter al catálogo datos de Visions sin que nadie los vea.
- **Bug corregido de paso**: `IntegracionService.RegistrarEventoEntranteAsync` antes decidía si reprocesar un evento mirando solo si ya existía una fila con ese `IdEventoExterno` — no si había quedado `Procesado=1`. Si el primer intento fallaba (ej. sin mapeo), el evento quedaba atascado para siempre, incluso después de arreglar el mapeo, porque NEXO respondía "ya existe" sin reintentar la SP. Ahora distingue: si existe y `Procesado=1` → no hace nada (idempotencia real); si existe pero `Procesado=0` → reintenta la misma SP en vez de insertar de nuevo.

**Pendiente / fuera de alcance de esta fase**: no hay UI para `Integracion.MapeoArticulos` (mapeo Artículo NEXO ↔ REFERENCIA Visions por Centro de Costo) ni para administrar `Integracion.AgentesSync` más allá de generar la API key — hoy se asume que el mapeo se carga directo por SQL, y **solo los artículos mapeados ahí sincronizan** (no es automático para "cualquier artículo" todavía).

---

## 19. Pendientes Conocidos (Phase 3)

Ver `docs/session-summary.md` para la lista completa priorizada.

Principales:
- DataAnnotations en DTOs de request (validación sin llegar a la BD)
- Checkbox "Recordarme" en Login (actualmente es código muerto)
- Endpoint `/api/auth/refresh-token` no implementado (el RefreshToken se genera pero no se puede usar)
- `Auditoria.LogAuditoria` creado en BD pero no se llena desde la API
- **No hay módulo de Ventas/Facturación.** El catálogo de Clientes solo se usa para etiquetar una Orden de Producción como MTO (Make To Order) — no descuenta stock de Producto Terminado, no genera ingreso, no lleva historial de compras. Si se necesita cerrar el ciclo compra→producción→venta, este es el módulo que falta construir (decisión consciente del usuario de posponerlo, agosto 2026).
- `UsuarioDialog`/`ArticuloDialog`/`CentroTrabajoDialog` ya usan `<MudSelect>` para sus FKs (ya no son campos numéricos libres) — si aparece un formulario nuevo con un ID de catálogo como `MudNumericField`, es una regresión, corregirlo a `MudSelect`.

---

## 20. Lecciones Aprendidas / Bugs Recurrentes (leer antes de tocar código similar)

Estos patrones causaron bugs reales en producción durante agosto 2026. Repetirlos en código nuevo reintroduce los mismos problemas.

### 20.1 — Nunca hardcodear IDs de catálogos sembrados

Los IDs de `Catalogo.TiposArticulo`, `Kardex.TiposMovimientoKardex`, `Produccion.EstadosOP`, etc. dependen del **orden de inserción** de `DatosSemilla.sql`, no de un valor fijo. Se encontraron **5+ lugares distintos** con `tipoArticuloId=3` esperando "Producto Terminado" cuando en realidad ID=3 era "Insumo" (el orden real es MP=1, PT=2, INS=3, SER=4).

**Regla**: siempre traer la lista completa vía API y filtrar client-side por el string `Nombre` (`a.TipoArticulo == "Producto Terminado"`), nunca por `tipoArticuloId=N` en la URL ni por el número crudo en C#.

### 20.2 — Los `Codigo` de `Kardex.TiposMovimientoKardex` deben coincidir EXACTO con los stored procedures

`DatosSemilla.sql` sembró `ENT_COMPRA`, `SAL_PRODUCCION`, etc., pero los SPs en `LogicaNegocio.sql` buscan `ENTRADA_COMPRA`, `SALIDA_WIP`, etc. — un desajuste total que causaba `INSERT` fallido en `Kardex.KardexMovimientos` (columna `TipoMovID` NOT NULL recibiendo NULL) la primera vez que alguien ejecutaba un flujo real (Iniciar OP, Recibir Compra). Si agregas un nuevo tipo de movimiento, verifica con un `SELECT Codigo FROM Kardex.TiposMovimientoKardex` que el string sembrado sea idéntico al que el SP va a buscar.

### 20.3 — Dapper + records sin constructor vacío exige columnas EXACTAS

`connection.QuerySingleAsync<TDto>(...)` con un `record` posicional falla (`InvalidOperationException`) si el `SELECT` final del SP devuelve una columna que no está en el record (típicamente `'OK' AS Resultado` de más). Pasó en 3 SPs distintos antes de detectarse el patrón.

**Trampa peligrosa**: el `COMMIT TRANSACTION` del SP ya ocurrió **antes** de que Dapper intente materializar el resultado — así que el INSERT/UPDATE ya se aplicó en la BD aunque la UI muestre una excepción. Si un usuario reporta un error pero dice "aun así parece que funcionó", verificar el estado real en la BD antes de asumir que no pasó nada.

**Regla**: el `SELECT` final del SP debe tener exactamente las mismas columnas (incluyendo `Resultado` si el DTO lo tiene) que el record de respuesta en C#.

### 20.3b — Dapper: CAST explícito obligatorio en NULLs y literales numéricos

`NULL AS Campo` sin CAST defaultea a `int` en SQL Server. Si el `record` receptor tiene `string?`, `decimal?`, `bit`, etc., Dapper lanza `System.InvalidOperationException` al materializar. **Afectó `BuscarArticulosAsync`** en Catálogo (crasheaba al buscar artículos, bloqueaba la carga completa del módulo).

**Regla**: en cualquier `SELECT` que no venga de una tabla real (UNION ALL stub, subquery inventada, columnas vacías para completar un record), escribir siempre:

```sql
CAST(NULL AS NVARCHAR(MAX)) AS Descripcion,
CAST(0 AS DECIMAL(18,2)) AS CostoPromedio,
CAST(NULL AS INT) AS DiasVidaUtil,
CAST(0 AS BIT) AS TieneImagen
```

Nunca `NULL AS Campo`, nunca `0 AS Campo` sin el CAST explícito al tipo exacto del constructor.

### 20.4 — MudTable `SelectedItemChanged` puede recibir `null`

Al recargar `Items` y limpiar `SelectedItem`, MudBlazor dispara el callback con `null`. El handler debe declarar el parámetro `T?` y manejarlo explícitamente, no asumir que siempre viene un objeto.

### 20.5 — Redondeo de consumo por tipo de Unidad

`sp_LiberarOrdenProduccion` y `sp_IniciarOrdenProduccion` calculan la cantidad de insumo necesaria escalando la receta (`CantidadRequerida * FactorEscala * (1 + Merma%)`). Cuando la `Unidad` de esa línea de receta es de tipo `'UNIDAD'` (discreta — piezas, no kg/L), el resultado se redondea con `CEILING()` porque no se puede tomar una fracción de un artículo indivisible. Ambos SPs deben tener el mismo criterio de redondeo o una orden puede "liberarse" con una cantidad y fallar al "iniciar" con otra.

### 20.6 — `sp_AjustarConsumoReal` debe mover stock, no solo el registro

Ajustar la cantidad real consumida de un insumo (más o menos de lo que ya se descontó teóricamente al iniciar la OP) **debe generar el delta correspondiente en `InventarioStock` y `Kardex`** — si solo se actualiza el número en `OrdenesProduccionConsumo`, el inventario queda desincronizado silenciosamente (sobreestimado si ajustaste hacia arriba, subestimado si ajustaste hacia abajo).

### 20.7 — `Catalogo.Articulos` — campos ahora opcionales/nuevos

- `UnidadID` es **nullable** (antes NOT NULL) — un `Servicio` no siempre tiene unidad física aplicable.
- `UnidadesPorEmbalaje` (decimal, nullable) — cuántas unidades base trae 1 "Caja".
  ⚠️ **Corrección respecto a la primera versión de esta nota (agosto 2026):** inicialmente esto era solo informativo/de presentación. Ya no — desde el fix de la sección 20.9, **sí afecta el cálculo real** de `sp_LiberarOrdenProduccion`/`sp_IniciarOrdenProduccion` cuando la Unidad de una línea de receta no coincide con la Unidad base del artículo (conversión Caja↔Unidad). Sigue siendo puramente informativo en las tablas/formularios de Compras/Ajuste (esos flujos no convierten, solo muestran el equivalente como ayuda visual).
- `Servicio` **no es sinónimo de "intangible sin stock"** — puede comprarse por Orden de Compra, tener Stock Mínimo/Punto de Reorden, y usarse como insumo de una receta (ej. una licencia de Windows como parte de la receta de un Computador armado). Solo "Vida Útil (caducidad)" no aplica a Servicio.

### 20.8 — La Unidad de una línea de receta puede no coincidir con la Unidad del artículo

`Produccion.RecetaBOM_Detalle.UnidadID` es independiente del `Catalogo.Articulos.UnidadID` del insumo — nada impedía (ni impide) que alguien arme una receta pidiendo "2 und" de un artículo que se stockea por "Caja". `sp_LiberarOrdenProduccion`/`sp_IniciarOrdenProduccion` ahora detectan este caso y convierten usando `UnidadesPorEmbalaje` (ver 20.9) **solo para el par Caja↔Unidad**; cualquier otra combinación de unidades distintas (ej. kg vs Caja) se deja sin convertir — es responsabilidad de quien arma la receta usar la misma unidad que el artículo en ese caso, el sistema no adivina factores de conversión que no existen.

### 20.9 — Conversión Caja↔Unidad en `sp_LiberarOrdenProduccion` / `sp_IniciarOrdenProduccion`

Antes de agosto 2026 (segunda mitad), estos SPs comparaban directamente la cantidad requerida por la receta contra `InventarioStock.CantidadActual` sin verificar si ambas estaban expresadas en la misma Unidad — causaba faltantes falsos (o sobreconsumo, según el sentido del error) cada vez que un artículo se stockeaba por Caja pero la receta lo pedía en unidades sueltas. Se corrigió agregando conversión explícita usando `Catalogo.Articulos.UnidadesPorEmbalaje` cuando `RecetaBOM_Detalle.UnidadID <> Articulos.UnidadID` y el par es Caja/Unidad. **Los dos SPs deben mantenerse en sincronía** (mismo criterio de conversión y redondeo) — si se toca uno, tocar el otro.

### 20.10 — Traspasos: casi todo el stock real tiene Lote asignado

`Inventario.sp_CrearYEnviarTraspaso` buscaba stock con `LoteID IS NULL` cuando el detalle no especificaba un lote exacto — pero la UI de "Nuevo Traspaso" **nunca** deja elegir lote, y prácticamente todo el stock real tiene lote (Compras y Producción siempre crean uno vía `Inventario.Lotes`). Resultado: cualquier traspaso de un artículo con stock "normal" fallaba con "Stock insuficiente" aunque sobrara inventario. Se corrigió para que, cuando no se pide un lote específico, tome de **todos los lotes disponibles por FEFO** (mismo patrón que `sp_IniciarOrdenProduccion`), generando una línea de `TraspasosDetalle`/`Kardex` por cada lote consumido.

### 20.11 — Login acepta Username o Email

`Auth.AuthService.LoginAsync` ahora busca `WHERE Username = @Username OR Email = @Username` — antes solo aceptaba el Username exacto, y era común que el usuario intentara ingresar con su correo (confundiéndolo con el username) y recibiera "credenciales incorrectas" sin que hubiera ningún problema real con su cuenta. Si se agrega una nueva forma de autenticación, mantener esta tolerancia.

### 20.12 — El consumo de materia prima NO se ajusta solo al cerrar una OP

`sp_IniciarOrdenProduccion` descuenta el consumo **teórico** basado en `CantidadProgramada` (lo planeado) en el momento de "Iniciar" — no sabe todavía cuánto saldrá realmente. `sp_CerrarOrdenProduccion` usa `CantidadProducidaReal` (lo que de verdad salió) **solo para calcular el costo unitario**, no reajusta retroactivamente el consumo de insumos. Si programaste 10 y salieron 9, el sistema sigue creyendo que se gastaron insumos para 10 **a menos que** alguien use "Ajustar Consumo" en cada línea antes o después de cerrar la orden — eso sí devuelve al stock la diferencia no usada (ver 20.6). No es un bug: es una limitación de diseño conocida — el ajuste es manual, no automático. Explicarlo así si un usuario reporta "se descontó de más".

### 20.13 — `Inventario.vw_StockConsolidado` ya no filtra `CantidadActual > 0`

Antes los artículos que llegaban a 0 unidades desaparecían por completo de Consulta de Stock. Se quitó el filtro para que sigan apareciendo (con alerta roja "Sin stock" en el frontend, distinta de la naranja "Requiere pedido" para cantidad baja-pero-no-cero). **Nota de portabilidad**: `ScriptsSQL/ScriptsCompletos/sqlportablenexo.sql` (el script de instalación desde cero) quedó desincronizado varias veces durante agosto 2026 porque los fixes se aplicaban directo a la BD viva sin siempre re-exportar ese archivo completo — tiene una nota de instalación al inicio listando qué scripts adicionales de `ScriptsProcesos/` ejecutar para llegar al estado actual. Si se hace otro cambio de esquema, considerar si también hay que tocar ese script maestro, no solo `LogicaNegocio.sql`/`DatosSemilla.sql`.

### 20.14 — Campana de notificaciones: agregada por categoría, no por item

`Features/Notificaciones` (`/api/notificaciones/resumen`) resume el estado del sistema en 3 categorías (Sin Stock, Bajo Stock, Producción en Proceso) — **una notificación por categoría con conteo y hasta 3 nombres**, no una fila por cada artículo/orden individual. Esto fue deliberado: el usuario pidió explícitamente que no fuera "molesto" — una lista larga de alertas individuales se vuelve ruido. Si se agregan más categorías (ej. órdenes de compra pendientes, traspasos en tránsito), seguir el mismo patrón de agregación.

En el frontend (`MainLayout.razor`), la campana usa `MudMenu` con `ActivatorContent` custom (para superponer el punto rojo sobre el ícono) y se refresca con un `System.Timers.Timer` cada 2 minutos (no polling agresivo, no SignalR custom — suficiente para sentirse "al día" sin sobrecargar). El punto rojo (`.nexo-topbar__notif-dot`) solo se muestra cuando `_notificaciones.Total > 0`. **Importante**: el timer se crea en `OnInitialized` (no `OnInitializedAsync`) y se limpia explícitamente en `Dispose()` (`Stop()` + `Dispose()`) — si se olvida, el timer sigue corriendo contra un circuito de Blazor Server ya cerrado.

### 20.15 — `MudDatePicker`/`MudDateRangePicker` deben usar `PickerVariant="PickerVariant.Dialog"`

Con el `PickerVariant` por defecto (popover inline), el calendario se ancla y a veces se recorta al ancho del contenedor que lo rodea (ej. `.nexo-chart-header` con `Style="max-width: 240px"` en el input) — el resultado visual es texto superpuesto/ilegible en el header del calendario. **Todos** los `MudDatePicker`/`MudDateRangePicker` del proyecto (`Dashboard.razor` x2, `RecibirLineaDialog.razor`, `CerrarOrdenDialog.razor`, `ConsultaKardex.razor` x2, `CrearOrden.razor`) usan `PickerVariant="PickerVariant.Dialog"`, que abre el calendario como modal centrado — inmune al ancho del contenedor padre. El modal se retemó en morado en `wwwroot/app.css` (sección "MudDatePicker / MudDateRangePicker").

**Importante — nombres de clases CSS de MudBlazor**: no asumir/inventar nombres de clase para estilizar internals de MudBlazor (ej. se probó `.mud-picker-day`, `.mud-picker-day-selected`, `.mud-picker-abbr`, `.mud-picker-calendar-header` — **ninguna existe**). Verificar siempre contra el CSS compilado real del paquete instalado: `C:\Users\ASROCK\.nuget\packages\mudblazor\7.15.0\staticwebassets\MudBlazor.min.css` (grep por el prefijo, ej. `mud-picker-`, `mud-day`). Las clases reales para el calendario del date picker son `.mud-day` (celda de día), `.mud-current` (hoy), `.mud-selected` (día elegido), `.mud-range-selection` / `.mud-range-start-selected` / `.mud-range-end-selected` (rango), `.mud-picker-calendar-header-switch` (botón mes/año), `.mud-picker-nav-button-prev/-next` (flechas), `.mud-picker-calendar-week-text` (letras de días de la semana), `.mud-picker-datepicker-toolbar` (franja superior con la fecha grande).

### 20.16 — Gráfico "Variación de Producción vs Plan" en el Dashboard (barras verdes/rojas estilo IPI)

A pedido del usuario (referencia visual: gráfico del INE "Índice de producción industrial"), se agregó un panel nuevo en `Dashboard.razor` con barras centradas en una línea de cero — verdes cuando `TotalReal >= TotalPlanificado` del día, rojas cuando queda por debajo — reutilizando los mismos datos ya cargados de `_planVsReal` (sin llamada nueva a la API). Solo se etiquetan el pico más alto y el más bajo (no cada barra, para no saturar), igual que la referencia.

**Por qué no se usó `MudChart`**: `MudChart` de tipo `Bar` colorea por *serie completa*, no por barra individual — no hay forma nativa de que una misma serie tenga barras verdes y rojas mezcladas según el signo del valor. Se construyó en su lugar un SVG a mano (`ObtenerBarrasVariacion()` calcula posiciones/alturas, `ConstruirSvgVariacion()` genera el markup).

**Gotcha de Razor**: el elemento SVG `<text>` no puede llevar atributos directamente en un `.razor` — Razor reserva ese nombre de tag y lanza `RZ1023`. La solución fue generar ese fragmento como `string` en C# (`ConstruirSvgVariacion()`) e inyectarlo con `@((MarkupString)...)`. Es seguro porque el contenido es 100% numérico/generado por el servidor, sin input de usuario.

**Gotcha de cultura**: la app fuerza `es-CO` globalmente (coma decimal). Los atributos numéricos de SVG (`x`, `y`, `width`, `height`) necesitan punto decimal — usar `CultureInfo.InvariantCulture` al formatear (helper `Inv()` en `Dashboard.razor`), nunca `.ToString()` directo sobre un `double` dentro de este componente.

### 20.17 — Toolbar del `MudDatePicker`/`MudDateRangePicker` (dialog): año y fecha se superponían

Con `PickerVariant.Dialog`, el toolbar superior morado renderiza dos `MudButton` (`mud-button-year` con el año y `mud-button-date` con `GetTitleDateString()`) — por defecto un `MudButton` es `inline-flex` con texto `nowrap`. Con un rango de fechas el texto es largo ("lun, 20 jul – lun, 03 ago") y visualmente se encimaba con el año. Fix en `app.css` (bloque "MudDatePicker / MudDateRangePicker"): se fuerza `.mud-picker-datepicker-toolbar` a `flex-direction: column`, y ambos botones a `position: static`, `width: 100%`, `white-space: normal` (permite wrap en 2 líneas sin superposición) y `text-align: left`. También se subió `.mud-picker { min-width }` de 320px a 340px.

**Complementario**: el input de texto del `MudDateRangePicker` (no el modal, el campo visible en la página) se veía truncado ("20/07/2", "03/08/2") porque el `Style="max-width: 240px"` puesto en `Dashboard.razor` era muy angosto para dos fechas `dd/MM/yyyy` + separador + ícono. Se subió a `max-width: 300px; min-width: 260px`.

**Nota sobre `.mud-picker` — cómo descubrir clases reales de MudBlazor**: para verificar la estructura interna real (no adivinar), se usó el código fuente del componente en GitHub (`https://raw.githubusercontent.com/MudBlazor/MudBlazor/v7.15.0/src/MudBlazor/Components/DatePicker/MudBaseDatePicker.razor` vía `WebFetch`) además de grep sobre el CSS compilado en `C:\Users\ASROCK\.nuget\packages\mudblazor\7.15.0\staticwebassets\MudBlazor.min.css`. El grep del CSS solo muestra clases que tienen reglas propias (no todas las que existen en el markup); si hace falta ver el HTML/Razor exacto de un componente MudBlazor, el fuente en GitHub (tag `vX.Y.Z` que coincida con la versión del `.csproj`) es más confiable.

### 20.18 — Búsqueda global de la barra superior (`api/busqueda`)

A pedido del usuario, la barra de búsqueda del Top Bar (antes un `<input>` decorativo sin funcionalidad) ahora es una búsqueda real con sugerencias en vivo. Arquitectura:

- **Backend**: `Features/Busqueda/BusquedaService.cs` (`api/busqueda?q=texto`) consulta con `LIKE '%texto%'` (parametrizado vía Dapper, TOP 5 por categoría) sobre `Inventario.vw_StockConsolidado` (categoría "Stock", sin restricción de rol porque `/inventario/stock` es `[Authorize]` sin roles), `Inventario.TraspasosBodega` (Admin/Bodeguero), `Catalogo.Articulos`, `Catalogo.Clientes`, `Catalogo.Proveedores`, `Organizacion.CentrosCosto` (**ojo**: no es `Catalogo.CentrosCosto`, es un esquema `Organizacion` aparte), `Inventario.Bodegas`, `Produccion.OrdenesProduccion` y `Compras.OrdenesCompra` (`oc.EstadoOC` es una columna string directa, no una FK a una tabla de estados — a diferencia de `Produccion.OrdenesProduccion.EstadoOPID` que sí es FK a `Produccion.EstadosOP`). Las categorías Stock y Traspasos se agregaron después porque el usuario probó con el rol Bodeguero y notó que casi no había nada que buscar — Bodeguero solo tenía acceso a la categoría "Orden de Compra" (Artículos/Clientes/Proveedores/Bodegas están restringidos a Admin/SupervisorPlanta), aunque sí puede ver Stock y Traspasos en el menú.
- **Filtrado por rol**: cada categoría solo se consulta si `usuario.IsInRole(...)` coincide con los mismos roles que el `@attribute [Authorize(Roles=...)]` de la página de destino (ej. Clientes/Proveedores/CentrosCosto/Bodegas solo para Administrador) — así no se sugiere un resultado que al hacer click le va a negar el acceso al usuario.
- **Frontend**: `MainLayout.razor` — el `<input>` de búsqueda tiene un debounce manual (350ms) implementado con un contador `_busquedaId` (se descarta la respuesta si el usuario ya siguió escribiendo — más simple que `CancellationToken` porque `INexoApiClient.GetAsync<T>` no acepta uno). El dropdown de resultados usa `@onmousedown` + `@onmousedown:preventDefault="true"` en cada item (en vez de `@onclick`) para que el click se procese ANTES de que el `@onblur` del input (con un delay de 150ms) oculte el dropdown — si se usara `@onclick` normal, el blur del input cerraría el dropdown antes de que el click llegara a disparar.
- **Deep-link a Artículos**: `Articulos.razor` ahora lee el filtro de texto desde la URL con `[SupplyParameterFromQuery(Name = "texto")]` sobre la propiedad `_filtroTexto` (no requiere `[Parameter]`, funciona standalone en ASP.NET Core 8+), así un resultado de búsqueda tipo Artículo llega a `/catalogo/articulos?texto=SKU-001` ya filtrado. Los demás catálogos (Clientes, Proveedores, Centros de Costo, Bodegas) no tenían filtro de texto en la página, así que sus resultados de búsqueda navegan a la lista completa sin pre-filtrar — si se les agrega un filtro de texto en el futuro, replicar el mismo patrón `[SupplyParameterFromQuery]`.

### 20.19 — Top Bar oscuro (`#13131F`, 76px) — antes blanco 64px

A pedido explícito del usuario ("que quede del mismo color de la barra lateral... hazla un poco más gruesa"), el Top Bar pasó de blanco/64px a `#13131F`/76px (mismo color que el sidebar). Esto invirtió el esquema de contraste de **todo** el contenido del AppBar — título, ícono de menú, barra de búsqueda, campana de notificaciones, avatar/nombre/rol — de "texto oscuro sobre blanco" a "texto claro sobre oscuro". Los estilos viven en `MainLayout.razor.css` (bloque "TOP BAR") con refuerzo en `wwwroot/app.css` (`.nexo-topbar__user-name` etc.) — **si se vuelve a tocar el color del Top Bar, hay que actualizar ambos archivos** (el `::deep` de `MainLayout.razor.css` gana por especificidad sobre el `!important` global de `app.css`, pero dejarlos desincronizados es confuso). El panel desplegable de notificaciones (`MudMenu`) sigue siendo blanco con texto oscuro — es un popover aparte, no hereda el fondo del AppBar.

**Gotcha operativo importante**: el usuario reportó "el top bar sigue en blanco y el search no sirve" en la sesión siguiente — la causa NO era el código (que sí había cambiado y compilaba bien), sino que el usuario corre la app bajo el debugger de Visual Studio, y como VS tiene los `.dll` bloqueados, mis `dotnet build` de verificación se hacen a una carpeta de scratch aparte y NUNCA tocan los binarios que VS está sirviendo. **Cada vez que se termina una tarea con cambios de código, hay que recordarle al usuario que debe detener y volver a correr (F5) en Visual Studio** para ver los cambios reflejados — si no, la sesión sigue viendo la build vieja indefinidamente. Ver [[reference_nexo_erp_project]] en la memoria de Claude.

### 20.20 — Preferencias por usuario: tema oscuro + vista lista/tarjetas (`Seguridad.PreferenciasUsuario`)

Sistema de preferencias personales (cualquier rol puede cambiarlas para sí mismo) guardadas en `Seguridad.PreferenciasUsuario` (UsuarioID, Clave, Valor — genérico, sin migrar esquema por cada preferencia nueva). Ver `docs/database.md` sección 9.11 para el DDL.

- **Backend**: `Features/Preferencias/PreferenciasService.cs` — `ObtenerTodasAsync` trae todas las claves del usuario de una vez (se cargan una sola vez por circuito), `GuardarAsync` hace `MERGE` (upsert). Controlador en `api/preferencias` (`GET` = todas, `PUT /{clave}` = una).
- **Frontend**: `Common/Auth/PreferenciasState.cs` — servicio *Scoped* (uno por circuito de Blazor Server) que cachea las preferencias en memoria, expone `TemaOscuro` y `ObtenerVista(pagina)`, y dispara `OnCambio` cuando algo cambia para que los componentes suscritos se re-rendericen. Se carga en `MainLayout.OnInitializedAsync` (`Preferencias.CargarAsync()`, idempotente) y se reinicia en `CerrarSesionAsync` (`Preferencias.Reiniciar()`) para que un login distinto en el mismo circuito no arrastre preferencias ajenas.
- **Tema oscuro — solo páginas, nunca Top Bar/Sidebar**: requisito explícito del usuario. `MainLayout.razor` envuelve `MudPopoverProvider` + `MudDialogProvider` + `MudSnackbarProvider` + `MudLayout` completo (Top Bar, Sidebar Y MainContent) en `<div id="nexo-app-root" class="@(Preferencias.TemaOscuro ? "nexo-tema-oscuro" : "")">` — pero el CSS en `app.css` (bloque "MODO OSCURO") **solo** define reglas para `.mud-main-content`, `.mud-dialog`, `.mud-picker`, `.mud-table*`, `.nexo-kpi`, etc. dentro de ese wrapper — nunca para `.nexo-topbar`/`.nexo-sidebar`, así que aunque están "adentro" del wrapper no cambian (ya son oscuros de por sí). Se envolvió TODO el wrapper (no solo `MudMainContent`) porque `MudDialogProvider`/`MudPopoverProvider` son *siblings* de `MudLayout`, no descendientes — si el wrapper solo cubriera `.mud-main-content`, los diálogos y los `MudDatePicker` (que se portan a esos providers) nunca habrían recibido el tema oscuro.
- **Bug real encontrado y corregido — `!important` NO alcanza, hace falta un ID**: la primera versión usaba `.nexo-tema-oscuro .algo` (solo clases) y el fondo general de la página se quedaba blanco pese al `!important`. Causa: `!important` solo gana contra declaraciones *sin* `!important` — cuando DOS reglas con `!important` compiten (la mía en `app.css` vs. el hex fijo `background:#F4F5F9 !important` de `.mud-main-content.nexo-main-content` en `MainLayout.razor.css`), gana la de **mayor especificidad**, y si empatan, la que **carga después** en el HTML. El CSS scoped de cada página compila agregando un atributo `[b-xxxx]` al selector (`.mud-main-content.nexo-main-content[b-xxxx]` = 3 "clases"), que empata en especificidad con `.nexo-tema-oscuro .mud-main-content.nexo-main-content` (también 3 clases) — y como `NexoWeb.styles.css` (todo el CSS scoped empaquetado) carga DESPUÉS de `app.css` en `App.razor`, el scoped ganaba el empate. **Fix**: todos los selectores del bloque de modo oscuro ahora empiezan con `#nexo-app-root.nexo-tema-oscuro` (ID + clase) en vez de solo `.nexo-tema-oscuro` — un selector con ID tiene más especificidad que cualquier combinación de clases/atributos, así que gana siempre sin importar el orden de carga. **Regla general para el futuro**: cualquier override global en `app.css` que deba ganarle a CSS scoped de una página debe usar un ID como ancla, no solo clases — la coincidencia de especificidad con `!important` en ambos lados es un empate silencioso muy fácil de pasar por alto.
- **Contraste fondo/tarjeta**: `--n-bg` (fondo general, `#0D0D14`) y `--n-card` (tarjetas/tablas/diálogos, `#1C1C2C`) son dos tonos deliberadamente distintos — si fueran el mismo color las tarjetas se verían "planas" sin profundidad. Pedido explícito del usuario tras ver la primera versión (que además del bug de arriba, usaba tonos casi idénticos entre sí).
- **MudChart en oscuro**: los ejes de `MudChart` usan `fill: var(--mud-palette-text-primary)` (confirmado en el CSS fuente de MudBlazor) — como es una variable CSS heredable, redefinirla dentro de `.nexo-tema-oscuro` basta para que los charts (incluido el SVG de variación hecho a mano) se vean bien, sin tocar cada gráfico individualmente.
- **Vista Lista/Tarjetas — control único y global**: existió una primera versión con un toggle por pantalla (`Components/Shared/VistaToggle.razor`, clave `"Vista:{pagina}"`) que el usuario pidió simplificar: ahora es **un solo control en Settings** (`/settings`) que aplica a todas las pantallas. `VistaToggle.razor` se eliminó. `PreferenciasState.VistaListado` (antes `ObtenerVista(pagina)`) expone el valor único (clave `"VistaListado"`, `"lista"`/`"tarjetas"`), y `EstablecerVistaListadoAsync(vista)` (antes `EstablecerVistaAsync(pagina, vista)`) lo guarda. Clases `.nexo-card-grid`/`.nexo-item-card` en `app.css` sin cambios. En `Settings.razor` el botón activo usa `Color.Primary` + ícono de check (antes solo `Variant.Filled` vs `Outlined`, el usuario no distinguía cuál estaba activo) y se dispara un `Snackbar.Add("Nuevo formato de listado aplicado.")` al cambiar.
- **Aplicado en TODAS las pantallas de listado** (13 en total): Artículos, Clientes, Proveedores, Centros de Costo, Bodegas, Centros de Trabajo, Usuarios, Consulta de Stock, Kardex, Órdenes de Producción, Órdenes de Compra, Traspasos, Recetas. Cada una inyecta `PreferenciasState Preferencias` y usa `@if (Preferencias.VistaListado == "tarjetas") { ...grid... } else { ...MudTable... }` (sin ningún botón propio — el control vive solo en Settings). Si se agrega una pantalla de listado nueva en el futuro, replicar este mismo patrón `@if`/`.nexo-card-grid`/`.nexo-item-card` directamente (no hace falta preguntar el patrón, ya está establecido en las 13 existentes).

### 20.21 — Fecha de recepción por línea de Orden de Compra (`Compras.OrdenesCompraDetalle.FechaUltimaRecepcion`)

Una OC puede recibirse en partes en días distintos (línea A un día, línea B otro día, o incluso la misma línea en varias entregas parciales). `Compras.OrdenesCompra.FechaRecepcion` (cabecera) **ya** se seteaba correctamente solo cuando *todas* las líneas quedaban completas (`sp_RecibirOrdenCompra`, rama `IF NOT EXISTS (... CantidadRecibida < CantidadSolicitada)`) — eso no se tocó, ya cumplía "fecha de recibido final = hasta que se recibió todo en total". Lo que faltaba era la fecha por línea individual: se agregó `Compras.OrdenesCompraDetalle.FechaUltimaRecepcion` (ver `docs/database.md` 9.12), seteada en cada llamada a `sp_RecibirOrdenCompra` (si una línea recibe en dos entregas parciales, queda la fecha de la **última**, no un historial completo — suficiente para lo que se pidió: saber cuándo se recibió cada línea). Se agregaron columnas "Recibido" (cabecera, `ListaOrdenesCompra.razor`) y "Fecha Recibido" (detalle por línea) a la UI.

**Backfill de datos históricos**: las líneas recibidas ANTES de agregar la columna quedaron con `FechaUltimaRecepcion = NULL` (mostraban "-" en la UI, no era un bug de código). Se corrió un `UPDATE` one-off (no un script versionado, ya se ejecutó) que las completa con `COALESCE(oc.FechaRecepcion, oc.FechaEmision)` de su cabecera — es una fecha aproximada para el histórico, no la fecha real de cada recepción pasada (esa información nunca se guardó). Si se necesita volver a hacer un backfill así en otra columna nueva, buscar una fecha "razonable" relacionada en vez de dejar NULL, para que la UI no quede con "-" en todo lo histórico.

### 20.22 — `Produccion.vw_ProduccionPlanVsReal` sumaba órdenes Canceladas en "Planificado"

El usuario reportó que el Dashboard (tabla Plan vs Real y el gráfico de variación 20.16) mostraba números que no coincidían con sus órdenes reales. Causa: la vista agrupaba `SUM(CantidadProgramada)` por `FechaPlanificada` sin filtrar por `EstadoOP` — una orden **Cancelada** seguía sumando su cantidad programada en "Planificado" para siempre (0 en "Real", porque nunca se produjo), arrastrando el cumplimiento de ese día hacia abajo artificialmente y sin forma de corregirse. Fix: agregar `JOIN Produccion.EstadosOP e ... WHERE e.Nombre <> 'Cancelada'` (ver `docs/database.md` 9.13). Esto también corrigió el gráfico de variación (20.16), que consume la misma vista — no hubo que tocar ese código, el bug era 100% de datos, no de presentación.

**Lección para el futuro**: cualquier vista/consulta que agregue `Produccion.OrdenesProduccion` por cantidad programada/planificada debe decidir explícitamente si incluye o excluye órdenes Canceladas (y probablemente también verificar el resto de vistas de `Produccion.vw_*` que tocan `OrdenesProduccion` por si tienen el mismo gap — no se auditaron todas en esta pasada, solo `vw_ProduccionPlanVsReal`).

### 20.23 — Baja de Inventario: Bodega filtrada por stock real del Artículo

`RegistrarBaja.razor` antes listaba TODAS las bodegas sin importar si el artículo elegido tenía stock ahí — fácil de seleccionar por error una bodega vacía. Ahora carga `api/inventario/stock` completo una sola vez al iniciar (sin filtro, dataset chico) y calcula `_bodegasConStock` client-side (`_stock.Any(s => s.ArticuloID == articuloId && s.BodegaID == bodegaId && s.CantidadActual > 0)`) — sin llamada nueva a la API por cada cambio de artículo. El `MudSelect` de Bodega se deshabilita hasta elegir un artículo, y si la bodega ya elegida deja de tener stock del nuevo artículo seleccionado, se resetea a 0.

**Fix adicional (octubre 2026, ver §42.2 y §42.3)**: `sp_RegistrarBajaInventario` fallaba con artículos con lotes (`@LoteID IS NULL` nunca hacía match) y `_stockArticulo` mostraba el stock de la bodega con más stock (no la seleccionada). Ambos corregidos. Ver §42.

### 20.24 — `.mud-picker { overflow: hidden; min-width: 340px }` sospechoso de recortar el calendario (fecha futura "inseleccionable")

El usuario reportó no poder seleccionar fechas de hoy en adelante en el `MudDateRangePicker` del Dashboard. Investigación: no hay `MaxDate`/`MinDate` en ningún `.razor` del proyecto, el backend no limita fechas futuras, y el código fuente de MudBlazor 7.15 confirma que `MaxDate` es `null` por defecto y no restringe navegación de mes por sí solo. Hipótesis más probable: `.mud-picker-content` (clase propia de MudBlazor) ya trae `overflow: hidden; max-width: 100%` de fábrica — el `overflow: hidden !important` + `min-width: 340px !important` que se le había agregado a `.mud-picker` en `app.css` (sección 20.17/20.19) pudo estar forzando contenido más ancho que el dialog disponible, y como MudBlazor recorta sin mostrar scrollbar, el resultado visual es que la navegación al mes siguiente (o las columnas de días más "tarde") desaparece sin ningún indicio de que algo se está cortando. Se quitó `overflow: hidden` y `min-width: 340px` de `.mud-picker`, y se redujo el padding lateral de `.mud-picker-calendar-container` (1rem → 0.5rem) por la misma razón. **Sin confirmar en vivo** (el usuario prefiere verificar solo con `dotnet build`, ver [[feedback_verificacion_ui_solo_compilar]]) — si sigue sin poder seleccionar fechas futuras después de este cambio, es un síntoma distinto y hay que replantear el diagnóstico (probablemente sí requiera abrir el navegador para inspeccionar el DOM en vivo).

### 20.25 — `NavMenu.razor`: grupos y links sin `AuthorizeView` (menú vs. permisos de página desincronizados)

Bug real reportado por el usuario con Bodeguero: el grupo "Producción" se mostraba en el sidebar SIN ningún item debajo (Bodeguero no tiene acceso a ninguna subpágina de Producción), y "Artículos" bajo "Catálogo" se mostraba pero al entrar la página quedaba en blanco (Bodeguero no tiene acceso, pero el link en el menú no estaba protegido). Causa: varios `MudNavGroup` (Producción, Compras, Catálogo) y el link `/catalogo/articulos` no estaban envueltos en `<AuthorizeView Roles="...">` — solo los `MudNavLink` internos lo estaban, así que el grupo/link "padre" se renderizaba siempre, vacío o roto, sin importar el rol.

**Regla fija ahora**: todo `MudNavGroup` debe envolverse en `<AuthorizeView Roles="{unión de roles de TODOS sus hijos}">` (para que el grupo entero desaparezca si el rol no tiene acceso a ningún hijo), y cada `MudNavLink` individual debe tener su propio `<AuthorizeView Roles="...">` con **exactamente** los mismos roles que el `@attribute [Authorize(Roles=...)]` de la página a la que apunta (nunca dejar un link sin `AuthorizeView` a menos que la página de destino sea `[Authorize]` sin roles, es decir "todos los autenticados" — ese es el único caso donde el link no necesita restricción, ej. `/inventario/stock`). Roles reales en `Seguridad.Roles`: `Administrador`, `SupervisorPlanta`, `Operario`, `Bodeguero`. Cuando `AuthorizeView` está anidado dentro de otro `AuthorizeView` con bloques `<Authorized>`, hay que nombrar el `Context` del externo (ej. `Context="grupoProduccion"`) porque Blazor no permite que dos `<Authorized>` anidados compartan el nombre de parámetro implícito `context` (error `RZ9999`).

### 20.26 — Sistema de ayuda: banner descriptivo por página + toggle global en Settings

A pedido del usuario, cada página/subpágina de listado (14 en total: las mismas de la sección 20.20 + Dashboard) tiene ahora un banner de ayuda (`Components/Shared/InfoAyuda.razor`) debajo del título, con 2-3 frases explicando qué es esa pantalla y cómo se usa. Se oculta por completo si el usuario apaga "Mostrar información en cada página" en Settings (`PreferenciasState.MostrarAyuda`, clave `"MostrarAyuda"`, **default `"true"`** — a diferencia de `TemaOscuro`/`VistaListado` que son opt-in, esto viene activado de fábrica porque el objetivo es ayudar a usuarios nuevos desde el primer login).

**Iteración importante**: la primera versión de `InfoAyuda.razor` era un pequeño ícono ⓘ con `MudTooltip` (hover), pero el usuario lo rechazó — quería el estilo que ya existía como banner estático en `AjustarInventario.razor`/`CentrosTrabajo.razor` (`MudAlert Severity="Info"`, fondo celeste, texto descriptivo siempre visible, no un tooltip al pasar el mouse) y que ESE banner respondiera al toggle. Se rediseñó `InfoAyuda.razor` para renderizar un `MudAlert` de ancho completo en vez del ícono+tooltip, y se **consolidaron** los dos banners estáticos preexistentes (`AjustarInventario.razor`, `CentrosTrabajo.razor`) para que usen este mismo componente en vez de un `MudAlert` hardcodeado — así también quedan controlados por el toggle. Uso correcto: `<InfoAyuda Texto="..." />` como bloque de ancho completo debajo del título (`MudText Typo="Typo.h5"`), **no** en línea dentro del `<h1>`/título.

**Nueva página `/settings/ayuda`** (ícono ⓘ en Settings): tiene dos bloques —
1. "Flujo de trabajo": **placeholder vacío a propósito** (`nexo-empty-state` con el texto "Próximamente"). El usuario va a insertar su propio diagrama/imagen del proceso más adelante — no se construyó un diagrama BPMN ni se agregó ninguna librería de diagramado (decisión explícita del usuario, para no sumar dependencias).
2. "¿Necesitas ayuda?": botón de correo (`mailto:visionscomercial@gmail.com`) y botón de WhatsApp (`https://api.whatsapp.com/send/?phone=573015324933&...`) — **datos reales de la empresa**, ya no son de relleno.

### 20.27 — Calendario y búsqueda: confirmados funcionando en vivo (no eran bugs de código)

Tras dos rondas de fixes a ciegas (20.24) que el usuario reportó como insuficientes, el usuario autorizó por única vez abrir el navegador para depurar en vivo. Resultado: **ambos sistemas funcionan correctamente** contra el código actual — el `MudDateRangePicker` permite avanzar/retroceder de mes libremente (probado hasta septiembre 2026 y de vuelta), seleccionar rango completo, y el buscador global devuelve sugerencias y navega correctamente al hacer click. La sospecha es que el usuario venía probando sobre una build vieja (ver [[reference_nexo_erp_project]] sobre el problema recurrente de reiniciar en Visual Studio) al momento de reportar el bug. Se aprovechó la sesión en vivo para detectar el gap real de búsqueda (ver 20.18: Bodeguero casi no tenía nada que buscar) y agregar Stock/Traspasos.

**Gotcha del entorno de preview (`.claude/launch.json`)**: al lanzar `NexoApi` vía `preview_start`, el log mostró `Now listening on: http://localhost:5000` (por el `--urls` forzado en `launch.json`), pero `NexoWeb/appsettings.json` tiene `INexoApi:BaseUrl = https://localhost:7144/` — un mismatch que causó `HttpRequestException: conexión rechazada` en NexoWeb cuando el NexoApi de preview se reinició a mitad de la sesión. Si se vuelve a necesitar `preview_start` para NexoApi+NexoWeb juntos (con permiso explícito del usuario), verificar que ambos puertos coincidan o que `NexoWeb:appsettings.Development.json` sobreescriba `BaseUrl` a `http://localhost:5000`.

**Regla de proceso violada y corregida**: en esa misma sesión, el permiso de "abrir el navegador para inspeccionar" se malinterpretó como permiso para además lanzar `dotnet run` de NexoApi y NexoWeb (`preview_start` con `name`). El usuario corrigió: eso NUNCA estaba autorizado — ver [[feedback_verificacion_ui_solo_compilar]] (actualizada con esta distinción explícita). Los servidores se detuvieron apenas se señaló el error.

### 20.28 — Mi perfil: cambiar nombre y foto desde el menú del avatar (Top Bar)

El avatar+nombre+rol del Top Bar (antes un `<div>` decorativo, sin `onclick`) ahora es `Components/Shared/PerfilMenu.razor` — un `MudMenu` con mini-formulario: **Nombres**/**Apellidos** editables (el usuario puede cambiar su propio nombre) y una foto de perfil opcional. **El Rol se muestra pero está deshabilitado a propósito** — cambiar de rol sigue siendo exclusivo de Administrador vía `/admin/usuarios` (`ActualizarUsuarioAsync`), esto es un feature completamente separado y solo toca `Nombres`/`Apellidos`/`FotoPerfil` sobre el propio `UsuarioID`.

- **Backend**: `AuthController` gana 3 endpoints `[Authorize]` sin rol específico (cualquiera sobre sí mismo, `UsuarioActualId` del JWT): `PUT /api/auth/perfil` (nombre), `PUT /api/auth/perfil/foto` (sube, límite 1 MB validado server-side), `DELETE /api/auth/perfil/foto` (quita, vuelve a mostrar iniciales). La foto se guarda en `Seguridad.Usuarios.FotoPerfil` (`VARBINARY(MAX)`) — ver `docs/database.md` 9.14. **"Reemplazar la foto" es solo un `UPDATE`** — no hay archivo en disco que borrar, la columna simplemente se sobrescribe (esto era literalmente el requisito del usuario: "que la anterior se borre de BD y se reemplace por la nueva", y un `UPDATE` de una sola columna ya lo garantiza sin lógica extra).
- **Cómo llega la foto al navegador sin un endpoint de imagen aparte**: en vez de un endpoint `GET /foto/{id}` servido como binario (que no puede llevar el header `Authorization` si se referencia desde un `<img src="...">` plano), la foto viaja como **Base64 dentro del JSON** — ya en el `LoginResponse` (`FotoPerfilBase64`/`FotoPerfilContentType`) y se cachea en `AuthStateService` (persistido en `ProtectedSessionStorage`, sobrevive F5). `AuthStateService.FotoPerfilDataUri` arma el `data:image/...;base64,...` listo para `<img src="@...">`. Simple para el tamaño de estas imágenes (tope 1 MB), no vale la pena la complejidad de un endpoint de streaming binario autenticado para un avatar.
- **Gotcha de DI evitado**: `AuthStateService` **NO** inyecta `INexoApiClient` — `NexoApiClient` ya depende de `AuthStateService` (para el header `Authorization`), así que hacerlo al revés crearía un ciclo de DI. Los métodos `ActualizarNombreAsync`/`ActualizarFotoAsync`/`EliminarFotoAsync` de `AuthStateService` **solo actualizan estado local** (memoria + `ProtectedSessionStorage`) y disparan `OnChange`; el componente de UI (`PerfilMenu.razor`, que sí puede inyectar `INexoApiClient`) hace la llamada HTTP primero y **después** llama al setter local si salió bien. Replicar este orden (API → luego estado local) en cualquier feature similar.
- **Subir archivo sin JS interop**: `PerfilMenu.razor` usa `<InputFile>` (Blazor nativo) oculto con `display:none` + un `<label for="mismo-id">` estilizado como botón — el navegador abre el selector de archivos al hacer click en el label sin necesitar ningún JS. El archivo se lee con `OpenReadStream(maxAllowedSize: 1_000_000)`, se copia a un `MemoryStream` y se convierte a Base64 antes de mandarlo.

### 20.29 — Logo/nombre de la empresa (Admin) e imagen opcional por artículo — mismo patrón, imágenes servidas por URL en vez de Base64

Dos features nuevas que reutilizan la infraestructura de "foto de perfil" (20.28) pero con una diferencia clave: **estas imágenes se sirven por URL (`<img src="api/.../imagen">`), no embebidas en Base64 dentro del JSON**, porque a diferencia de una sola foto de perfil por sesión, aquí hay *muchos* artículos listados a la vez — meter el Base64 de cada uno en cada respuesta de lista (`ArticuloItem`, `StockConsolidadoItem`) sería carísimo en payload. En su lugar, los DTOs de lista solo llevan `bool TieneImagen`, y el `<img>` apunta a un endpoint dedicado por ID.

- **`GET /api/catalogo/articulos/{id}/imagen` es `[AllowAnonymous]` a propósito**: un `<img src="...">` plano del navegador no puede mandar el header `Authorization`, así que este endpoint puntual (sirve solo bytes de una foto de producto por ID numérico, nada sensible) queda sin `[Authorize]`. El resto de la API de Artículos sigue exigiendo login normalmente. Mismo trade-off documentado aquí para si se necesita replicar este patrón en otro lado.
- **Mi Negocio (Settings, solo Administrador)**: `Organizacion.ConfiguracionEmpresa` (fila única, ver `docs/database.md` 9.16) vía `ConfiguracionEmpresaState` (Scoped, patrón igual a `PreferenciasState`/`AuthStateService` — cargar una vez, exponer `OnCambio`). A diferencia de `AuthStateService`, esta clase **sí puede inyectar `INexoApiClient`** directamente sin riesgo de ciclo de DI (no es una dependencia de `NexoApiClient`). El logo del sidebar (`MainLayout.razor`) usa `LogoDataUri` (si hay logo propio) o `/images/LogoV.png` (default) — aquí sí se usa Base64/data-URI porque solo hay UN logo por circuito, no una lista.
- **"Mismas dimensiones" al cambiar el logo**: el `<img>` del sidebar mantiene `height: 34px` fijo (CSS existente, sin tocar) sin importar el tamaño real de la imagen subida — así cualquier logo que suba el Administrador se ajusta visualmente al mismo espacio, aunque el archivo original tenga otras proporciones.
- **Imagen de Artículo — flujo de creación con ID nuevo**: `ArticuloDialog.razor` no puede subir la imagen directamente (un artículo nuevo aún no tiene `ArticuloID`) — en vez de eso, cierra el diálogo con `ArticuloDialogResultado(Datos, ImagenBase64, ImagenContentType)` que empaqueta la solicitud de crear/editar de siempre MÁS la imagen opcional. `Articulos.razor` primero hace el `POST`/`PUT` normal (el `POST` ahora devuelve `{ articuloId }` en el body, antes no devolvía nada útil) y, si el usuario eligió una imagen, hace un segundo `PUT .../imagen` con el ID ya conocido. Se muestra en `Articulos.razor` y `ConsultaStock.razor`, tabla y tarjetas.

### 20.30 — Dapper NO mapea una fila directo a `ValueTuple` — usar un `record` privado siempre

`connection.QuerySingleOrDefaultAsync<(byte[] Datos, string ContentType)?>(...)` (o cualquier `(T1,T2)`/`(T1,T2)?`) **compila bien pero explota en tiempo de ejecución** apenas la fila SÍ existe — Dapper no tiene soporte nativo para materializar un `SELECT` de una fila directo a `System.ValueTuple`. Se encontraron **2 casos reales** con este patrón (agosto 2026):
- `CatalogoService.ObtenerImagenArticuloAsync` — el endpoint `GET .../imagen` fallaba con 500 en TODO artículo que SÍ tenía imagen guardada (el caso "sin imagen" nunca llegaba a mapear una fila, por eso pasaba desapercibido en pruebas rápidas). Efecto visible: "al crear un producto con imagen, la imagen no se muestra bien" en `Articulos.razor`/`ConsultaStock.razor`/`ArticuloDialog.razor`.
- `RecetasService.CrearNuevaVersionAsync` — `QuerySingleOrDefaultAsync<(int ProductoTerminadoID, int VersionActual)>` fallaba en TODA llamada al crear una nueva versión de receta.

**Regla**: nunca usar `ValueTuple` como tipo genérico de un `Query*Async<T>` de Dapper para una sola fila con varias columnas — declarar un `private record NombreDescriptivo(TipoA CampoA, TipoB CampoB)` (con los mismos nombres que el `SELECT`, o alias `AS` si no calzan) y usar eso como `T`. Si el resultado puede no existir, comparar contra `null` (el record), no contra un tuple `?`.

### 20.32 — Dapper mapea SQL `TIME` → `TimeSpan`, NO a `TimeOnly` (sin handler explícito)

Si un `record` Dapper tiene `TimeOnly HoraX` y la columna SQL es `TIME`, Dapper falla en runtime porque el driver devuelve `TimeSpan`. Solución: registrar `SqlMapper.AddTypeHandler(new TimeOnlyTypeHandler())` en `Program.cs` **una vez, globalmente**. El handler vive en `NexoApi/Common/Data/DapperTypeHandlers.cs`. Mismo problema aplica para `DateOnly` (Dapper devuelve `DateTime` para `DATE`) — en ese caso la solución preferida hasta ahora ha sido mantener el campo como `DateTime` en el DTO y usar `.Date` en el servicio, pero se puede resolver igual con un `DateOnlyTypeHandler`.

### 20.31 — Gráfico "Variación de Producción vs Plan" (Dashboard): el pico no se etiquetaba si el valor era exactamente 0%

`ObtenerBarrasVariacion()` en `Dashboard.razor` marca como "pico" (con etiqueta de %) solo el día con mayor variación positiva y el de mayor variación negativa — pero el filtro tenía `&& punto.Porcentaje != 0`, así que si el "mejor día" (`indiceMax`) resultaba tener exactamente `0%` de variación (cumplimiento exacto del plan, ni más ni menos), **no se le pintaba ninguna etiqueta y ningún otro día la reemplazaba** — visualmente parecía que las barras verdes nunca mostraban su porcentaje, mientras que la roja (variación negativa, casi nunca exactamente 0) sí. Corregido quitando ese filtro — un día en 0% es información válida y debe etiquetarse igual si es el pico.

**Segundo ajuste (mismo día)**: el gráfico compartía el rango de fechas del selector de "Producción Planificada vs Real" (arriba, default últimos 14 días) — un día con variación grande "desaparecía" del gráfico apenas quedaba fuera de esa ventana, aunque el dato seguía intacto en la BD. A pedido explícito del usuario, "Variación" ahora es **independiente**: `OnInitializedAsync` hace un fetch aparte a `api/dashboard/plan-vs-real?desde=2000-01-01&hasta=hoy` (todo el histórico, sin límite) solo para este gráfico; el selector de fecha de arriba sigue afectando únicamente a "Producción Planificada vs Real". El SVG ahora tiene ancho dinámico (`AnchoSvgVariacion = Math.Max(1000, dias * 32)`) dentro de un contenedor `overflow-x: auto`, para que las barras no se aplasten a medida que crece el histórico.

## 21. Exportación del Dashboard — Excel y PDF (agosto 2026)

Dos botones en el header del Dashboard ("Excel" / "PDF") descargan un reporte con los mismos datos que ya muestra la pantalla (Plan vs Real, Variación, Distribución por Centro de Costo, Cumplimiento, Pérdidas por Motivo) más el catálogo de Artículos y el Stock Consolidado actual — **sin imágenes de artículo a propósito** (son reportes de datos, no catálogos visuales; meter imágenes solo pesaría el archivo sin aportar nada).

- **Backend**: `NexoApi/Features/Dashboard/DashboardExportService.cs` (`IDashboardExportService`), inyecta `IDashboardService` + `ICatalogoService` + `IInventarioService` para reutilizar exactamente las mismas consultas que ya usa el Dashboard (no hay SQL duplicado). Nuevos endpoints `GET api/dashboard/exportar/excel` y `GET api/dashboard/exportar/pdf` (mismos roles que el resto del Dashboard, JWT normal — no son anónimos).
- **Excel**: librería `ClosedXML` (gratuita). Genera 7 hojas (Resumen/KPIs, Plan vs Real, Distribución CC, Cumplimiento CC, Pérdidas, Stock Actual, Artículos), con estilo (encabezados morados `#5A3BFF`, zebra striping, congelar encabezado en hojas largas, formato de moneda/porcentaje, color condicional verde/rojo según cumple o no el plan).
- **PDF**: librería `QuestPDF` — requiere `QuestPDF.Settings.License = LicenseType.Community` seteado una vez en `Program.cs` antes de generar cualquier documento (si no, revienta al llamar `GeneratePdf()`). **Licencia Community es gratis solo para empresas con ingresos anuales < 1M USD** (ver questpdf.com/license) — si el negocio del cliente crece más de eso, hay que comprar la licencia comercial de QuestPDF; quedó anotado aquí para no olvidarlo. El PDF recrea el gráfico de barras de Variación (verde/rojo) con primitivas de QuestPDF (rectángulos con alto proporcional), no con una librería de gráficos — evita depender de renderizar el SVG del navegador en el servidor.
- **Frontend**: como los endpoints exigen JWT, un `<a href>` plano no puede descargar el archivo (no manda el header `Authorization`). Se resolvió con el patrón estándar de Blazor Server: `ApiClient.GetBytesAsync(ruta)` (nuevo método en `INexoApiClient`, trae los bytes ya autenticados) → `DotNetStreamReference` → `IJSRuntime.InvokeVoidAsync("nexoDescargarArchivo", ...)` → `wwwroot/js/descargas.js` arma un `Blob` y dispara la descarga con un `<a>` temporal. El script se referencia en `Components/App.razor`.
- **Verificación**: no se puede verificar visualmente el PDF por terminal (no hay `pdftoppm` disponible), así que se armó un arnés de consola desechable (`ProjectReference` a `NexoApi.csproj`, conexión directa a `NEXO_ERP`) para generar ambos archivos contra datos reales y confirmar que no truenan en runtime — QuestPDF en particular es propenso a excepciones de layout (`Available space is too small...`) que un `dotnet build` exitoso NO detecta. Si se toca `DashboardExportService.cs` de nuevo, repetir esa verificación antes de dar por buena la compilación sola.

## 22. Limpieza completa tras tocar NexoApi/NexoWeb + cache de imágenes + Hot Reload vs reinicio real (agosto 2026)

**Pedido explícito del usuario**: después de modificar código de `NexoApi` y/o `NexoWeb`, correr esta limpieza completa (no solo `dotnet build`) antes de dar la tarea por terminada:
```powershell
cd C:\Produccion\NexoApi  # o NexoWeb
dotnet clean; Get-ChildItem -Path . -Include bin,obj -Recurse -Directory | Remove-Item -Recurse -Force; dotnet restore; dotnet build
```
Si el `Remove-Item` falla por archivos bloqueados, es porque Visual Studio SÍ tiene el proceso corriendo en ese momento — avisar al usuario, no forzar.

**"El sistema no toma los cambios" — causa real confirmada: procesos huérfanos de `NexoApi.exe`/`NexoWeb.exe`** que sobreviven al cerrar Visual Studio y se quedan ocupando el puerto (`7144`/`5272` en el caso real que se dio), sirviendo código viejo sin importar cuántas veces se reinicie VS, se recompile, o se pruebe en incógnito. Se descartó primero Hot Reload (sospecha inicial razonable pero incorrecta en este caso) y caché de navegador antes de encontrar el proceso zombie con `Get-Process`/`Get-NetTCPConnection`. Diagnóstico y arreglo:
```powershell
Get-Process -Name "NexoApi","NexoWeb" -ErrorAction SilentlyContinue | Select-Object Id, ProcessName, Path, StartTime
Get-NetTCPConnection -State Listen | Where-Object { $_.LocalPort -in 5000,5001,5272,7000,7097,7144 } | ForEach-Object {
    $p = Get-Process -Id $_.OwningProcess -ErrorAction SilentlyContinue
    [PSCustomObject]@{ Puerto = $_.LocalPort; PID = $_.OwningProcess; Proceso = $p.ProcessName; Ruta = $p.Path }
}
Stop-Process -Id <PID> -Force  # si aparece algo de Nexo* corriendo cuando el usuario cree que todo esta cerrado
```
**Si el usuario reporta "esto no aparece" después de un cambio de UI y ya descartó Hot Reload/caché (Detener+F5 real, navegador en incógnito), este chequeo de procesos huérfanos es el siguiente paso — no seguir buscando en el código sin antes descartar esto.** Verificar el fix directo contra la lógica/BD (ver patrón de arnés de consola en sección 21) para confirmar que el código en sí está bien antes de enfocarse en el entorno.

**Cache de imágenes de artículo en el navegador**: `<img src="api/catalogo/articulos/{id}/imagen">` no tenía ningún parámetro que cambiara — si el navegador llegaba a cachear una respuesta rota (ej. mientras existía el bug de Dapper+ValueTuple de la sección 20.30) o el usuario subía una imagen nueva, el `<img>` podía seguir mostrando lo viejo indefinidamente porque la URL nunca cambiaba. Se agregó un query param `?v={_cacheBust}` (un `long` de `DateTime.UtcNow.Ticks`) en las 5 URLs de imagen de artículo (`Articulos.razor` x2, `ConsultaStock.razor` x2, `ArticuloDialog.razor` x1) — en `Articulos.razor` (que sí sube imágenes) se recalcula justo después de un upload exitoso para forzar el refetch inmediato; en las pantallas de solo lectura (`ConsultaStock.razor`, `ArticuloDialog.razor`) es un valor fijo calculado una vez al cargar el componente, solo para invalidar cache de sesiones anteriores.

**Paleta modo claro (agosto 2026)**: `Surface`/`Background`/`AppbarBackground` en `NexoTheme.cs` y `--n-bg`/`--n-card` en `wwwroot/app.css` se oscurecieron un poco (`#FFFFFF` → `#FAFBFD` para tarjetas, `#F4F5F9` → `#EDEFF5` para el fondo) — pedido explícito del usuario ("el blanco es muy luminoso"). **Estos dos archivos deben moverse juntos**: `NexoTheme.cs` controla los componentes de MudBlazor (`MudPaper`, `MudCard`, etc.), `app.css` controla las clases custom `.nexo-*` (KPIs, tarjetas de item, etc.) — si se ajusta uno sin el otro quedan descoordinados.

## 23. Expansión a ERP+CRM completo — Fases 1 y 2 (agosto 2026)

El usuario pidió expandir NEXO más allá de Producción: **CRM** (contactos + bitácora de interacciones, sin pipeline de ventas por ahora), **RRHH** (directorio básico de personal, sin nómina/contabilidad — eso lo maneja en otro sistema aparte), y **Planificación** (demanda/capacidad de producción a futuro + metas comerciales, ambas). Se acordó ir módulo por módulo. **Fase 1 (RRHH) y Fase 2 (CRM) ya están construidas**; Planificación queda pendiente como próxima fase.

**Decisión de navegación confirmada con el usuario**: la app ya organiza el menú por módulos con `MudNavGroup` (Producción, Inventario, Compras, Catálogo, Administración) — cada módulo nuevo (Recursos Humanos, CRM, y después Planificación) sigue exactamente ese mismo patrón, no es un cambio de arquitectura. Ver `NavMenu.razor`.

**RRHH (Fase 1) — lo que se construyó**:
- Schema nuevo `Rrhh` con tabla `Rrhh.Empleados` (EmpleadoID, Nombres, Apellidos, Cargo, CentroCostoID NULL FK, FechaIngreso, Telefono, Email, Estado, FechaCreacion, **Foto**/**FotoContentType** VARBINARY(MAX)/nvarchar NULL) — **deliberadamente separada de `Seguridad.Usuarios`**: un empleado no necesariamente tiene login al sistema (ej. operarios de planta sin acceso a NEXO), y un usuario de sistema no necesariamente es empleado formal (ej. un consultor externo con acceso temporal). No confundir ni fusionar estas dos tablas.
- Backend: `NexoApi/Features/Rrhh/` (`RrhhService.cs`, `EmpleadosController.cs`, `Dtos/RrhhDtos.cs`) — mismo patrón CRUD que `CatalogoService`/`CentrosCostoController`. Rutas bajo `api/rrhh/empleados`, `[Authorize(Roles = "Administrador")]` únicamente (datos de personal son sensibles, no se abrió a otros roles).
- Frontend: `NexoWeb/Components/Pages/Rrhh/Empleados.razor` + `EmpleadoDialog.razor`, ruta `/rrhh/empleados`, mismo patrón que `CentrosCosto.razor`/`CentroCostoDialog.razor`. Nuevo grupo "Recursos Humanos" en `NavMenu.razor` (icono `Badge`), Admin-only.
- **Sin nómina, sin cálculo de horas/salario, sin documentos adjuntos, sin control de asistencia** — alcance explícitamente acotado a "saber quién trabaja dónde" por decisión del usuario. Si se pide expandir esto después (documentos, asistencia), son features nuevas, no bugs de esta fase.
- **Foto opcional por empleado (agregada justo después de la Fase 1)** — mismo patrón exacto que la imagen de artículo (`ArticuloDialog`/`Articulos.razor`, ver lección 20.29): `GET api/rrhh/empleados/{id}/foto` `[AllowAnonymous]` (un `<img src>` no manda `Authorization`), flujo de dos pasos crear-articulo-luego-subir-foto (`EmpleadoDialogResultado(Datos, FotoBase64, FotoContentType)`), y `RrhhService.ObtenerFotoEmpleadoAsync` usa el patrón de `record` privado para Dapper (NO `ValueTuple`, ver lección 20.30) desde el primer intento — no repitió el bug.

**CRM (Fase 2) — lo que se construyó**:
- **`Catalogo.Clientes` se movió a `Crm.Clientes`** vía `ALTER SCHEMA Crm TRANSFER Catalogo.Clientes` — esto preserva automáticamente el FK existente desde `Produccion.OrdenesProduccion.ClienteID` sin tocar esa tabla ni su código (confirmado con `sys.foreign_keys` antes y después: mismo FK, mismo nombre). **Si hay que mover una tabla de esquema de nuevo, usar `ALTER SCHEMA ... TRANSFER`, nunca crear tabla nueva + copiar datos a mano** — mucho más seguro cuando hay FKs de otras tablas apuntando ahí.
- `Crm.Clientes` ganó 2 columnas nuevas: `FuenteContacto` (Referido/Redes Sociales/Llamada en Frío/Página Web/Otro) y `TipoCliente` (Empresa/Persona Natural).
- Nueva tabla `Crm.Interacciones` (InteraccionID, ClienteID FK, Tipo, Notas, Fecha, UsuarioID NULL FK) — bitácora de llamadas/correos/reuniones por cliente.
- Backend: `NexoApi/Features/Crm/` (`CrmService.cs`, `CrmController.cs`, `Dtos/CrmDtos.cs`), rutas `api/crm/clientes` y `api/crm/interacciones`, Admin-only. Los métodos de Cliente se sacaron de `ICatalogoService`/`CatalogoService`/`CatalogoDtos.cs` — si algo referencia `ClienteItem` o `Catalogo.Clientes`, está desactualizado.
- `Features/Catalogo/ClientesYCentrosTrabajoController.cs` se quedó solo con Centros de Trabajo y Proveedores (el nombre de la clase no se cambió para no romper referencias, pero ya no incluye Clientes — el comentario en el archivo lo deja claro).
- Frontend: `NexoWeb/Components/Pages/Crm/` (`Clientes.razor`, `ClienteDialog.razor`, `InteraccionesDialog.razor`), ruta `/crm/clientes` (antes `/catalogo/clientes` — los archivos viejos en `Components/Pages/Catalogo/Clientes.razor`/`ClienteDialog.razor` se **eliminaron**, no se dejaron como código muerto). Nuevo grupo "CRM" en `NavMenu.razor` (icono `Handshake`), Admin-only. Botón "Bitácora" por cliente abre `InteraccionesDialog` (lista + registrar interacción nueva).
- `CrearOrden.razor` (Producción, selector de cliente MTO) y `BusquedaService.cs` (buscador global) actualizados a `api/crm/clientes`/`Crm.Clientes` — eran los únicos dos consumidores externos del módulo de Clientes.
- **Sin pipeline de oportunidades ni cotizaciones** — alcance acotado a contactos + bitácora, por decisión del usuario.

**Planificación (Fase 3) — ya construida**:
- Schema nuevo `Planificacion` con `DemandaProyectada` (forecast de producción por Articulo+CentroCosto+mes) y `MetasVenta` (meta comercial por CentroCosto+mes). `Periodo` siempre se guarda como el **primer día del mes** (ej. `2026-08-01`) — el frontend normaliza cualquier fecha elegida a eso antes de mandarla, para que agrupar/comparar por mes calendario sea directo.
- **Comparación contra lo real se calcula al vuelo en el SELECT (subquery correlacionada), no hay tabla de snapshot**: `CantidadReal` suma `Kardex.KardexMovimientos` con `TipoMovID` del código `ENTRADA_PT` (producción terminada real) para el mismo Articulo+CentroCosto+mes; `VentaReal` suma `Cantidad * PrecioVenta` (precio **actual** del artículo, no histórico — aproximación consciente) sobre movimientos `SALIDA_VENTA_VISIONS` del mismo CentroCosto+mes. Si se agregan más tipos de movimiento de entrada/salida de PT en el futuro, revisar si deben sumarse aquí también.
- Backend: `NexoApi/Features/Planificacion/` (`PlanificacionService.cs`, `PlanificacionController.cs`, `Dtos/PlanificacionDtos.cs`), rutas `api/planificacion/demanda` y `api/planificacion/metas-venta`, `[Authorize(Roles = "Administrador,SupervisorPlanta")]` (a diferencia de RRHH/CRM que son Admin-only, aquí SupervisorPlanta también necesita ver/cargar proyecciones de producción).
- Frontend: `NexoWeb/Components/Pages/Planificacion/` (`Demanda.razor`+`DemandaDialog.razor`, `MetasVenta.razor`+`MetaVentaDialog.razor`), rutas `/planificacion/demanda` y `/planificacion/metas-venta`. Cada fila muestra un chip de % de cumplimiento (verde ≥100%, amarillo ≥70%, rojo <70%). Nuevo grupo "Planificacion" en `NavMenu.razor` (ícono `Timeline`).
- Demanda Proyectada solo permite elegir artículos `TipoArticulo == "Producto Terminado"` (mismo criterio que Mapeo Articulos Visions) — Materia Prima/Insumos no se "proyectan" para vender/producir con este mecanismo.

**Las 3 fases de la expansión ERP+CRM quedaron completas** (RRHH, CRM, Planificación). Ver sección 24 para lo que siguió después (BI, Logística, Proyectos) el mismo día.

## 24. BI + Logística (TMS) + Gestión de Proyectos (agosto 2026)

Continuación de la expansión de la sección 23. El usuario pidió: renombrar el Dashboard a "Business Intelligence" con datos transversales de todos los módulos; un módulo de Logística tipo TMS ("Despachos, guías y control de rutas/entregas"); y Gestión de Proyectos. Se acotó alcance con el usuario antes de construir (igual que en CRM/RRHH/Planificación):
- **BI**: se agregaron KPIs de CRM, RRHH, Planificación e Inventario (todas las opciones que ofrecí, el usuario las quería todas).
- **Logística (TMS)**: solo despachos + guías, **sin vehículos ni planeación de rutas** (fase inicial).
- **Proyectos**: proyectos + tareas + presupuesto/costos (el alcance más grande de las 3 opciones que ofrecí, no el mínimo).

**Decisión sobre Traspasos**: el usuario preguntó si Traspasos debía moverse a Logística. Se decidió que **no** — Traspasos (`Inventario`) son movimientos internos entre bodegas propias, sin cliente/ruta/guía; Logística es para despachos a clientes externos. Se mantienen como módulos separados, sin fusionar.

### Business Intelligence (rename + expansión transversal)

- **Solo se renombró la parte visible al usuario** (`NavMenu.razor`: "Dashboard" → "Business Intelligence"; `Dashboard.razor`: `<PageTitle>`, `<h1>`, módulo del hero). **La ruta (`/`), el namespace C# (`Features/Dashboard`), y las rutas de API (`api/dashboard/*`) NO se renombraron** — es una decisión de ingeniería consciente para no romper nada que ya funcionaba (botones de exportación Excel/PDF, gráficos, etc.) solo por un cambio de nombre visual. Si se busca "BI" en el código y no aparece, es porque vive bajo `Dashboard` a propósito.
- Nueva sección "Resumen General" en `Dashboard.razor`, con 4 tarjetas KPI nuevas: Clientes Nuevos (CRM, últimos 30 días + interacciones), Empleados Activos (RRHH, por Centro de Costo), Cumplimiento Demanda/Venta (Planificación, mes actual), Valor de Stock + Alertas (Inventario).
- Backend: 4 métodos nuevos en `DashboardService.cs`/`DashboardController.cs` (`ObtenerResumenCrmAsync`, `ObtenerEmpleadosPorCentroCostoAsync`, `ObtenerResumenPlanificacionAsync`, `ObtenerResumenInventarioAsync`), endpoints `api/dashboard/resumen-crm`, `api/dashboard/empleados-por-centro-costo`, `api/dashboard/resumen-planificacion`, `api/dashboard/resumen-inventario`.
- **`resumen-crm` y `empleados-por-centro-costo` son `[Authorize(Roles = "Administrador")]`** (más restrictivo que el resto del Dashboard, que es `Administrador,SupervisorPlanta,Bodeguero`) porque CRM y RRHH son Admin-only en sus propias pantallas — mismo criterio debe mantenerse ahí. `resumen-planificacion`/`resumen-inventario` sí son visibles para todos los roles del Dashboard.
- **El frontend carga estos 4 resúmenes en una llamada SEPARADA (`CargarResumenGeneralAsync`) del `Task.WhenAll` principal**, con su propio try/catch por HttpRequestException — así, cuando SupervisorPlanta/Bodeguero reciben 403 en CRM/RRHH, esas 2 tarjetas quedan en 0 en vez de tumbar el Dashboard completo con un error. Si se agregan más resúmenes restringidos por rol, seguir este mismo patrón (nunca meterlos en el `Task.WhenAll` que ya tiene su propio catch-all).
- `Crm.Clientes` ganó columna `FechaCreacion` (no existía desde la migración de Catalogo) — necesaria para contar "clientes nuevos" por período.

### Logística (TMS) — Despachos y Guías

- Schema nuevo `Logistica` con `Despachos` (ClienteID FK, CentroCostoID FK, BodegaOrigenID FK, Direccion, Observaciones, Estado, FechaDespacho, FechaEntrega, UsuarioID) y `DespachoDetalle` (líneas: ArticuloID + Cantidad). `NumeroGuia` **no es una columna** — se genera en el `SELECT` como `'GUIA-' + RIGHT('000000' + CAST(DespachoID AS VARCHAR), 6)`.
- **Un despacho SÍ descuenta stock real** (a diferencia de un simple registro documental) — se decidió así porque es un movimiento físico real de mercancía, igual de real que una venta de Visions o un traspaso. Nuevo tipo de movimiento Kardex `SALIDA_DESPACHO` (Signo -1).
- **`Logistica.sp_CrearDespacho`** — SP nuevo (patrón multi-línea, no hay TVP registrado): recibe las líneas como **JSON** (`@LineasJson NVARCHAR(MAX)`, parseado con `OPENJSON` en el SP), valida stock suficiente de TODAS las líneas ANTES de tocar nada (a diferencia de `sp_ProcesarEventoEntrante`, aquí SÍ se rechaza si no alcanza — es un despacho creado por un usuario interno, no una venta externa ya consumada), y hace FEFO por cada línea igual que `sp_ProcesarEventoEntrante`/`sp_CrearYEnviarTraspaso` (cursor anidado: uno por línea, uno por lote dentro de cada línea). **Verificado con una prueba real dentro de una transacción con ROLLBACK** (Cliente/Artículo/Bodega reales) antes de dar el trabajo por terminado — confirmó stock descontado correctamente y Kardex generado, sin dejar datos de prueba.
- Backend: `NexoApi/Features/Logistica/` (`LogisticaService.cs` usa `System.Text.Json.JsonSerializer.Serialize` para las líneas antes de llamar el SP vía Dapper `CommandType.StoredProcedure`), rutas `api/logistica/despachos`, `[Authorize(Roles = "Administrador,Bodeguero")]`.
- Frontend: `NexoWeb/Components/Pages/Logistica/` (`Despachos.razor`, `CrearDespachoDialog.razor` con líneas dinámicas agregar/quitar, `DetalleDespachoDialog.razor`). Botón "Confirmar Entrega" cambia Estado `DESPACHADO` → `ENTREGADO` y setea `FechaEntrega`.
- Solo Producto Terminado es despachable (mismo criterio que Planificación/Mapeo Visions).
- **Ajuste de permisos necesario**: como esta página permite Bodeguero (y Proyectos permite SupervisorPlanta) pero `api/crm/clientes` y `api/rrhh/empleados` (GET) eran Admin-only, se abrieron esos DOS endpoints de lectura (NO creación/edición) a esos roles adicionales — ver `CrmController.cs`/`EmpleadosController.cs`, comentado en el código. Si se agrega un módulo nuevo que necesite leer Clientes o Empleados con un rol distinto, seguir el mismo patrón (override de `[Authorize]` a nivel de acción, no aflojar el controller completo).

#### Logística v2 — "nivel profesional" (mismo día, a pedido explícito del usuario)

El usuario pidió llevar cada fase "a un nivel profesional" — se acordó con él enfocarse en **profundidad funcional + validaciones robustas**, un módulo a la vez, empezando por Logística (por ser el único de los 6 módulos nuevos que ya toca inventario y dinero real).

- **`Logistica.sp_AnularDespacho`** (SP nuevo) — revierte un despacho `DESPACHADO` (no `ENTREGADO` ni ya `ANULADO`): por cada movimiento `SALIDA_DESPACHO` que generó el despacho original (identificados por `ObservacionDetallada = 'Despacho #N'`, no hay FK directa Kardex→Despacho), devuelve la cantidad exacta al mismo lote/bodega y genera un movimiento `ENTRADA_ANULACION_DESPACHO` (Signo +1, nuevo tipo Kardex) compensatorio. Marca `Estado='ANULADO'`, `MotivoAnulacion`, `FechaAnulacion`, `UsuarioAnulaID` (3 columnas nuevas en `Logistica.Despachos`). **Verificado con una prueba real de ciclo completo** (crear → anular, dentro de una transacción con `ROLLBACK`): confirmó que el stock final coincide exactamente con el stock antes de crear el despacho.
- **`sp_CrearDespacho` ganó 5 validaciones nuevas**, todas con mensaje específico (antes solo existía la de stock, con mensaje genérico "una o más líneas"):
  1. Cliente debe existir y estar activo (`THROW 56004`)
  2. La bodega de origen debe pertenecer al Centro de Costo elegido (`THROW 56005`)
  3. No se puede repetir el mismo `ArticuloID` en dos líneas del mismo despacho (`THROW 56006`)
  4. Las cantidades deben ser > 0 (`THROW 56007`)
  5. El mensaje de stock insuficiente ahora **nombra el SKU y nombre exacto** del/los artículo(s) que faltan (antes solo decía "una o más líneas") — usa `STRING_AGG` con JOIN a `Catalogo.Articulos`
  - Las 5 se probaron una por una contra la base real (todas fallan ANTES de `BEGIN TRANSACTION`, así que no hace falta wrappearlas en un `ROLLBACK` — no llegan a tocar nada).
- Backend: `LogisticaService.AnularDespachoAsync` + endpoint `POST api/logistica/despachos/{id}/anular`, mismo rol `Administrador,Bodeguero` que el resto del módulo.
- Frontend: botón "Anular" (solo visible si `Estado == DESPACHADO`) abre `AnularDespachoDialog.razor` (exige motivo, advierte que es irreversible) antes de llamar al endpoint. Filtro por Estado (`DESPACHADO`/`ENTREGADO`/`ANULADO`) en `Despachos.razor`. Chip de estado ahora tiene 3 colores (antes 2): verde=Entregado, rojo=Anulado, azul=Despachado.
- **Protección contra doble clic**: el botón "Nuevo Despacho" se deshabilita (`_creando`) mientras la petición de creación está en vuelo, para que un doble clic accidental no cree dos despachos idénticos.
- **Validación de artículo repetido también en el frontend** (`CrearDespachoDialog.razor`), antes de llamar al servidor — el SP la valida igual (es la fuente de verdad), pero avisar en el cliente da feedback inmediato sin esperar el viaje de red.

### Gestión de Proyectos

- Schema nuevo `Proyectos` con `Proyectos` (Nombre, ClienteID NULL FK, CentroCostoID NULL FK, Descripcion, FechaInicio, FechaFin, Estado, Presupuesto), `Tareas` (ProyectoID FK, Titulo, ResponsableID NULL FK → `Rrhh.Empleados`, Estado, FechaLimite), `Costos` (ProyectoID FK, Tipo `MANO_OBRA`/`MATERIAL`/`OTRO`, Descripcion, Valor, EmpleadoID NULL FK, ArticuloID NULL FK, UsuarioID).
- **Los costos son un valor `$` ingresado manualmente por el usuario, NO se calculan automático** desde horas trabajadas (RRHH) ni desde consumo real de inventario — es una decisión consciente de alcance para la primera versión. `EmpleadoID`/`ArticuloID` en `Costos` son solo de **trazabilidad** (para saber a quién/qué se refiere ese costo), no disparan ningún movimiento de Kardex ni afectan nómina.
- Backend: `NexoApi/Features/Proyectos/` (`ProyectosService.cs`, `ProyectosController.cs`), rutas `api/proyectos`, `api/proyectos/tareas`, `api/proyectos/costos`, `[Authorize(Roles = "Administrador,SupervisorPlanta")]`. `CostoTotal`/`TotalTareas`/`TareasCompletadas` en `ProyectoItem` son subqueries correlacionadas en el `SELECT` de `ListarProyectosAsync` (mismo patrón que Planificación — sin tabla de snapshot).
- Frontend: `NexoWeb/Components/Pages/Proyectos/` — `Proyectos.razor` (tarjetas con % de costo vs presupuesto), `ProyectoDialog.razor` (crear/editar datos básicos), `GestionProyectoDialog.razor` (diálogo con tabs "Tareas"/"Costos", formularios inline para agregar de cada uno, cambio de estado de tarea directo desde la tabla). Ruta `/proyectos`.

## 25. CRM v2 — "nivel profesional" (agosto 2026)

Siguiendo el mismo plan de "llevar cada fase a un nivel profesional" (sección 24), el usuario pidió para CRM no solo validaciones sino **funcionalidad nueva de fondo**: "clientes es de crm entonces un apartado de contacto bien elaborado". Se formuló el alcance con el usuario en dos rondas de `AskUserQuestion` (4 opciones máx. cada una). El usuario seleccionó **todo lo ofrecido** (A-F) más pidió correo/WhatsApp/Leads/marketing automation — se acotó con él a: **"orden 1" (CRM núcleo A-F + Leads, sin dependencias externas) y "orden 3" (marketing automation) ahora; "orden 2" (correo/WhatsApp reales) queda explícitamente en pausa**. "Marketing automation" se acotó a **alertas internas de clientes fríos** (sin ningún envío real de correo/WhatsApp — no hay integración de mensajería en este alcance) para poder cumplir "orden 3" sin depender de "orden 2".

**Piezas construidas (A-F + Leads)**:
- **A) Múltiples contactos por cliente**: tabla nueva `Crm.Contactos` (ContactoID, ClienteID FK, Nombres, Cargo, Telefono, Email, EsPrincipal bit, Estado bit, FechaCreacion). Se migró el dato del campo suelto `Contacto` (texto) de los clientes existentes a un registro en `Crm.Contactos` con `EsPrincipal=1`, y **la columna `Contacto` dejó de usarse** (no se eliminó de la tabla, pero ya no se lee/escribe desde código — el campo real es `Crm.Contactos`). Al crear/editar un contacto con `EsPrincipal=true`, `CrmService.CrearContactoAsync`/`ActualizarContactoAsync` usan una **transacción** para desmarcar cualquier otro contacto principal del mismo cliente antes de marcar el nuevo — garantiza máximo un principal por cliente a nivel de aplicación (no hay constraint en BD para esto).
- **B) Responsable comercial**: `Crm.Clientes.ResponsableID` (FK → `Rrhh.Empleados`, NULL). Mismo patrón ya usado en `Proyectos.Tareas.ResponsableID`. Filtro por Responsable en `Clientes.razor`.
- **C) Historial unificado**: `CrmService.ObtenerHistorialAsync` hace `UNION ALL` de `Crm.Interacciones` + `Produccion.OrdenesProduccion` (filtradas por `ClienteID`) + `Logistica.Despachos` (filtradas por `ClienteID`), ordenado por fecha DESC — un solo timeline por cliente (pedidos + despachos + bitácora), sin tabla nueva.
- **D) Seguimiento y alertas de clientes fríos** (incluye el alcance acotado de "marketing automation"): `Crm.Clientes.ProximoContacto` (DATE NULL) se puede agendar desde la pestaña "Bitácora" al registrar una interacción. Endpoint `GET api/crm/clientes-frios?diasSinContacto=30` (`ListarClientesFriosAsync`) devuelve clientes sin interacción reciente. **Se muestra en Business Intelligence** (`Dashboard.razor`, tarjeta "Clientes Fríos (CRM)"): `MudPaper` con tabla (Cliente/Responsable/Última Interacción/Próximo Contacto) y botón "Ver en CRM" que navega a `/crm/clientes` (no abre el diálogo de un cliente específico — el Dashboard no carga la lista completa de clientes, solo la de fríos). Se oculta por completo si no hay clientes fríos (`@if (_clientesFrios.Count > 0)`). Se carga en `CargarResumenGeneralAsync()`, mismo try/catch que `_resumenCrm` (Admin-only, 403 esperado para SupervisorPlanta/Bodeguero, queda en lista vacía sin romper el resto del Dashboard).
- **E) Documentos adjuntos**: tabla nueva `Crm.ClienteDocumentos` (DocumentoID, ClienteID FK, TipoDocumento [RUT/CAMARA_COMERCIO/CONTRATO/OTRO], NombreArchivo, ContentType, Archivo VARBINARY(MAX), FechaSubida, UsuarioID FK), límite 5MB validado en el controller. **Descarga NO es `[AllowAnonymous]`** (a diferencia de imágenes de artículo/empleado que sí lo son, porque van en `<img src>`): usa `ApiClient.GetBytesAsync()` autenticado + `DotNetStreamReference` + JS `nexoDescargarArchivo` (mismo patrón que las exportaciones del Dashboard) — un RUT o contrato nunca queda expuesto sin autenticación. Bug de Dapper evitado usando `private record DocumentoArchivo(byte[] Archivo, string ContentType, string NombreArchivo)` en vez de `ValueTuple` (ver lección 20.30).
- **F) Validación de NIT duplicado + búsqueda avanzada**: índice único filtrado `UQ_Clientes_NIT` sobre `Crm.Clientes(NIT) WHERE NIT IS NOT NULL AND NIT <> ''` (permite muchos NULL, rechaza NIT no vacío repetido). **Requirió `SET QUOTED_IDENTIFIER ON` explícito** antes del `CREATE UNIQUE INDEX` — el default de `sqlcmd` lo tiene OFF, lo cual falla con error 1934 en índices filtrados. Búsqueda avanzada = filtros combinables por Responsable/TipoCliente/FuenteContacto en `Clientes.razor` (client-side sobre la lista ya cargada, sin nuevo endpoint).
- **Leads (pipeline de prospectos)**: tabla nueva `Crm.Leads` (LeadID, Nombre, Empresa, Telefono, Email, FuenteContacto, Etapa nvarchar(20) default `NUEVO` [NUEVO/CONTACTADO/CALIFICADO/CONVERTIDO/DESCARTADO], Notas, ResponsableID FK, ClienteIDConvertido NULL FK → `Crm.Clientes`, FechaCreacion, FechaConversion NULL). Un Lead `CONVERTIDO` **no se puede editar** (`CrmService.ActualizarLeadAsync` lanza `InvalidOperationException` si `Etapa == "CONVERTIDO"`). `ConvertirLeadAsync` es una **transacción**: crea un `Cliente` nuevo con los datos del Lead, marca el Lead como `CONVERTIDO` con `FechaConversion` y `ClienteIDConvertido`. Frontend nuevo `NexoWeb/Components/Pages/Crm/Leads.razor` + `LeadDialog.razor`, ruta `/crm/leads`, botón "Convertir a Cliente" solo visible en Etapa `CALIFICADO`. Link agregado al `MudNavGroup Title="CRM"` en `NavMenu.razor`.

**Frontend — reestructuración de la gestión de cliente**: `InteraccionesDialog.razor` (fase 1) se **eliminó** y su contenido se absorbió como la pestaña "Bitácora" dentro de un diálogo unificado nuevo, `GestionClienteDialog.razor`, con 4 tabs (`MudTabs`): Contactos, Bitácora, Historial, Documentos. El botón "Bitácora" en `Clientes.razor` se renombró a "Gestionar" y ahora abre este diálogo unificado.

**Explícitamente diferido/en pausa** (no construir sin que el usuario lo retome primero): envío real de correos electrónicos, automatización de WhatsApp (API oficial de Meta requiere cuenta de negocio verificada + proveedor intermediario como Twilio/360dialog + costo por mensaje — sin eso, solo sería posible un botón `wa.me` manual, mismo patrón ya usado en Ayuda/Configuración), y marketing automation con envíos reales (dependía de que exista infraestructura de correo primero).

**Actualización (mismo día)**: la tarjeta de clientes fríos SÍ se construyó — ver sección 25.1.

### 25.1 — Tarjeta "Clientes Fríos" en Business Intelligence

`Dashboard.razor` gano una tarjeta `MudPaper` ("Clientes Fríos (CRM)") que consume `GET api/crm/clientes-frios`, con tabla (Cliente/Responsable/Última Interacción/Próximo Contacto) y botón "Ver en CRM" que navega a `/crm/clientes` (no abre el diálogo de un cliente específico — el Dashboard no carga la lista completa de clientes). Se oculta si no hay clientes fríos. Se carga en `CargarResumenGeneralAsync()`, mismo try/catch que `_resumenCrm` (Admin-only, 403 esperado para SupervisorPlanta/Bodeguero).

## 26. RRHH v2 + Planificación v2 — "nivel profesional" (agosto 2026)

Continuación del plan de "llevar cada fase a un nivel profesional" (secciones 24-25). El usuario pidió construir TODO lo ofrecido en ambos módulos (formulado con `AskUserQuestion`, 2 preguntas por módulo, 4 opciones máx. cada una) y "planifiquemos todo lo que debe llevar" antes de construir.

**Bug real encontrado y corregido de paso**: `DashboardService.ObtenerResumenPlanificacionAsync` (sección 24) tenía un patrón SQL roto — `AVG(CASE WHEN ... THEN (subconsulta con SUM correlacionada) END)` — que SQL Server rechaza con error 130 ("Cannot perform an aggregate function on an expression containing an aggregate or a subquery") **siempre que se ejecuta**, sin importar si hay datos. Confirmado standalone contra la BD real. Este bug ya existía en producción (tarjeta "Cumplimiento Demanda" del Dashboard fallando silenciosamente, atrapada por el try/catch de `CargarResumenGeneralAsync`). **Patrón correcto**: materializar el valor por fila en una tabla derivada (`SELECT CASE ... AS Cumplimiento FROM ... ) x`) y recién ahí aplicar `AVG()` en la consulta externa — nunca envolver un `AVG()`/`SUM()` externo directamente alrededor de una expresión que contiene una subconsulta correlacionada con su propio agregado. Corregido y verificado standalone contra la BD real. **Si se escribe una consulta nueva con este patrón (agregado sobre CASE con subconsulta agregada), usar SIEMPRE la tabla derivada** — ya se aplicó también en `PlanificacionService.ListarDesviacionesAsync` y `ObtenerHistoricoCumplimientoAsync` (ver abajo), que tenían el mismo problema antes de corregirlo.

### RRHH v2

- **Cargos y Departamentos formales**: tablas nuevas `Rrhh.Departamentos` y `Rrhh.Cargos` (Cargo pertenece opcionalmente a un Departamento). `Rrhh.Empleados.Cargo` (texto libre) se reemplazó por `CargoID` FK — el único valor existente ("Desarrollador") se migró a un Cargo real. La columna `Cargo` vieja se dejó en la tabla sin eliminar pero ya no se usa desde el código (mismo criterio que `Crm.Clientes.Contacto`). Página nueva `NexoWeb/Components/Pages/Rrhh/CargosDepartamentos.razor` (`/rrhh/cargos`, 2 tabs).
- **Historial laboral**: tabla nueva `Rrhh.HistorialLaboral`, **se genera automático** (no hay POST manual) dentro de `RrhhService.ActualizarEmpleadoAsync` — compara `CargoID`/`CentroCostoID` ANTES vs DESPUÉS del `UPDATE`, en una transacción, e inserta una fila por cada campo que cambió con los nombres (no los IDs) de antes/después.
- **Organigrama**: `Rrhh.Empleados.JefeDirectoID` (auto-FK, NULL). `ActualizarEmpleadoAsync` valida dos cosas antes de guardar: (1) un empleado no puede ser su propio jefe, (2) el nuevo jefe no puede ser subordinado directo o indirecto del empleado editado (deteccion de ciclos vía CTE recursivo `WITH Subordinados AS (...)`) — si lo es, lanza `InvalidOperationException` (409 Conflict). **Verificado con una prueba real de ciclo dentro de una transacción con ROLLBACK**: confirmó `EsCiclo = 1` para el caso que debía bloquearse. Frontend: `NexoWeb/Components/Pages/Rrhh/Organigrama.razor` (`/rrhh/organigrama`) + `OrganigramaRama.razor` (componente recursivo: un nodo se renderiza a sí mismo y a sus hijos vía `Todos.Where(n => n.JefeDirectoID == Nodo.EmpleadoID)`).
- **Documentos de empleado**: tabla nueva `Rrhh.EmpleadoDocumentos`, mismo patrón exacto que `Crm.ClienteDocumentos` (descarga autenticada, no `[AllowAnonymous]`, límite 5MB, `private record DocumentoArchivo` para evitar el bug de Dapper+ValueTuple).
- **Ausencias y Vacaciones**: tabla nueva `Rrhh.Ausencias` (Tipo VACACIONES/INCAPACIDAD/PERMISO/OTRO, Estado PENDIENTE/APROBADA/RECHAZADA). **Sin ningún cálculo de nómina** — solo control de disponibilidad, por instrucción explícita del usuario (nómina/contabilidad siempre fuera de alcance). Se registran desde la pestaña "Ausencias" en `GestionEmpleadoDialog`; se aprueban/rechazan desde la página global nueva `NexoWeb/Components/Pages/Rrhh/Ausencias.razor` (`/rrhh/ausencias`, filtro por Estado).
- **Evaluaciones de desempeño**: tabla nueva `Rrhh.Evaluaciones` (Calificacion `DECIMAL(3,1)` de 1.0 a 5.0, validado en el backend, ResponsableID opcional FK → `Rrhh.Empleados`). Sin vínculo a compensación.
- **Capacitaciones**: tabla nueva `Rrhh.Capacitaciones` (con `FechaVencimiento` opcional — la UI resalta en rojo si ya venció).
- **Frontend — diálogo unificado**: `GestionEmpleadoDialog.razor` (nuevo), mismo patrón que `GestionClienteDialog.razor` de CRM v2 — 5 tabs (`MudTabs`): Historial Laboral, Documentos, Ausencias, Evaluaciones, Capacitaciones. Se abre con el botón "Gestionar" en `Empleados.razor` (antes solo tenía "Editar").
- **`EmpleadoDialog.razor`**: el campo `Cargo` (texto libre) se reemplazó por un `MudSelect` de `Cargos` (mostrando también su Departamento); se agregó `MudSelect` de "Jefe Directo" (excluye al propio empleado en edición).
- Controllers nuevos/ampliados: `EmpleadosController.cs` ganó `/historial`, `/documentos`, `/evaluaciones`, `/capacitaciones`, `/organigrama`; controller nuevo `RrhhCatalogosController.cs` (`api/rrhh/departamentos`, `api/rrhh/cargos`, `api/rrhh/ausencias`) para los recursos que no giran alrededor de un solo `EmpleadoID`.

### Planificación v2

- **Alertas de desviación**: `PlanificacionService.ListarDesviacionesAsync(umbral)` — por Centro de Costo (no promediado global), cumplimiento de Demanda y Venta del mes actual, filtrado a los que están por debajo del umbral (default 70%). Mismo patrón de "alerta interna" que Clientes Fríos — **solo detecta, no envía nada**. Se muestra en BI (`Dashboard.razor`, tarjeta "Desviaciones de Planificación"), cargada junto con `_resumenPlanificacion`/`_resumenInventario` (mismo try/catch, visible para Administrador/SupervisorPlanta).
- **Comparativo histórico multi-mes**: `PlanificacionService.ObtenerHistoricoCumplimientoAsync(meses)` trae la serie completa (default 12 meses) de cumplimiento promedio de Demanda y Venta por mes — antes solo existía el mes actual. Se muestra como tabla en la parte superior de `Demanda.razor` (`/planificacion/demanda`).
- **Proyección sugerida**: `GET api/planificacion/demanda/sugerencia?articuloId=&centroCostoId=&periodo=` calcula el promedio de lo realmente producido (`ENTRADA_PT`) en los 3 meses calendario anteriores al período elegido. Botón "Usar sugerencia" en `DemandaDialog.razor` (solo visible al crear, cuando Artículo+Centro de Costo+Mes ya están elegidos) rellena el campo `CantidadProyectada` — el usuario puede editarlo después, **nunca se guarda automático**.
- **Versionado de metas**: tabla nueva `Planificacion.MetasVentaHistorial`. `PlanificacionService.ActualizarMetaVentaAsync` ahora es una **transacción**: antes del `UPDATE`, inserta el valor ANTERIOR (`MetaValor`/`Notas`) en el historial con el `UsuarioID` de quien hizo el cambio. Botón "Historial" nuevo en `MetasVenta.razor` abre `HistorialMetaVentaDialog.razor` (lista de versiones anteriores). **Verificado con una prueba real dentro de una transacción con ROLLBACK**: crear meta → insertar historial → actualizar meta, confirmando que ambas tablas quedan consistentes.
- `PlanificacionController` ganó `UsuarioActualId` (mismo patrón `ClaimTypes.NameIdentifier` que `CrmController`/`EmpleadosController`) para poder pasar quién hizo cada cambio de meta al historial.

## 27. Sidebar con submenús flotantes (flyout) + Favoritos (agosto 2026)

El usuario pidió cambiar el menú lateral de acordeón (subitems empujando el resto hacia abajo, `MudNavGroup`) a submenús flotantes que aparecen a un lado al pasar el cursor o hacer click (como HubSpot), manteniendo los mismos colores, y agregar un apartado "Favoritos" con un botón de marcador en cada subpágina para guardarla ahí.

- **`NavFlyoutGroup.razor`** (nuevo, `Components/Layout/`) — reemplaza a `MudNavGroup`. Envuelve un `MudMenu` (mismo componente que ya usan Notificaciones/PerfilMenu en la barra superior — se porta vía `MudPopoverProvider`, así el panel nunca queda recortado por el `overflow` del sidebar). `ActivatorContent` es la fila del grupo (ícono + texto + chevron); el click nativo de `MudMenu` ya abre/cierra el menú (cubre "presionar la pestaña"). Para el hover se llama a mano `MudMenu.OpenMenuAsync(new EventArgs(), temporary: true)` en `@onmouseenter` del trigger (`temporary:true` = sin overlay de fondo, pensado exactamente para menús que solo viven mientras el cursor está encima) y `CloseMenuAsync()` en `@onmouseleave` con un delay de 250ms cancelable (`CancellationTokenSource`) para poder cruzar el espacio hasta el panel sin que se cierre solo; el panel también tiene su propio `@onmouseenter`/`@onmouseleave` que cancela/reprograma el mismo cierre.
- **`NavFlyoutLink.razor`** (nuevo) — una fila del panel: `NavLink` (el de Microsoft, no `MudNavLink` — necesitábamos `Match="NavLinkMatch.Prefix"` con clase `active` automática) + `MudIconButton` de marcador (`Bookmark`/`BookmarkBorder`) que alterna favorito sin navegar (es un botón hermano del link, no anidado, así no hay conflicto de click).
- **Favoritos**: se guardan como **JSON en la tabla genérica `Seguridad.PreferenciasUsuario`** (clave `"Favoritos"`, valor `[{"Href":"...","Etiqueta":"..."}]`) — mismo mecanismo ya usado para `TemaOscuro`/`VistaListado`/`MostrarAyuda`, sin tabla nueva. **Requirió ampliar `Seguridad.PreferenciasUsuario.Valor` de `NVARCHAR(50)` a `NVARCHAR(MAX)`** (ya ejecutado) — el tamaño viejo alcanzaba para los valores simples anteriores pero no para una lista. `PreferenciasState.cs` ganó `Favoritos` (deserializa el JSON), `EsFavorito(href)`, `ToggleFavoritoAsync(href, etiqueta)` (reusa el `EstablecerAsync` privado que ya existía — actualiza el diccionario en memoria, dispara `OnCambio`, persiste a la API).
- `NavMenu.razor` reescrito completo: el grupo "Favoritos" va primero, listando `Preferencias.Favoritos` (vacío → mensaje de ayuda); todos los `MudNavGroup`/`MudNavLink` viejos pasaron a `NavFlyoutGroup`/`NavFlyoutLink`; los 2 links planos de nivel superior (Business Intelligence, Proyectos) ahora son un `NavLink` de Microsoft con la misma clase visual del trigger (sin flyout, sin botón de favorito — no son "subpáginas" de nada). La lógica de `AuthorizeView`/roles se mantuvo idéntica a como estaba, solo se reemplazaron los componentes visuales.
- `NavMenu.razor.css` reescrito completo con las clases nuevas (`.nexo-navflyout__*`), mismo esquema de color que ya existía (fondo `#13131F`/`#1A1A2C`, texto `#9B9BB4`/`#E0E0F0`, activo con degradado morado `#7C5CFF → #5A3BFF`) — el panel flotante usa `PopoverClass`/`ListClass` de `MudMenu` para poder apuntarle con `::deep`.
- **No verificado visualmente en navegador** — por regla del usuario, los cambios de UI se validan solo con `dotnet build` salvo que pida verlo corriendo. El comportamiento de hover/click y el posicionamiento exacto del flyout debe confirmarse en la app real.

### 27.1 — Corrección: varios flyouts abiertos a la vez + rediseño visual (mismo día)

Primera versión tenía 2 problemas reales (reportados por el usuario con captura): (1) pasar el cursor rápido por varios grupos dejaba **varios paneles abiertos y apilados al mismo tiempo** (cada `NavFlyoutGroup` cerraba con su propio timer independiente, sin coordinación entre grupos); (2) el diseño se veía "cortado" — sin separación entre título y links, botón de favorito apretado contra el texto sin espacio reservado, sin tarjeta claramente diferenciada del fondo.

- **`NavFlyoutCoordinator.cs`** (nuevo, clase C# plana, no componente) — una sola instancia se crea en `NavMenu.razor` y se pasa a todos los `NavFlyoutGroup` via `<CascadingValue Value="_coordinador">`. Cada grupo se registra en `MudMenu.OpenChanged` (dispara sin importar si se abrió por hover o por click): al abrirse, `Coordinador.Registrar(this)` cierra inmediatamente (`CerrarAhoraAsync()`, sin el delay de 250ms pensado para cruzar el mouse) cualquier otro grupo que estuviera abierto. Así solo hay un panel visible a la vez, sin importar qué tan rápido se mueva el cursor entre triggers.
- **Rediseño del panel** (`NavMenu.razor.css`): el `PopoverClass`/`ListClass` de `MudMenu` ahora quedan transparentes (sin fondo/sombra propios) y la tarjeta visual real es un `<div class="nexo-navflyout__panel">` interno con ancho fijo (240px), fondo `#1C1C30` (un tono más claro que el sidebar `#13131F`, para que se note como capa flotante), borde sutil, sombra marcada y esquinas redondeadas — separado con más "aire" del trigger. Título del grupo con `border-bottom` (línea divisoria clara antes de los links) y color morado de acento en vez de gris plano.
- Cada fila (`.nexo-navflyout__item`) ahora resalta como bloque completo al hover (texto + botón de marcador juntos, no cada uno por separado), y el icono de marcador queda con `opacity:0.55` por defecto (descubrible pero no compite visualmente) subiendo a opacidad completa al pasar el cursor sobre la fila.
- **Favoritos vacío**: ya no es un `NavFlyoutGroup` interactivo — es una fila estática (`div` con clase `nexo-navflyout__trigger--disabled`, `opacity:0.45`, sin hover ni cursor de acción) que ni siquiera monta el `MudMenu` por debajo. En cuanto hay ≥1 favorito, `NavMenu.razor` renderiza el `NavFlyoutGroup` real. Se agregó también un separador visual (`.nexo-navflyout__divider`) entre Favoritos y el resto del menú.

### 27.2 — Vuelta atrás: el usuario no quiso el flyout, favoritos pasan a botón por página (mismo día)

Tras ver el resultado, el usuario pidió **revertir el sidebar al diseño de acordeón original** (`MudNavGroup`, subitems empujando hacia abajo) — no le gustó el flyout. Los favoritos se mantienen, pero el botón de marcador **ya no vive en el menú lateral**: ahora es un botón dentro de cada subpágina, junto a su título.

- **`NavFlyoutGroup.razor`, `NavFlyoutLink.razor`, `NavFlyoutCoordinator.cs` se ELIMINARON** (código muerto, ya no se usan). `NavMenu.razor` y `NavMenu.razor.css` volvieron exactamente al diseño de acordeón de antes de la sección 27 (mismas clases `.mud-nav-link`/`.mud-nav-group`).
- **`NavMenu.razor`** ganó un `MudNavGroup Title="Favoritos"` al inicio, pero **solo se renderiza si `Preferencias.Favoritos.Count > 0`** (si no hay ninguno, no aparece nada en el menú — cumple "que se active solo si tiene al menos un favorito"). Sin botón de marcador ahí — solo lista los links guardados.
- **`Components/Shared/BotonFavorito.razor`** (nuevo) — `MudIconButton` (Bookmark/BookmarkBorder) que recibe `Href`/`Etiqueta` como parámetros y llama a `PreferenciasState.ToggleFavoritoAsync` (el mismo mecanismo de la sección 27, sin cambios ahí). Se agregó junto al `<MudText Typo="Typo.h5">` de **24 subpáginas** (todas las que cuelgan de un grupo en el menú), envuelto en un `<div class="d-flex align-center mb-4">` para alinearlo con el título. **No se agregó** en Business Intelligence (`/`) ni Proyectos (`/proyectos`) — son links planos de nivel superior, no "subpáginas" de ningún grupo, mismo criterio que ya se había usado en la versión flyout.
- Si se agrega una subpágina nueva a futuro, replicar el mismo patrón: `<div class="d-flex align-center mb-4" style="gap: 0.25rem;"><MudText Typo="Typo.h5">Titulo</MudText><BotonFavorito Href="/ruta" Etiqueta="Titulo" /></div>` (ya no lleva `Class="mb-4"` en el `MudText`, se movió al div contenedor).

## 28. Proyectos v2 — "nivel profesional", el último módulo pendiente (agosto 2026)

Con BI, Logística, CRM, RRHH y Planificación ya nivelados (secciones 24-27), Proyectos era el único que quedaba "sin alimentar" — solo tenía Proyectos + Tareas + Costos básicos (crear/editar plano, sin nada más). Se formuló el alcance con `AskUserQuestion` (2 preguntas, 4 opciones cada una) — el usuario seleccionó **todo lo ofrecido en ambas partes**: Hitos/Fases, Documentos, Comentarios/Bitácora, Dependencias entre tareas, Alertas de atraso/sobrecosto, Prioridad, y Vista Kanban de tareas.

- **Prioridad del proyecto**: `Proyectos.Proyectos` ganó `Prioridad NVARCHAR(10) DEFAULT 'MEDIA'` (ALTA/MEDIA/BAJA). Se muestra como chip de color en la tarjeta de `Proyectos.razor` junto al chip de Estado.
- **Hitos / Fases**: tabla nueva `Proyectos.Hitos` (Nombre, FechaObjetivo, FechaCompletado NULL, Estado PENDIENTE/EN_PROGRESO/COMPLETADO, Orden). Al marcar un hito como COMPLETADO, `ActualizarHitoAsync` rellena `FechaCompletado` con la fecha actual **solo si estaba en NULL** (`ISNULL(FechaCompletado, CAST(GETDATE() AS DATE))` — no la pisa si el usuario ya la había fijado antes). Nueva pestaña "Hitos" en `GestionProyectoDialog.razor`. `ProyectoItem` ganó `TotalHitos`/`HitosCompletados` (subqueries correlacionadas, mismo patrón que `TotalTareas`/`TareasCompletadas`), mostrado en la tarjeta de `Proyectos.razor` solo si `TotalHitos > 0`.
- **Documentos adjuntos**: tabla nueva `Proyectos.ProyectoDocumentos`, mismo patrón exacto que `Crm.ClienteDocumentos`/`Rrhh.EmpleadoDocumentos` (descarga autenticada, límite 5MB, `private record DocumentoArchivo` anti-bug-Dapper). Tipos: CONTRATO/PLANO/COTIZACION/OTRO.
- **Comentarios / Bitácora**: tabla nueva `Proyectos.Comentarios` (Texto, Fecha, UsuarioID) — timeline simple de notas, pestaña "Bitacora" nueva.
- **Dependencias entre tareas**: tabla nueva `Proyectos.TareaDependencias` (TareaID, DependeDeTareaID, PK compuesta, `CHECK TareaID <> DependeDeTareaID` contra auto-dependencia). **Una tarea no puede salir de `PENDIENTE` si alguna tarea de la que depende no está `COMPLETADA`** — validado en `ProyectosService.ActualizarTareaAsync` (lanza `InvalidOperationException` listando por nombre las tareas que bloquean → 409 Conflict). `TareaItem` ganó `DependeDeTareaIds` (lista), poblada con una query aparte agrupada por `TareaID` (mismo patrón de "dos queries + merge en C#" que el historial de Planificación). **Verificado con una prueba real dentro de una transacción con ROLLBACK**: Tarea B con dependencia de Tarea A bloqueada mientras A está pendiente, desbloqueada al completar A.
- **Alertas de atraso/sobrecosto**: `ProyectosService.ListarAlertasAsync()` — mismo patrón de "alerta interna" que Clientes Fríos/Desviaciones (solo detecta, no envía nada). Atrasado = `FechaFin < hoy AND Estado NOT IN ('FINALIZADO','CANCELADO')`; Sobrecosto = `CostoTotal > Presupuesto` (con `Presupuesto > 0`). Tarjeta nueva "Alertas de Proyectos" en BI (`Dashboard.razor`), cargada junto con `_resumenPlanificacion`/`_desviaciones` (mismo try/catch, visible para Administrador/SupervisorPlanta).
- **Vista Kanban de tareas**: reemplaza la tabla plana de la pestaña "Tareas" en `GestionProyectoDialog.razor` por 3 columnas (Pendiente/En Curso/Completada), CSS nuevo (`GestionProyectoDialog.razor.css`, scoped normal — sin `::deep`, porque son divs propios del componente, no de MudBlazor). **Sin drag & drop** — cada tarjeta tiene botones `‹`/`›` para mover a la columna anterior/siguiente (evita depender de eventos HTML5 dragstart/dragover que no se pudieron probar visualmente). Si el backend rechaza el movimiento por dependencias sin completar, el mensaje de error del 409 se muestra tal cual en un Snackbar de advertencia.
- Al crear una tarea, un `MudSelect MultiSelection="true"` permite elegir de qué tareas existentes depende (oculto si el proyecto todavía no tiene tareas).
- Controller: `ProyectosController` ganó `/hitos`, `/{proyectoId}/documentos` + `/documentos/{id}` (descarga/eliminar), `/comentarios`, `/alertas`. Mismo rol `Administrador,SupervisorPlanta` del resto del módulo.
- **Verificado con SQL real dentro de transacciones con ROLLBACK**: bloqueo/desbloqueo de dependencias, y relleno de `FechaCompletado` al completar un hito — ambos casos confirmados correctos, sin dejar datos de prueba.

## 29. Bugs reales reportados por el usuario y corregidos (agosto 2026)

Tras las secciones 24-28, el usuario reportó 3 problemas reales usando la app (con capturas): errores al cargar Demanda Proyectada, contenido de página tapado detrás de la barra superior, y que "Gestionar Cliente" no reflejaba una edición reciente.

### 29.1 — Bug real: `ValueTuple` con Dapper (violó la lección 20.30 propia del proyecto)

Al construir Planificación v2 (sección 26) y Proyectos v2 (sección 28) se repitió el mismo error ya documentado en la lección 20.30: usar `ValueTuple` como tipo genérico de `QueryAsync<T>`/`QuerySingleOrDefaultAsync<T>` de Dapper.
- `PlanificacionService.ObtenerHistoricoCumplimientoAsync` — la consulta de venta usaba `QueryAsync<(DateTime Periodo, decimal CumplimientoVentaPromedio)>`. Causaba el error genérico "Ocurrio un error interno inesperado" (500) al abrir `/planificacion/demanda`, con el `Task.WhenAll` fallando completo (por eso también se veía "No hay proyecciones registradas" — nunca llegaba a cargar nada). **Fix**: `private record VentaPorPeriodo(DateTime Periodo, decimal CumplimientoVentaPromedio)`.
- `ProyectosService.ListarTareasAsync` — usaba `QueryAsync<(int TareaID, ...)>` (7 campos). Rompía el tablero Kanban de `GestionProyectoDialog` (`CargarAsync` no tiene try/catch individual por sección, así que un fallo ahí tumbaba también Hitos/Costos/Documentos/Comentarios sin cargar nada — coincide con el reporte "no veo lo nuevo de proyectos y sus subpáginas bien trabajadas"). **Fix**: `private record TareaPlana(int TareaID, int ProyectoID, string Titulo, int? ResponsableID, string? Responsable, string Estado, DateTime? FechaLimite)`.
- **No se pudo reproducir en vivo para confirmar 100%** (verificar con `[Authorize]` deshabilitado temporalmente fue bloqueado correctamente por el clasificador de seguridad del entorno — decisión correcta, no se intentó rodear). El fix se aplicó igual porque es el patrón exacto que la lección 20.30 ya identificó como roto, independientemente de si con 0 filas alcanza a explotar o no.
- **Regla reforzada**: cualquier `Query*Async<T>` de Dapper con más de una columna debe usar un `record` (público o `private record` junto al método), **nunca** una tupla `(...)` de C#, sin excepción — ni siquiera para queries "internas" de una sola fila.

### 29.2 — Bug real: contenido tapado detrás de la barra superior (`MainLayout.razor.css`)

`MudAppBar` es `Fixed` por defecto (sale del flujo normal, `position:fixed`) — MudBlazor compensa esto agregando `padding-top: var(--mud-appbar-height)` a `.mud-main-content`. La regla de este proyecto pisaba el padding COMPLETO con un valor fijo `1.75rem` (28px) sin relación con la altura REAL de `.nexo-topbar` (76px, agrandada explícitamente en una sesión anterior) — dejaba los primeros ~48px de **cada página** tapados detrás de la barra fija. **Fix**: `padding: calc(76px + 1.75rem) 2rem 1.75rem !important;` (y su variante responsive en el media query de 960px). **Acoplamiento a vigilar**: si se vuelve a cambiar la altura de `.nexo-topbar`, hay que actualizar este `calc()` también — quedó comentado en el CSS para no repetir el bug.

### 29.3 — Bug real: "Gestionar Cliente" no mostraba los campos editables de CRM v2

`GestionClienteDialog.razor` solo mostraba `@Cliente.Nombre` en el encabezado — `Responsable`, `NIT`, `Estado` y `ProximoContacto` (agregados en CRM v2, sección 25) nunca se mostraban en ningún lado del diálogo de gestión, solo en el diálogo de "Editar". Si el usuario editaba esos campos y luego abría "Gestionar" esperando verlo reflejado, no había ningún indicio visual del cambio. **Fix**: encabezado nuevo con chips (Estado, NIT, Responsable, Próximo Contacto) justo debajo del nombre del cliente. El flujo de datos (`Clientes.razor.AbrirGestionAsync` pasa el `ClienteItem` actual de `_clientes`, ya refrescado tras cada edición vía `CargarAsync()`) ya era correcto — el problema era puramente de visualización, no de datos desactualizados.

## 30. Facturación (agosto 2026) — módulo nuevo, "tipo guardado"

El usuario pidió un registro de ventas simple: qué artículo se vendió, a quién, cuándo, y el estado de pago (Pagado / Pago por partes / Pendiente). Se acotó el alcance con 4 preguntas de `AskUserQuestion` antes de construir:
- **Es un registro APARTE de Despachos/Inventario** — no descuenta stock, no genera movimiento de Kardex. Si en algún momento se necesita que Facturación sí afecte inventario, es un cambio de alcance explícito a discutir primero, no algo implícito.
- **Una factura puede tener varios artículos** (encabezado + líneas, como una factura real).
- **El estado de pago se calcula, no se guarda**: se registran abonos/pagos con monto y fecha; el estado (`PENDIENTE`/`PARCIAL`/`PAGADA`) se deriva comparando `SUM(Pagos.Monto)` contra `SUM(Lineas.Cantidad*PrecioUnitario)` — así nunca queda desincronizado si se borra o corrige un pago (aunque por ahora no hay endpoint para editar/borrar pagos, solo crear).
- **Roles**: `Administrador,Bodeguero` (igual que Logística — el Bodeguero suele ser quien despacha/factura directo al cliente).

- Schema nuevo `Facturacion` con `Facturas` (ClienteID FK → `Crm.Clientes`, Fecha, Notas, UsuarioID), `FacturaLineas` (FacturaID FK, ArticuloID FK → `Catalogo.Articulos`, Cantidad, PrecioUnitario), `Pagos` (FacturaID FK, Monto, FechaPago, Notas, UsuarioID).
- Backend: `NexoApi/Features/Facturacion/` (`FacturacionService.cs`, `FacturacionController.cs`, `Dtos/FacturacionDtos.cs`), rutas `api/facturacion/facturas`, `api/facturacion/facturas/{id}/lineas`, `api/facturacion/facturas/{id}/pagos`, `api/facturacion/pagos`. `ListarFacturasAsync` trae `Total`/`TotalPagado` con subqueries correlacionadas vía un `private record FacturaCruda` (Dapper — nunca `ValueTuple`, ver lección 20.30/sección 29.1) y calcula `SaldoPendiente`/`Estado` en C#, filtrando por `estado` (si se pidió) después de calcularlo, no en SQL.
- Frontend: `NexoWeb/Components/Pages/Facturacion/` — `Facturas.razor` (lista con filtro por Cliente/Estado, ruta `/facturacion`), `FacturaDialog.razor` (crear factura con líneas dinámicas, mismo patrón que `CrearDespachoDialog.razor` de Logística — el precio unitario se prellena con `ArticuloItem.PrecioVenta` pero es editable), `GestionFacturaDialog.razor` (tabs Artículos/Pagos; registrar un pago sugiere por defecto el saldo pendiente completo, pero es editable). Link plano de nivel superior en `NavMenu.razor` (icono `Receipt`, no es un grupo con subitems) — igual que Proyectos, pero SÍ lleva `BotonFavorito` (a diferencia de Dashboard/Proyectos) porque no está anclado/siempre visible como esos dos.
- **Verificado con SQL real dentro de una transacción con ROLLBACK**: crear factura de 2 líneas (Total=200) → 0% pagado (PENDIENTE) → abono de 50 (PARCIAL, saldo 150) → abono de 150 (PAGADA, saldo 0). Los 3 estados calculados correctamente, sin dejar datos de prueba.

### 30.1 — Correcciones de UX reportadas por el usuario (mismo día)

- **Decimales feos en los campos numéricos**: `Catalogo.Articulos.PrecioVenta` es `DECIMAL(18,4)` — al prellenar `PrecioUnitario` de una línea de factura con ese valor, el `MudNumericField` (sin `Format` explícito) mostraba los 4 decimales crudos (ej. `10000,0000`). **Fix**: `Format="N0"` en los campos de precio/monto (`FacturaDialog.razor`, `GestionFacturaDialog.razor`), `Format="N2"` en Cantidad. La tabla de líneas en `GestionFacturaDialog` también cambió `Cantidad.ToString("N2")` (siempre 2 decimales, ej. "2,00") por `ToString("0.##")` (hasta 2 decimales, sin ceros de sobra).
- **Bug real y sistémico: `DialogService.ShowAsync(...)` resuelve cuando el diálogo se ABRE, no cuando se CIERRA.** Todas las pantallas con botón "Gestionar" (`Clientes.razor`, `Empleados.razor`, `Proyectos.razor`, y la nueva `Facturas.razor`) hacían `await DialogService.ShowAsync<...>(...); await CargarXAsync();` — el refresh de la lista corría apenas se abría el diálogo, **antes** de que el usuario alcanzara a hacer ningún cambio adentro. Por eso los cambios (ej. un pago registrado) parecían tardar mucho o no reflejarse — en realidad el refresh ya había pasado y no se repetía hasta la siguiente acción del usuario en la pantalla exterior. **Fix en las 4 pantallas**: capturar la referencia (`var dialogo = await DialogService.ShowAsync<...>(...)`) y hacer `await dialogo.Result;` antes de refrescar. **Si se agrega un nuevo flujo "Gestionar" en el futuro, seguir siempre este patrón** — nunca refrescar justo después de `ShowAsync` sin esperar `.Result`.
- **`GestionFacturaDialog.razor` además ganó actualización optimista en el propio diálogo**: en vez de cerrarse al registrar un pago (que forzaba reabrir para ver el resultado), ahora mantiene una copia local mutable (`_facturaActual`, un `record` con `with`-expression) que se recalcula al instante tras el POST, y de todos modos llama a `CargarAsync()` justo después para confirmar contra el servidor — el usuario ve el cambio de una vez, sin esperar ni reabrir.

### 29.4 — Nota: no se encontraron procesos huérfanos al momento de revisar

Se verificó `Get-Process -Name "NexoApi","NexoWeb","dotnet"` y los puertos 5272/7144 — nada corriendo. Si el usuario seguía viendo comportamiento viejo, probablemente su instancia local no se reinició después de los últimos cambios (ver rutina de diagnóstico ya documentada: sección de reglas de sesión al inicio de este archivo) — recomendado cerrar Visual Studio/cualquier proceso previo y volver a compilar antes de probar de nuevo.

## 31. Los 3 hallazgos de mayor prioridad de `docs/AUDITORIA_2026.md` — resueltos (agosto 2026)

El usuario pidió atacar directamente los 3 hallazgos de más alta prioridad de la auditoría (dejando el tema de repositorio/multi-tenencia para después — ver nota de modelo de despliegue abajo). Los 3 quedaron construidos el mismo día.

### 31.1 — Modelo de despliegue real de la empresa (dato para recordar, no un cambio de código)

El usuario aclaró que su empresa **ya tiene** un modelo de despliegue comercial: **subdominio + base de datos dedicada por cliente** (ej. cliente "Tienda Sebas" → `tiendassebasnexoerp.com` + BD `tiendasebasnexo_erp.bd`), **no** multi-tenencia compartida con columna `TenantID`. Esto **corrige** la recomendación de la sección 14.3 de `docs/AUDITORIA_2026.md` (que sugería Row-Level Security con `TenantID` compartido) — ese modelo queda descartado. Si se retoma el tema de escalabilidad multi-cliente en el futuro, el trabajo real es de **automatización de aprovisionamiento** (crear BD desde plantilla + `DatosSemilla.sql` + apuntar un subdominio nuevo a una instancia de NexoApi), no de rediseño de esquema — el código actual (Dapper + connection string por `appsettings`) ya es compatible tal cual con este modelo. Guardado también en memoria de usuario (`project_nexo_erp_deployment_model.md`) para que futuras sesiones no repitan la recomendación descartada.

### 31.2 — CRM: Oportunidades + Cotizaciones (embudo de ventas real)

Hasta ahora CRM era de seguimiento (Clientes, Leads, Bitácora) sin la pieza central de un CRM comercial: embudo de ventas con valor en juego.

- **`Crm.Oportunidades`** (nueva): se origina de un `LeadID` o de un `ClienteID` — al menos uno debe venir informado (`CHECK CK_Oportunidades_OrigenRequerido`, verificado con una prueba real que confirmó el bloqueo). Etapas: `PROSPECCION`/`CALIFICACION`/`PROPUESTA`/`NEGOCIACION`/`GANADA`/`PERDIDA`. Al pasar a `GANADA`/`PERDIDA`, `FechaCierre` se rellena solo la primera vez (mismo patrón que `FechaCompletado` de Hitos en Proyectos). Frontend: `Oportunidades.razor` (`/crm/oportunidades`) — embudo tipo Kanban con 4 columnas activas (Prospección→Negociación, con botones `‹`/`›` para mover, mismo patrón que el Kanban de Proyectos) + botones directos "Marcar Ganada"/"Marcar Perdida" disponibles desde cualquier etapa activa (no es lineal como Proyectos) + una tabla aparte de Cerradas debajo del embudo.
- **`Crm.Cotizaciones` + `Crm.CotizacionLineas`** (nuevas): propuesta formal con líneas artículo+cantidad+precio (mismo patrón que Facturación — `FacturaDialog.razor`). Estados: `BORRADOR`/`ENVIADA`/`ACEPTADA`/`RECHAZADA`/`VENCIDA`. Frontend: `Cotizaciones.razor` (lista, `/crm/cotizaciones`) + `CotizacionDialog.razor` (crear) + `GestionCotizacionDialog.razor` (ver líneas + cambiar estado + convertir a factura).
- **Integración real ERP+CRM (recomendación 4.1 de la auditoría, ya implementada)**: una Cotización en estado `ACEPTADA` tiene un botón **"Generar Factura"** que crea la Factura completa (mismo cliente, mismas líneas) sin volver a teclear nada — `CrmService.ConvertirCotizacionAFacturaAsync` inyecta `IFacturacionService` directo (única excepción documentada a la regla "un módulo no importa clases de otro módulo" de `docs/architecture.md` — se justifica porque es exactamente el tipo de integración que la auditoría pidió, mismo espíritu que `ConvertirLeadAsync` ya usado dentro de CRM). Bloquea reconvertir una cotización que ya tiene `FacturaID` asignado.
- **Verificado con SQL real dentro de una transacción con ROLLBACK**: el CHECK bloqueó una oportunidad sin origen; ciclo completo Oportunidad→Cotización→Factura confirmado (Total=45000, Estado=ACEPTADA, FacturaID asignado), sin dejar datos de prueba.

### 31.3 — Buscador global y notificaciones conectados a los 6 módulos que quedaron aislados

- **`BusquedaService.cs`** ganó 6 bloques nuevos (Empleados, Leads, Oportunidades, Facturas, Proyectos, Despachos), cada uno gateado por el mismo rol que ya exige la página de destino (idéntico criterio que los bloques originales). Los bloques nuevos usan `private record` para el mapeo de Dapper (nunca `ValueTuple` — los bloques viejos siguen con tupla porque nunca dispararon el bug con `QueryAsync` de varias filas, pero no repetir ese patrón en código nuevo, dejado como nota en el propio archivo).
- **`NotificacionesService.cs`** (antes solo Sin Stock/Bajo Stock/Órdenes en Proceso) ahora también agrega, **reusando los métodos que ya existían** (sin duplicar SQL): Clientes Fríos (`ICrmService.ListarClientesFriosAsync`, solo Administrador), Desviaciones de Planificación (`IPlanificacionService.ListarDesviacionesAsync`, Admin+Supervisor), Alertas de Proyectos (`IProyectosService.ListarAlertasAsync`, Admin+Supervisor). **Requirió agregar el `ClaimsPrincipal` al método** (`ObtenerResumenAsync(ClaimsPrincipal usuario)`) para poder gatear por rol igual que el buscador — antes el endpoint de notificaciones era `[Authorize]` genérico sin distinción de rol, así que sin este cambio cualquier usuario autenticado habría visto alertas de módulos a los que no tiene acceso (fuga de permisos que se evitó desde el diseño, no un bug que se coló).
- Sin cambios de frontend necesarios — el loop de notificaciones en `MainLayout.razor` ya era genérico (itera `NotificacionItem` por severidad/mensaje/link sin importar la categoría).

### 31.4 — Auditoría centralizada real (`Auditoria.LogAuditoria` empieza a escribirse)

La tabla existía desde hace meses sin que ningún servicio insertara ahí (`docs/AUDITORIA_2026.md` sección 8.4). Se implementó exactamente lo que la auditoría recomendó: un middleware, no un `INSERT` manual repetido en cada servicio.

- **`Common/Middleware/AuditoriaMiddleware.cs`** (nuevo) — intercepta toda request `POST`/`PUT`/`PATCH`/`DELETE` a `/api/*` (excepto `/api/auth/login` y `/api/auth/registrar`, que llevan contraseña). Registra `EsquemaTabla` (la ruta completa), `RegistroID` (el segmento numérico de la ruta si lo hay, si no `"nuevo"`), `Accion`, `UsuarioID` (del JWT ya validado) y `ValoresNuevos` (el body de la request, como JSON). **`ValoresAnteriores` queda `NULL` a propósito** — capturar el estado previo requeriría leer cada entidad antes de cada operación, acoplado por tabla; el alcance elegido (quién hizo qué, cuándo, con qué payload) resuelve la pregunta real ("¿quién cambió esto?") sin ese costo.
- **Redacción de campos sensibles**: cualquier propiedad del JSON cuyo nombre contenga `password`/`contrasena`/`clave`/`apikey`/`token` (sin importar mayúsculas ni el resto del nombre) se reemplaza por `"***"` antes de guardar — recorre el JSON completo con `JsonNode`, no un regex sobre el texto crudo.
- **Bug real encontrado y corregido antes de llegar a producción**: `Auditoria.LogAuditoria.Accion` tiene un `CHECK` que **solo acepta `'INSERT'/'UPDATE'/'DELETE'`** (verbos de base de datos) — la primera versión del middleware guardaba el verbo HTTP crudo (`'PUT'`, `'POST'`), lo cual viola el CHECK y hace fallar el INSERT de auditoría en cada request. Encontrado al **probar el INSERT real contra la BD** (dentro de una transacción con ROLLBACK) antes de dar el trabajo por terminado — no se asumió que el mapeo iba a funcionar. Corregido con `MapearAccion()`: `POST→INSERT`, `PUT`/`PATCH→UPDATE`, `DELETE→DELETE`.
- **Nunca tumba la request real**: el `INSERT` de auditoría va en su propio `try/catch` — si falla (ej. BD momentáneamente no disponible), se registra un `LogWarning` y la respuesta al usuario sigue intacta.
- Solo se audita si la respuesta fue 2xx (una request rechazada con 400/401/403/404/409 no cambió nada, no vale la pena registrarla).
- Registrado en `Program.cs` **después** de `UseAuthorization()` (para tener `context.User` ya validado con el rol confirmado) y **antes** de `MapControllers()`.
- **Verificado con SQL real dentro de una transacción con ROLLBACK**: insert de prueba con `Accion='INSERT'`/`'DELETE'` y un `UsuarioID` real de `Seguridad.Usuarios` — confirmado que la fila queda exactamente como se esperaba, sin dejar datos de prueba.

## 32. Ajustes puntuales reportados por el usuario (agosto 2026)

### 32.1 — Estado "Ausente" en Empleados (RRHH)

El usuario notó que "Activo" en la tabla de Empleados solo distinguía "sigue trabajando aquí" vs "ya no trabaja aquí" — no había forma de ver de un vistazo que alguien estaba de vacaciones/incapacidad/permiso hoy.

- **`EmpleadoItem` ganó `EnAusencia` (bool), calculado al vuelo** en `RrhhService.ListarEmpleadosAsync` — `EXISTS` contra `Rrhh.Ausencias` con `Estado = 'APROBADA'` y `CAST(GETDATE() AS DATE) BETWEEN FechaInicio AND FechaFin`. **No es una columna guardada** — mismo criterio que `Estado`/`SaldoPendiente` en Facturación, para que nunca quede desactualizado (ej. si se aprueba o cancela una ausencia, el estado del empleado cambia solo, sin ningún job ni trigger).
- Una ausencia en estado `PENDIENTE` (sin aprobar todavía) **no** cuenta como ausente — solo `APROBADA`.
- Frontend (`Empleados.razor`): el chip de Estado pasó de 2 valores a 3, con prioridad `Inactivo > Ausente > Activo` (`ColorEstadoLaboral`/`EtiquetaEstadoLaboral`) — un empleado inactivo nunca muestra "Ausente" aunque tenga una ausencia aprobada vigente (ya no aplica, no es información útil).
- **Verificado con SQL real dentro de una transacción con ROLLBACK**: sin ausencia → `EnAusencia=0`; ausencia `APROBADA` cubriendo hoy → `EnAusencia=1`; la misma ausencia en `PENDIENTE` → vuelve a `0`. Los 3 casos confirmados, sin dejar datos de prueba.

### 32.2 — Método de Pago en Facturación

`Facturacion.Pagos` ganó `MetodoPago NVARCHAR(20) NOT NULL DEFAULT 'EFECTIVO'` (EFECTIVO/TRANSFERENCIA/TARJETA/CHEQUE/OTRO). Se agregó al formulario de registrar pago y a la tabla de pagos de `GestionFacturaDialog.razor` — mismo flujo ya existente (actualización optimista + `CargarAsync()` de confirmación), solo un campo más en el `CrearPagoRequest`.

### 32.3 — Dashboard: todas las tarjetas de gráfico al mismo tamaño

El usuario reportó (con captura) que las 6 tarjetas de "Gráficos principales" en BI tenían tamaños distintos — cada `MudPaper` crecía según su contenido (una tabla de 20 filas quedaba mucho más alta que un gráfico vacío), y 2 de las 6 (Variación de Producción, Cumplimiento de Planificación) eran de ancho completo (`MudItem xs="12"`) rompiendo el patrón de 2 por fila.

- **`Dashboard.razor.css`** ganó `.nexo-chart-card` (altura fija `560px`, `display:flex; flex-direction:column; overflow:hidden`) + `.nexo-chart-card__header` (`flex-shrink:0`) + `.nexo-chart-card__body` (`flex:1; min-height:0; overflow-y:auto`). El `min-height:0` es imprescindible — sin eso, un hijo flex con contenido largo se estira en vez de scrollear, que es justo el bug que se estaba arreglando.
- Las 6 tarjetas de `Dashboard.razor` (Producción Planificada vs Real, Variación de Producción, Distribución por Centro de Costo, Pérdidas por Motivo, Tendencia de Costo Unitario, Cumplimiento de Planificación) ahora **todas** usan `<MudItem xs="12" md="6">` (2 por fila siempre) + `<MudPaper Class="pa-5 nexo-chart-card">`, con el header envuelto en `nexo-chart-card__header` y todo el resto (gráfico/tabla/estado vacío) envuelto en un único `<div class="nexo-chart-card__body">` — necesario para que solo ESE div sea el hijo flexible que scrollea, no la tarjeta completa.
- **Si se agrega una tarjeta de gráfico nueva al Dashboard en el futuro, seguir este mismo patrón** (`xs="12" md="6"` + `nexo-chart-card` + header/body envueltos) para no reintroducir el problema — las tarjetas de alerta (Clientes Fríos, Desviaciones, Alertas de Proyectos) quedaron fuera de este cambio a propósito, son banners condicionales de ancho completo, no parte de la grilla de gráficos.

## 33. Cliente como página propia (workspace) en vez de diálogo modal (agosto 2026)

El usuario preguntó si convenía que cada entidad central (Cliente, Proyecto, ...) tuviera su propio "workspace" en vez de un diálogo modal sobre una lista. Se acordó probar primero con **Cliente** (la entidad que más conecta con el resto: Oportunidades, Cotizaciones, Facturas, Despachos, Proyectos) antes de decidir si se replica en las demás.

- **`GestionClienteDialog.razor` se ELIMINÓ** — su contenido completo (tabs Contactos/Bitácora/Historial/Documentos + los chips de Estado/NIT/Responsable/Próximo Contacto agregados en la sección 29.3) se migró a una página nueva con ruta propia.
- **`Components/Pages/Crm/ClienteWorkspace.razor`** (nuevo), ruta `/crm/clientes/{ExternalId}` (string opaco, no int). Diferencias reales frente al diálogo que reemplaza (no es solo "lo mismo en otra caja"):
  - Tiene **URL propia** con `ExternalId` (no el int primario) — se puede compartir el link, dejar abierta en otra pestaña, o favoritear con `BotonFavorito` (`Href`/`Etiqueta` dinámicos según el cliente cargado).
  - Botón "Editar" abre el `ClienteDialog` existente (sin cambios, se reutiliza tal cual) y al guardar recarga el cliente in-place, sin salir de la página.
  - `OnParametersSetAsync` recarga todo si `ExternalId` cambia **sin que Blazor destruya el componente** — pasa cuando se navega de un cliente a otro sin volver a la lista primero. Sin este chequeo, cambiar el ID en la URL no habría recargado nada.
- **Backend nuevo**: `ICrmService.ObtenerClienteAsync(string externalId)` + `GET api/crm/clientes/{externalId}` (404 si no existe) — busca por `ExternalId` (string), devuelve el int `ClienteID` en el DTO para que el workspace lo use en sub-rutas (contactos, interacciones, etc.) sin exponerlo en la URL.
- **`ExternalId` en `Crm.Clientes`**: columna `NVARCHAR(12)` agregada en agosto 2026, `NOT NULL`, índice único `UQ_Clientes_ExternalId`, DEFAULT que genera un hash de 12 chars vía `NEWID()` en cada INSERT nuevo — nunca se muestra el int primario en la URL ni en ningún enlace de la app. **Si se agrega un workspace nuevo para otra entidad (Proyecto, Empleado, etc.), replicar el mismo patrón `ExternalId`.**
- **`Clientes.razor`**: el botón "Gestionar" (tabla y tarjetas) pasó de abrir un diálogo a `Navigation.NavigateTo($"/crm/clientes/{cliente.ExternalId}")`.
- **`ClienteFrioItem`** ganó `ExternalId` para que los links de BI apunten al workspace correcto. **`BusquedaService.cs`** también usa `ExternalId` para el resultado de búsqueda de tipo "Cliente".
- **Si el resultado de esta prueba con Cliente es bueno, el siguiente candidato a convertir en workspace (a decisión del usuario) sería Proyecto** — mismo criterio: es la otra entidad con un diálogo "Gestionar" ya denso (5 tabs) que más se beneficiaría de una URL propia.

## 34. Leads: cambio de etapa inline + ExternalId en cliente + diagrama de ayuda (agosto 2026)

### 34.1 — Leads: cambio de etapa directo desde el listado

`Leads.razor` ganó botones de transición de estado **inline en la columna Acción**, sin necesidad de abrir el diálogo de edición (mismo patrón que "Convertir a Cliente" que ya existía):
- **NUEVO**: [Marcar Contactado] [Descartar] [Editar]
- **CONTACTADO**: [Marcar Calificado] [Descartar] [Editar]
- **CALIFICADO**: [Convertir a Cliente] [Descartar] [Editar]
- **DESCARTADO**: [Reactivar → NUEVO] [Editar]
- **CONVERTIDO**: solo texto "Convertido {fecha}" (terminal, sin acciones)

Backend: nuevo `PATCH api/crm/leads/{id}/etapa` con `CambiarEtapaLeadRequest(string Etapa)` — actualiza la etapa siempre que el lead no esté en `CONVERTIDO` (único estado terminal que no se puede tocar).

### 34.2 — ExternalId en Crm.Clientes (URLs sin ID entero)

Ver sección 33 actualizada arriba — mismo texto, se movió la descripción completa ahí para mantener la narrativa cronológica de la sección 33.

### 34.3 — Diagrama de flujo en Ayuda.razor

`/settings/ayuda` ganó un SVG inline (sin librería externa) que muestra los 4 flujos principales de NEXO: CRM (Lead→Calificado→Cliente), Compras→Inventario (OC→Recepción→Stock), Producción (OP→Iniciada→Cerrada→Stock), Logística→Facturación (Despacho→Cotización→Factura), más columna de módulos de soporte (Traspasos, Ajuste, Planificación, RRHH, Proyectos, BI) e integración con Visions. Responsive (overflow-x auto).

## 35. Facturación: descuento de stock opcional (agosto 2026)

El módulo de Facturación nació sin afectar inventario (diseño original, sección 30). El usuario pidió agregar la opción de descontar stock al momento de facturar, con validaciones realistas.

### Cambios de BD (ejecutar via sqlcmd -I)

1. `ALTER TABLE Facturacion.Facturas ADD StockDescontado BIT NOT NULL DEFAULT 0` — protege contra doble descuento.
2. `INSERT INTO Kardex.TiposMovimientoKardex` → `TipoMovID = 14`, `Codigo = 'SALIDA_VENTA_FACTURA'`, `Signo = -1`.
3. `CREATE OR ALTER PROCEDURE Facturacion.sp_DescontarStockFactura @FacturaID INT, @UsuarioID INT` — sigue exactamente el mismo patrón que `Logistica.sp_CrearDespacho`:
   - Valida factura existente y no ya-descontada (THROW 57001/57002).
   - Valida que tenga líneas (THROW 57003).
   - Verifica stock de **TODAS** las líneas **antes** de tocar nada (THROW 57004 con lista de artículos faltantes — nombra qué artículo, qué se necesitaba, qué hay disponible, separados por `; `).
   - Solo si todo OK: `BEGIN TRANSACTION`, cursor por línea → cursor FEFO por lote (`ORDER BY ISNULL(l.FechaVencimiento,'9999-12-31') ASC`) → `UPDATE InventarioStock` → `INSERT KardexMovimientos` (`ObservacionDetallada = 'Factura #N'`). Al final: `UPDATE Facturas SET StockDescontado = 1`.

### Cambios de API (NexoApi)

- `FacturaItem`: `bool StockDescontado` agregado (campo 10).
- `FacturaLineaStockItem` (nuevo DTO): ArticuloID, SkuArticulo, NombreArticulo, CantidadFacturada, StockDisponible + propiedad calculada `EsInsuficiente`.
- `IFacturacionService`: dos métodos nuevos: `ObtenerStockLineasAsync(int facturaId)` y `DescontarStockAsync(int facturaId, int usuarioId)`.
- `ListarFacturasAsync`: SELECT agrega `f.StockDescontado`; `FacturaCruda` private record también actualizado.
- `DescontarStockAsync`: llama `EXEC Facturacion.sp_DescontarStockFactura` y convierte excepciones SQL (por mensaje) a `InvalidOperationException` o `KeyNotFoundException`.
- Dos endpoints nuevos: `GET api/facturacion/facturas/{id}/stock-lineas` y `POST api/facturacion/facturas/{id}/descontar-stock`.

### Cambios de frontend (NexoWeb)

- `GestionFacturaDialog.razor`: en la tab Artículos, debajo de la tabla, aparece la sección de stock:
  - Si `StockDescontado = true`: chip "Stock descontado" en el encabezado + `MudAlert Severity.Info` ("El inventario ya fue descontado").
  - Si no: botón "¿Descontar del stock?" — al hacer clic llama `GET /stock-lineas` y muestra tabla con Artículo / Facturado / Disponible / Estado (chip OK en verde o "Sin stock" en rojo por fila).
  - Si hay insuficientes: `MudAlert Severity.Error` bloqueando + solo botón "Cancelar".
  - Si todo OK: botón "Confirmar descuento de stock" + "Cancelar".
  - Tras confirmar: `POST /descontar-stock` → snackbar éxito → `_facturaActual with { StockDescontado = true }` (actualización optimista) → oculta la sección de verificación.
- **El chip "Stock descontado" se muestra en el header del diálogo** (junto a Estado, Total, Pagado, Saldo) cuando `StockDescontado = true`, para visibilidad inmediata sin necesidad de ir a la tab Artículos.

## 36. RRHH Asistencia con QR rotativo + Horarios + Keep-alive de sesión (agosto 2026)

### 36.1 — Sistema de asistencia con QR (TOTP-style)

Módulo completo de control de asistencia; tablas creadas con `create_rrhh_asistencia.sql`.

- **`Rrhh.QrAsistenciaConfig`**: una fila con `Secreto` (NEWID() uuid) — se usa en SHA256(`secreto:ventana`) donde `ventana = UnixTime/300`.
- **`Rrhh.Horarios`** / **`Rrhh.EmpleadoHorario`**: horarios por negocio, asignables por empleado con vigencia desde/hasta.
- **`Rrhh.RegistroAsistencia`**: UNIQUE(EmpleadoID, Fecha). Columnas `MetodoEntrada`/`MetodoSalida` CHECK IN ('QR','MANUAL'). Columnas `EntradaRegistradaPor`/`SalidaRegistradaPor` → FK a `Seguridad.Usuarios.UsuarioID`.

Archivos clave:
- `NexoApi/Features/Rrhh/Dtos/AsistenciaDtos.cs` — todos los DTOs de asistencia (usa `DateTime Fecha`, no `DateOnly`)
- `NexoApi/Features/Rrhh/AsistenciaService.cs` — lógica completa
- `NexoApi/Features/Rrhh/AsistenciaController.cs` — rutas `api/rrhh/asistencia/*`
- `NexoWeb/Components/Pages/Rrhh/Kiosco.razor` (`/rrhh/kiosco`, `@layout EmptyLayout`) — pantalla de QR rotatva fullscreen
- `NexoWeb/Components/Pages/Rrhh/MarcarAsistencia.razor` (`/rrhh/marcar?t={token}`) — el empleado escanea y confirma
- `NexoWeb/Components/Pages/Rrhh/Asistencia.razor` (`/rrhh/asistencia`) — listado + registro manual admin

**Bug histórico resuelto**: `DateOnly Fecha` en el DTO causaba error Dapper al mapear SQL `DATE` → `DateTime`. Corregido usando `DateTime Fecha` en todos los DTOs de asistencia.

**Bug histórico resuelto**: `AsignarHorarioRequest.Desde` era `DateOnly`; el JSON desde el web enviaba `DateTime` → mismatch. Cambiado a `DateTime Desde`; el servicio usa `.Date` para la consulta.

### 36.2 — Dapper TypeHandler para `TimeOnly`

SQL `TIME` → Dapper → `TimeOnly` falla sin TypeHandler (Dapper devuelve `TimeSpan` por defecto).

- Archivo: `NexoApi/Common/Data/DapperTypeHandlers.cs` — clase `TimeOnlyTypeHandler : SqlMapper.TypeHandler<TimeOnly>`
- Registro en `Program.cs`: `SqlMapper.AddTypeHandler(new TimeOnlyTypeHandler());` (antes del `WebApplication.CreateBuilder`)
- Aplica a `Rrhh.Horarios.HoraEntrada`/`HoraSalida` al deserializar con Dapper

**Regla**: cualquier columna SQL `TIME` que se mapee a `TimeOnly` en un record Dapper requiere este handler. Si se agrega un nuevo campo `TIME`, verificar que el handler esté registrado.

### 36.3 — Horarios admin (`/rrhh/horarios`)

Nueva página `NexoWeb/Components/Pages/Rrhh/Horarios.razor` (rol Administracion):
- Lista de horarios con MudTable (Nombre, Entrada, Salida, Tolerancia, Días, Estado)
- Crear horario → dialog con MudTimePicker (`TimeSpan?` en web, JSON `"HH:mm:ss"` compatible con `TimeOnly` en API)
- Asignar horario a empleado: select empleado + select horario + fecha "desde" → `POST api/rrhh/asistencia/empleados/{id}/horario`
- Endpoints: `GET/POST api/rrhh/asistencia/horarios`, `POST api/rrhh/asistencia/empleados/{id}/horario`

DTOs web nuevos en `RrhhDtos.cs`: `CrearHorarioRequest` (usa `TimeSpan`), `AsignarHorarioEmpleadoRequest` (usa `DateTime`)

### 36.4 — "Mantener sesión activa" (`MantenerSesionActiva`)

Preferencia por usuario que renueva el JWT automáticamente antes del vencimiento (60 min).

- **API**: `POST api/auth/renovar` (`[Authorize]`, sin body) → genera nuevo JWT para el mismo usuario, inserta en `Seguridad.SesionesUsuario`, retorna `RenovarResponse(string AccessToken, DateTime ExpiraEn)`
- **`AuthStateService`**: nueva propiedad `DateTime? ExpiraEn`, método `ActualizarTokenAsync(nuevoToken, expiraEn)`, `DatosSesion` extendido con `DateTime? ExpiraEn = null` (retro-compatible)
- **`PreferenciasState`**: propiedad `MantenerSesionActiva` + `EstablecerMantenerSesionActivaAsync(bool)`
- **`MainLayout.razor`**: timer `_timerRenovarToken` cada 45 min → llama `POST api/auth/renovar` si `MantenerSesionActiva && EstaLogueado` → actualiza token en `AuthStateService`
- **`Settings.razor`**: toggle "Mantener sesión activa" en nueva sección "Sesión"

### 36.5 — MudBlazor v7: dialogs deben ser componentes `.razor` separados

`MudDialog @bind-IsVisible` fue **eliminado en MudBlazor v7.15.0** — todo diálogo inline en la misma página ya no funciona. Patrón obligatorio:

1. Crear un nuevo archivo `.razor` con `[CascadingParameter] MudDialogInstance MudDialog` y `[Parameter]` para inputs.
2. El padre usa `await Dialog.ShowAsync<TDialog>(titulo, params, opts)` y después `await dialogo.Result`.
3. El diálogo cierra con `MudDialog.Close(DialogResult.Ok(dato))` o `MudDialog.Cancel()`.
4. Atributo `Disabled="@(!Valido)"` — siempre con paréntesis (`@(!Valido)`), no `@!Valido` (error de compilación Blazor).

Afectó a: `Asistencia.razor` (RegistrarManualAsistenciaDialog), `Horarios.razor` (NuevoHorarioDialog).

## 37. Datos de prueba y Auto-producción (agosto 2026)

### 37.1 — Datos de prueba: Hamburguesa Doble Carne

Script `C:\Produccion\sql\test_hamburguesa.sql` — insertar con:

```
sqlcmd -S DESKTOP-V83PQ7M\JONATHAN -d NEXO_ERP -i C:\Produccion\sql\test_hamburguesa.sql
```

Inserta (idempotente por SKU):
- **Materias primas** (TipoArticuloID=1): MP-PAN-001, MP-CARNE-001, MP-QUESO-001, MP-LECH-001, MP-TOM-001, MP-SALSA-001
- **Producto terminado** (TipoArticuloID=2): PT-HAMB-DC-001 "Hamburguesa Doble Carne" ($25.000)
- **RecetaBOM**: 1 pan + 2 carnes + 2 quesos + 1 lechuga + 1 tomate + 30g salsa
- **Stock inicial**: 50/100/80/60/60/2000 und en BodegaID=1
- **Cliente prueba**: NIT 9999999999

**Nota de esquema verificada**: `catalogo.TiposArticulo` tiene MP=1, **PT=2**, INS=3, SER=4. El CLAUDE.md original decía incorrectamente PT=3 — corregido aquí.

### 37.2 — Auto-producción al facturar

Cuando se factura un Producto Terminado que tiene receta BOM, el sistema puede crear, liberar, iniciar y cerrar la OP automáticamente.

**API**:
- `GET api/facturacion/facturas/{id}/verificar-produccion` → `List<VerificarProduccionItem>`: para cada línea PT, lista qué insumos necesita (con stock disponible vs. requerido)
- `POST api/facturacion/facturas/{id}/auto-producir` → `List<AutoProducirResultItem>`: ejecuta el ciclo completo por cada PT con receta

**Implementación**:
- `FacturacionService` inyecta `IOrdenesProduccionService` para delegar la ejecución de cada OP
- Usa primer `TipoProduccionID`, primer `CentroCostoID` activo y primera `BodegaID` activa como defaults
- CodigoOP: `AP-{facturaId}-{articuloId}-{unixtime}`; LoteOP: `AUTO-{codigoOP}`
- DTOs nuevos en `FacturacionDtos.cs` (API y Web): `VerificarProduccionItem`, `InsumoVerificacionItem`, `AutoProducirResultItem`

**UI** (`GestionFacturaDialog.razor`):
- Botón "Auto-producir" junto a "¿Descontar del stock?" (solo visible cuando stock NO ha sido descontado y la factura no muestra aún la sección de producción)
- Muestra tabla de insumos por producto terminado con semáforo verde/rojo
- Si hay insuficientes, advierte pero deja ejecutar igualmente
- Tras ejecutar, muestra resultados con errores individuales si los hay

## 38. Integración Visions — validación, monitoreo y resiliencia offline (agosto 2026)

### 38.1 — Fix crítico: CHECK constraint de EventosSalientes

`Integracion.EventosSalientes.TipoEvento` tenía un CHECK que solo permitía `ENTRADA_PRODUCTO_TERMINADO` y `TRASPASO_RECIBIDO`. El tipo `SINCRONIZAR_ARTICULO` (que `EncolarSincronizacionArticuloAsync` inserta cada vez que se crea un mapeo) no estaba incluido — cualquier mapeo de artículo nuevo fallaba silenciosamente con error de violación de constraint. **Corregido**: `CK_EventosSalientes_TipoEvento` ahora incluye los 3 tipos.

### 38.2 — Heartbeat del agente (UltimaConexion ya se actualiza)

Antes de este cambio, `Integracion.AgentesSync.UltimaConexion` nunca se actualizaba (siempre NULL para todos los agentes). Se agregó:
- `Integracion.sp_RegistrarLatido(@AgenteSyncID, @VersionAgente)` — actualiza `UltimaConexion` + nueva columna `UltimoLatido` + `VersionAgente`.
- Columnas nuevas en `AgentesSync`: `UltimoLatido datetime2 NULL`, `VersionAgente NVARCHAR(20) NULL`.
- Endpoint `POST api/integracion/latido` (autenticado con API Key) — el agente lo llama primero en cada ronda. Devuelve `LatidoResponse(HoraServidor, EventosPendientes)`.
- Endpoint `GET api/integracion/estado` (JWT, solo Administrador) — devuelve lista de agentes con estado, eventos pendientes, procesados hoy y ventas importadas hoy. Usado por NexoWeb.

### 38.3 — Worker.cs: backoff automático ante falta de conectividad

El Worker ya manejaba excepciones genéricas, pero sin distinguir "la API no está disponible" de "hubo un error en la lógica". Cambios:
- El latido va **primero**. Si falla por error de red/HTTP, se registra el warning y se salta toda la ronda (no tiene sentido intentar sincronizar si la API no responde).
- Backoff exponencial: 30s → 60s → 120s → ... hasta el intervalo configurado. Se reinicia a cero cuando el latido vuelve a funcionar.
- `Sync:IntervalSeconds` en `appsettings.json` tiene prioridad sobre `Sync:IntervalMinutes`. Para testing rápido: `"IntervalSeconds": 30`. Para producción: `"IntervalSeconds": 0` + `"IntervalMinutes": 5`.

### 38.4 — NexoSyncAgent/appsettings.json — valores correctos para dev

La config de plantilla apuntaba a `VISIONS` (nombre de BD incorrecto) y `localhost` (sin instancia). Corregido a `Server=DESKTOP-V83PQ7M\\JONATHAN;Database=VISIONSDBL1` y `BaseUrl: https://localhost:7144/`. El API key de desarrollo: `NexoSyncTest_CentroCentral_2026` (AgenteSyncID=4 en la BD local). **Para producción: regenerar siempre desde la UI** (Catálogo → Centros de Costo → Editar → Generar API Key).

### 38.5 — Página de monitoreo e instalación: /admin/integracion-visions

Nueva página `Components/Pages/Admin/IntegracionVisions.razor` (Administrador). Dos pestañas:
- **Estado del agente**: cards por agente mostrando último latido, estado semafórico (Conectado < 10 min / Alerta < 30 min / Sin respuesta), eventos pendientes/procesados hoy/ventas importadas hoy. Se refresca automáticamente cada 30 segundos (mismo patrón que la campana de notificaciones).
- **Instalación paso a paso**: guía completa de 5 pasos con bloques de código copiables (sqlcmd, sc.exe), más sección de resiliencia offline que explica qué pasa en cada dirección cuando se corta la conexión.
Link en NavMenu bajo Administración (ícono SyncAlt).

### 38.6 — Resiliencia offline (comportamiento ya confirmado en el diseño)

- **NEXO → Visions** (OPs cerradas, traspasos recibidos): los eventos quedan `PENDIENTE` en `Integracion.EventosSalientes`. Cuando el agente recupera conectividad, los aplica en orden en el siguiente ciclo. No se pierde ningún movimiento.
- **Visions → NEXO** (ventas del POS): el agente inserta en `NEXO_VentasExportadas` de la base de Visions DESPUÉS de confirmar que NEXO aceptó el evento. Si la confirmación falla, no se inserta → la próxima ronda re-exporta esa venta (idempotencia garantizada por `IdEventoExterno` UNIQUE en `Integracion.EventosEntrantes`).
- El backoff del Worker (38.3) previene saturación de red cuando NEXO está caído: no reintenta agresivamente cada 30s, sino con pausa creciente.

### 38.7 — Agente de prueba (BD local)

`AgenteSyncID = 4`, CentroCosto = 1 (central), key = `NexoSyncTest_CentroCentral_2026`. Los agentes anteriores (ID 2 y 3) se desactivaron para evitar conflictos. **Este agente es solo para desarrollo local** — en producción usar siempre el key generado desde la UI.

---

## 39. Reglas de optimización de contexto (permanentes)

**NO explorar todo el proyecto para tareas localizadas.**

### Estrategia obligatoria

Antes de leer archivos:
1. Identificar exactamente qué funcionalidad se va a modificar.
2. Buscar referencias con Grep/Glob antes de abrir archivos.
3. Determinar los archivos directamente afectados.
4. Leer únicamente esos archivos (secciones relevantes si son grandes).
5. Solo leer archivos adicionales si hay una dependencia real que lo requiera.

### Cadena de dependencia

`Tarea → Referencia → Archivo necesario → Dependencia → Siguiente archivo necesario`

### Para cambios que afectan varias capas

Analizar impacto primero, luego trabajar bloque a bloque:
- Base de datos → Backend/API → Servicios → DTOs/Modelos → Frontend

No releer toda la arquitectura al empezar cada bloque.

### Archivos grandes

Localizar primero la clase/método/consulta relevante; leer solo esa sección.

### Verificación

Después de modificar: verificar únicamente las referencias afectadas y compilar el módulo afectado. No volver a analizar todo el repositorio salvo error que lo requiera.

### Excepción

Solo exploración amplia cuando:
- La tarea explícitamente lo requiere.
- Hay dependencias desconocidas que impiden el cambio de forma segura.
- El cambio afecta transversalmente múltiples módulos sin mapa previo.
- Una búsqueda localizada no permite determinar el impacto.

---

## 40. Nuevas features de agosto 2026 (segunda tanda)

### 40.1 — NPS automático post-ticket

- Tabla: `Soporte.EncuestasNPS` (TicketID único, Puntuacion 0-10, Comentario, FechaRespuesta)
- SQL: `C:\Produccion\migration_nps_v1.sql` — ejecutar antes de usar
- API: `GET/POST api/soporte/tickets/{id}/nps`, `GET api/soporte/nps/resumen`
- Web: después de confirmar resolución en `Tickets.razor`, aparece panel NPS inline en el drawer
- DTOs en `SoporteDtos.cs`: `NpsItem`, `RegistrarNpsRequest`, `ResumenNpsItem`

### 40.2 — Base de Conocimiento

- Schema SQL: `Conocimiento`, tabla `Conocimiento.Articulos`
- SQL: `C:\Produccion\migration_conocimiento_v1.sql` — ejecutar antes de usar
- API: `GET/POST/PUT/DELETE api/conocimiento`, `GET api/conocimiento/categorias`, `GET api/conocimiento/{id}`
- Web: `/conocimiento` (lista), `/conocimiento/{id}` (ver), `/conocimiento/nuevo` y `/conocimiento/{id}/editar` (editar)
- NavMenu: dentro del grupo CRM, bajo Tickets de Soporte
- Service: `IConocimientoService`/`ConocimientoService` en `Features/Conocimiento/`

### 40.3 — Reportes personalizados

- API: `GET api/reportes` (lista), `POST api/reportes/ejecutar`, `POST api/reportes/exportar` (Excel), `POST api/reportes/exportar-pdf` (PDF QuestPDF)
- 13 tipos: `stock_actual`, `ventas_por_periodo`, `ventas_por_articulo`, `ventas_por_cliente`, `top_articulos`, `articulos_sin_movimiento`, `rotacion_inventario`, `clientes_todos`, `clientes_nuevos`, `tickets_por_estado`, `oportunidades_embudo`, `nps_resumen`, `kardex_individual`
- Todos los queries que cruzan `Facturacion.Facturas` filtrán `VisionsConfirmado = 0` para excluir ventas de VISIONS POS del canal NEXO
- Excel: 3 filas de cabecera (título, rango de fechas, separador) antes de los datos
- PDF: `ExportarPdfAsync` con QuestPDF — tabla landscape si >5 columnas, header azul, rayas alternadas, footer con número de página
- Web: `/reportes` (módulo principal), `/reportes/ventas`, `/reportes/inventario`, `/reportes/clientes` (submodulos), `/reportes/comparativo-sedes`
- Cada submodulo tiene botón Excel + PDF por tarjeta; `/reportes` tiene ambos botones junto a "Ejecutar"
- **CSS**: cada página de reportes necesita su propio `.razor.css` con el bloque `inv-header` para que el título sea visible en modo oscuro (CSS isolation de Blazor); archivos creados: `Reportes.razor.css`, `VentasReportes.razor.css`, `InventarioReportes.razor.css`, `ClientesReportes.razor.css`
- NavMenu: junto a Business Intelligence

### 40.4 — Comparativa año a año (Dashboard)

- API: `GET api/dashboard/comparativa-yoy?meses=N` → `List<ComparativaMesItem>`
- Muestra cada mes del año actual vs el mismo mes del año anterior, con variación %
- Web: tabla en el tab Facturación de `Dashboard.razor`, entre el gráfico de ingresos y los rankings
- DTO en `DashboardDtos.cs` (Web y API): `ComparativaMesItem(Anio, Mes, NombreMes, TotalActual, TotalAnterior, VariacionPct)`

### 40.5 — Mapa de Clientes (Leaflet.js)

- Nueva página: `/crm/clientes/mapa` → `MapaClientes.razor`
- Leaflet.js cargado desde CDN (`unpkg.com/leaflet@1.9.4`) en `App.razor`
- Helper JS: `wwwroot/js/mapa-clientes.js` — función `nexoMapa.init(elementId, puntos)` / `nexoMapa.destroy`
- Usa diccionario estático de coordenadas por departamento colombiano en el componente
- Agrupa clientes por `Departamento`, hace pin de tamaño proporcional al conteo
- NavMenu: sub-link bajo Clientes en el grupo Comercial

### 40.6 — WhatsApp via Twilio

- API: `POST api/whatsapp/enviar` → `{Telefono, Mensaje}` → `{Enviado, MensajeSid, Error}`
- Usa HTTP directo a Twilio REST API (sin SDK) con Basic Auth (AccountSid:AuthToken)
- Config en `appsettings.json`: sección `Twilio { AccountSid, AuthToken, FromNumber }`
- **FromNumber por defecto = Twilio Sandbox** (`whatsapp:+14155238886`). Para producción, comprar número Twilio con WhatsApp habilitado.
- Web: botón WhatsApp en el drawer de Tickets → panel inline con campo teléfono + mensaje (pre-rellenado con contexto del ticket)
- Service: `IWhatsAppService`/`WhatsAppService` en `Features/WhatsApp/` (HttpClient inyectado)


## 41. Módulo Documentos y Contratos (octubre 2026)

Módulo independiente para generar, firmar y exportar documentos profesionales/contratos.

### Tablas SQL
- `Documentos.PlantillasDocumento` — plantillas con `Cuerpo` (texto con `{{vars}}`), `TipoEntidad` (GENERAL/CLIENTE/PROVEEDOR/EMPLEADO), `Variables` (JSON array de nombres de variables)
- `Documentos.DocumentosGenerados` — documentos generados con `Contenido` (vars sustituidas), FKs opcionales a `Crm.Clientes`, `catalogo.Proveedores`, `Rrhh.Empleados`, firma base64

### API: `NexoApi/Features/Documentos/`
- `Dtos/DocumentosDtos.cs` — PlantillaResumen, PlantillaDetalle, DocumentoResumen, DocumentoDetalle, CrearPlantillaRequest, ActualizarPlantillaRequest, GenerarDocumentoRequest, AgregarFirmaRequest
- `DocumentosService.cs` — IDocumentosService + implementación (Dapper, QuestPDF para PDF)
- `DocumentosController.cs` — endpoints `/api/documentos/plantillas` + `/api/documentos` + `/api/documentos/{id}/pdf` + `/api/documentos/{id}/firma` + `/api/documentos/{id}/archivar`
- Registrado en `Program.cs` con `AddScoped<IDocumentosService, DocumentosService>()`

### Web: `NexoWeb/Components/Pages/Documentos/`
- `ListaDocumentos.razor` — página `/documentos` con dos tabs: Documentos | Plantillas
- `EditorPlantillaDialog.razor` — crear/editar plantilla (nombre, tipo, cuerpo, variables se extraen con regex)
- `GenerarDocumentoDialog.razor` — flujo 2 pasos: (1) seleccionar plantilla + llenar vars + entidad, (2) firma en canvas con signature_pad
- `FirmaDialog.razor` — agregar firma a documento ya existente

### JS: `wwwroot/js/signaturePad.js`
- Interop con `signature_pad` (CDN `cdn.jsdelivr.net/npm/signature_pad@4.2.0`)
- API: `signaturePadInterop.init(canvasId)` / `.clear()` / `.isEmpty()` / `.toDataURL()` / `.destroy()`
- Cargado en `App.razor` junto con el CDN de signature_pad

### PDF (QuestPDF)
- `DocumentosService.ExportarPdfAsync(id)` — genera PDF A4 con header (título + entidad + fecha), body (párrafos del Contenido), sección de firma (imagen PNG decodificada de base64 + nombre + fecha firma)
- Usa `.Image(bytes).FitWidth()` (API no obsoleta de QuestPDF 2026.x)

### NavMenu
- Nuevo grupo "documentos" en `_ordenDefault` (entre rrhh y admin)
- Módulos: `DOCUMENTOS` (grupo) + `DOCUMENTOS.CONTRATOS` (hoja → `/documentos`)
- Orden 75 en `Seguridad.Modulos`

---

## 42. Combos Visions sync + Fix bajas inventario (octubre 2026)

### 42.1 — Sync bidireccional de Combos NEXO ↔ Visions (NexoSyncAgent)

Faltaba toda la parte del agente para combos. El API/SQL/UI de NEXO ya estaba, pero el agente no tenía la tarea de sincronización.

**Tablas creadas en Visions** (via `TareaInicializarVisions.cs`, idempotente `IF NOT EXISTS`):
- `dbo.NEXO_Combos` — espejo local de combos. Columnas: `ComboID IDENTITY PK`, `NexoComboID INT NULL` (ID en NEXO), `ReferenciaVisions NVARCHAR(30)`, `Nombre`, `Descripcion`, `PrecioManual DECIMAL(18,2)`, `Estado NVARCHAR(20)`, `Origen NVARCHAR(10)` (`'NEXO'` o `'VISIONS'`), `FechaModificacion DATETIME`, `Exportado BIT`, `Eliminado BIT`.
- `dbo.NEXO_CombosLineas` — ítems del combo: `ComboID`, `Orden`, `Referencia NVARCHAR(30)`, `Cantidad DECIMAL(18,4)`. PK compuesta `(ComboID, Orden)`.

**Archivos modificados/creados**:
| Archivo | Cambio |
|---|---|
| `NexoSyncAgent/NexoApiClient/Dtos/EventoDtos.cs` | + 5 records: `ComboParaVisionsDto`, `ComboItemParaVisionsDto`, `MarcarComboExportadoRequest`, `SyncComboDesdeVisionsRequest`, `SyncComboItemVisionsDto` |
| `NexoSyncAgent/NexoApiClient/INexoApiClient.cs` | + 4 métodos: `ListarCombosParaVisions`, `MarcarComboExportadoVisions`, `SyncComboDesdeVisions`, `EliminarComboVisions` |
| `NexoSyncAgent/NexoApiClient/NexoApiClient.cs` | Implementaciones de los 4 métodos |
| `NexoSyncAgent/Tareas/TareaSincronizarCombos.cs` | **Nuevo** — sync bidireccional |
| `NexoSyncAgent/Tareas/TareaInicializarVisions.cs` | + creación de `NEXO_Combos` y `NEXO_CombosLineas` |
| `NexoSyncAgent/Worker.cs` | + campo `_ultimaSyncCombos`; paso 5d llama `TareaSincronizarCombos.EjecutarAsync` |
| `NexoSyncAgent/Program.cs` | + `AddScoped<TareaSincronizarCombos>()` |

**Lógica de `TareaSincronizarCombos`**:
- Paso 1 (Visions → NEXO): lee `NEXO_Combos WHERE Origen='VISIONS' AND Eliminado=0 AND Exportado=0`, llama `SyncComboDesdeVisionsAsync`. Combos con `Eliminado=1` se eliminan en NEXO vía `EliminarComboVisionsAsync`.
- Paso 2 (NEXO → Visions): llama `ListarCombosParaVisionsAsync(ultimaSync)`, hace upsert en `NEXO_Combos`/`NEXO_CombosLineas` (NO sobreescribe combos con `Origen='VISIONS'`), llama `MarcarComboExportadoVisionsAsync`.

**Endpoints API requeridos** (ya existían antes de esta sesión):
- `GET api/integracion/sync/combos?desde={iso}` — devuelve `List<ComboParaVisionsDto>`
- `PUT api/integracion/sync/combos/{id}/exportado` — marca ExportadoVisions
- `POST api/integracion/sync/combo-desde-visions` — upsert combo desde Visions
- `POST api/integracion/sync/combo-eliminar-visions?codigoVisions={id}` — elimina combo de Visions

### 42.2 — Fix `sp_RegistrarBajaInventario`: falla con artículos con lotes

**Bug**: cuando `@LoteID IS NULL` (siempre desde la UI), el SP filtraba `s.LoteID IS NULL` — solo matches artículos sin lote. Artículos con lotes (`s.LoteID IS NOT NULL`) no devolvían ninguna fila, `@Disponible = NULL`, SP lanzaba `THROW 52001` falso aunque hubiera stock.

**Fix en `nexosql_compat2016.sql`**:
- Validación: cuando `@LoteID IS NULL`, usa `SUM(s.CantidadActual)` sobre todos los lotes `APROBADO` de la bodega (antes: single-row con `AND s.LoteID IS NULL`).
- Descuento: cursor FIFO `curLotesBaja` ordenado por `ISNULL(FechaVencimiento, '9999-12-31') ASC, InventarioID ASC` — genera una línea de `KardexMovimientos` por cada lote consumido.
- Cuando `@LoteID IS NOT NULL`: descuento directo de ese lote específico (sin cambios).
- La cabecera `BajasInventarioPerdidas.CostoUnitario` se actualiza al costo promedio ponderado real de los lotes consumidos.

**Script de patch**: `C:\Produccion\SQL\patch_sp_RegistrarBajaInventario.sql` — listo para ejecutar en cada BD cliente en `45.171.180.182\VISIONS` (DROP + CREATE, idempotente).

### 42.3 — Fix `RegistrarBaja.razor`: stock mostraba bodega incorrecta

**Bug**: `_stockArticulo` hacía `OrderByDescending(s => s.CantidadActual).FirstOrDefault()` sobre todas las bodegas/centros de costo del artículo — mostraba el stock de la bodega con MÁS stock, no de la bodega seleccionada. Llevaba al usuario a registrar una baja con cantidad mayor al stock real de su bodega.

**Fix en `NexoWeb/Components/Pages/Inventario/RegistrarBaja.razor`**:
- Eliminado `_stockArticulo` (propiedad `StockConsolidadoItem?`).
- Nuevo `_stockEnBodegaSeleccionada` (`decimal`): suma `CantidadActual` de todos los lotes del artículo en la bodega seleccionada; si no hay bodega seleccionada aún, suma todas las bodegas.
- Label "Stock disponible" cambia dinámicamente a "Stock en bodega" / "Stock total" según si hay bodega seleccionada.
- La condición del bloque info artículo cambió de `&& _stockArticulo is { } s` a solo `ArticuloSeleccionado is { } artInfo` (independiente del stock).

### 42.4 — Nota: patch SQL pendiente en producción

`patch_sp_RegistrarBajaInventario.sql` debe ejecutarse en cada BD de cliente activo en `45.171.180.182\VISIONS` antes de usar el módulo de bajas. No se ejecutó automáticamente — confirmar con el usuario antes de correr.

---

## 43. Optimización ConsultaStock / Kardex / AuditLog (octubre 2026)

### 43.1 — vw_StockConsolidado: subquery correlacionada reemplazada por window function

**Problema**: la vista tenía una subquery correlacionada para `RequierePedido` — ejecutaba `SELECT ISNULL(SUM(...), 0) FROM InventarioStock WHERE ArticuloID = a.ArticuloID` **una vez por cada fila de InventarioStock**. Con 500 artículos × 3 lotes promedio = 1500 filas → 1500 subqueries por cada carga de Consulta de Stock.

**Fix** (`nexosql_compat2016.sql`): reemplazada por `SUM(ist.CantidadActual) OVER (PARTITION BY ist.ArticuloID)` — SQL Server la evalúa una sola vez por partición. Sin cambios en columnas ni comportamiento.

**Patch de producción**: `SQL/patch_perf_stock_kardex.sql` — incluye DROP + CREATE de la vista y el índice filtrado del §43.3.

### 43.2 — ConsultarKardexAsync: eliminada recomputación de CantidadSaldo

**Problema**: `InventarioService.ConsultarKardexAsync` usaba un CTE con `SUM(k.Cantidad) OVER (PARTITION BY k.ArticuloID, k.BodegaID ORDER BY k.Fecha, k.KardexID ROWS UNBOUNDED PRECEDING)` sobre **todos** los movimientos del artículo+bodega, luego aplicaba el filtro de fecha fuera del CTE. Si un artículo tiene 5000 movimientos y el usuario filtra el último mes (50 filas), el window function procesaba los 5000 igualmente.

`KardexMovimientos.CantidadSaldo` es una columna física ya almacenada por los SPs en el momento del movimiento (cada SP hace `SELECT SUM(CantidadActual) FROM InventarioStock` y lo guarda). No hay necesidad de recomputarlo.

**Fix** (`NexoApi/Features/Inventario/InventarioService.cs`): eliminado el CTE por completo; query directa con `k.CantidadSaldo`; los filtros de fecha van en el WHERE de la query principal, permitiendo al optimizer usar `IX_Kardex_Articulo_Bodega_Fecha`.

### 43.3 — Índice filtrado IX_Kardex_Salidas_Fecha

**Problema**: la CTE `ConsumoUltimos30` en `ConsultarStockAsync` hace `WHERE Cantidad < 0 AND Fecha >= DATEADD(day,-30,...)` sin índice específico — terminaba en scan del índice `IX_Kardex_Articulo_Bodega_Fecha` descartando entradas.

**Fix**: nuevo índice `IX_Kardex_Salidas_Fecha ON KardexMovimientos(Fecha, ArticuloID) INCLUDE(Cantidad) WHERE Cantidad < 0` — cubre exactamente el patrón de acceso del CTE.

### 43.4 — AuditoriaService.ContarLogAsync: bug de inconsistencia con ListarLogAsync

**Problema**: `ListarLogAsync` hace JOIN a `Seguridad.Usuarios` para resolver `NombreUsuario` cuando es NULL, y filtra con `ISNULL(a.NombreUsuario, u.Nombres + ' ' + u.Apellidos) LIKE @pattern`. `ContarLogAsync` no tenía ese JOIN — filtraba solo `NombreUsuario LIKE @pattern`, excluyendo usuarios cuyo nombre viene del JOIN. El total paginado nunca coincidía con los resultados visibles al filtrar por nombre.

**Fix** (`NexoApi/Features/Auditoria/AuditoriaService.cs`): `ContarLogAsync` ahora tiene el mismo LEFT JOIN a `Seguridad.Usuarios` y el mismo `ISNULL(...)` que `ListarLogAsync`.

### 43.5 — Pendientes en producción

Ejecutar `SQL/patch_perf_stock_kardex.sql` en cada BD cliente en `45.171.180.182\VISIONS` para:
- Recrear `vw_StockConsolidado` con window function (§43.1)
- Crear `IX_Kardex_Salidas_Fecha` (§43.3)

El cambio de `ConsultarKardexAsync` (§43.2) y `ContarLogAsync` (§43.4) son solo C# — toman efecto con reinicio de VS (F5).

---

## 44. FirmaDialog: tab "Subir imagen" (octubre 2026)

**Antes**: `FirmaDialog.razor` solo tenía canvas de dibujo con signature_pad.

**Ahora**: dos tabs — "Dibujar" (sin cambios) y "Subir imagen".

**Tab "Subir imagen"**:
- `InputFile` oculto activado por botón vía `signaturePadInterop.clickElement(id)`.
- Imagen cargada se convierte a `data:{type};base64,...` en C# y se pasa a JS.
- Canvas de previsualización (`_imageCanvasId`) se inicializa en `OnAfterRenderAsync` con flag `_pendingImageUrl` (evita race con render).
- **Slider Tamaño** (0.2–2.0, paso 0.05): llama `redrawImage` al cambiar — reescala la imagen centrada.
- **Slider Quitar fondo blanco** (0–254, paso 2, default 200): aplica threshold a los píxeles — cualquier píxel con R,G,B > umbral se hace transparente. Útil para fotos de firma sobre papel.
- Salida: PNG con canal alfa (transparencia donde estaba el fondo blanco).

**Archivos modificados**:
- `NexoWeb/Components/Pages/Documentos/FirmaDialog.razor` — añadidos `MudTabs`, tab imagen, sliders, campos `_tabActivo/_imagenCargada/_escala/_umbral/_pendingImageUrl`.
- `NexoWeb/wwwroot/js/signaturePad.js` — añadidos `clickElement`, `initImageCanvas`, `loadImage`, `redrawImage`, `_redrawImage`, `getImageDataUrl`, `destroyImage`. El objeto `imgData` guarda `{img, ratio}` por canvasId.

---

## 45. Fix Pipeline CRM — Kanban siempre vacío (octubre 2026)

**Bugs corregidos en `NexoWeb/Components/Pages/Crm/Pipeline.razor`**:

1. **Kanban vacío (crítico)**: `leadsK` filtraba `Tipo == "LEAD"` — las oportunidades nunca aparecían en ninguna columna aunque el pipeline estuviera lleno. Fix: eliminado el filtro; Kanban ahora usa `ItemsFiltrados.ToList()` y muestra leads y oportunidades en sus columnas correspondientes. Eliminada la alerta engañosa "N oportunidades no se muestran".

2. **`_soloVencidos` no aplicado en Kanban ni tabla**: `ItemsFiltrados` retornaba `_items` sin filtrar. Fix: `ItemsFiltrados => _soloVencidos ? _items.Where(EsVencido) : _items`. La check per-item `@if (_soloVencidos && !EsVencido(item)) { continue; }` en la vista cards fue eliminada (ya cubierta por `ItemsFiltrados`).

3. **Mejora UX Kanban**: tarjetas de oportunidades muestran badge "Oportunidad", valor estimado, y el mensaje de columna vacía cambió de "Sin leads" a "Sin registros".

**Bugs adicionales corregidos (auditoría post-fix):**

4. **`CrmService.cs:816` — Leads DESCARTADO/CONTACTO_NO_UTIL visibles en pipeline**: `NOT IN ('CONVERTIDO')` → `NOT IN ('CONVERTIDO','DESCARTADO','CONTACTO_NO_UTIL')`.

5. **`Pipeline.razor:382` — Columna "Nuevo" siempre vacía**: `MapEtapaKanban` mapea `NUEVO → CONTACTO_INICIAL` pero `_etapasFlujo` tenía ambas columnas. Eliminada la columna `("NUEVO", ...)` del array.

6. **`Pipeline.razor:548` — `CambiarEtapaOportunidadAsync` hacía GET de todas las oportunidades**: reemplazado por construcción directa del `ActualizarOportunidadRequest` desde los campos del `PipelineItem` ya en memoria (sin llamada extra a la API).

7. **`CrmService.cs:697` — `CambiarEtapaLeadAsync` sin validación**: cualquier string podía grabarse como etapa. Agregado `HashSet<string> _etapasLeadValidas` y `throw ArgumentException` si no es válida.

8. **`CrmService.cs:802` — Score usa `'PROSPECTO'` que no existe**: reemplazado por etapas reales (`NUEVO/CONTACTO_INICIAL/PRESENTACION/REVISITA/VENTA_GANADA`) con pesos escalonados; etapas legacy mantenidas para retrocompatibilidad.

**Pendiente (no implementado — requiere diálogo)**: `CrearOportunidadAsync` envía `ValorEstimado: 0` hardcoded; sesga el KPI "Valor en embudo".

## 46. Auditoría y fix Horario y Asistencia (octubre 2026)

Auditoría completa del módulo. Se corrigieron **11 bugs** en `AsistenciaService.cs`, `AsistenciaController.cs`, `Asistencia.razor` y DTOs.

### Bugs críticos corregidos

1. **Sin transacciones en `CrearHorarioAsync`/`ActualizarHorarioAsync`**: un fallo entre el DELETE y los INSERTs dejaba el horario sin días. Fix: `conn.Open()` + `BeginTransaction()` + `tx.Commit()` en ambos métodos. Todos los `ExecuteAsync`/`ExecuteScalarAsync` reciben `transaction: tx`.

2. **Semana incorrecta para `SEMANA_AB`** (`TieneAlmuerzoDiaAsync` y `CalcularTardanzaAsync`): usaba `isoWeek % 4` para todos los ciclos → producía `'C'`/`'D'` para ciclos AB que solo tienen `'A'`/`'B'` en BD → 50% de las semanas sin tardanza ni almuerzo. Fix: nuevo helper `ComputarSemana(isoWeek, tipoCiclo)` — AB: `isoWeek % 2 == 1 ? "A" : "B"`, SEMANA_4: `mod4→A/B/C/D`, FIJO: `"A"` (días tienen `Semana=NULL` en BD). Ambos métodos ahora obtienen todas las filas del día (sin filtro de Semana en SQL) y filtran en C# después de computar la semana correcta con el `TipoCiclo` devuelto por el JOIN.

3. **`HorasEfectivas` ignoraba el segundo tramo** (almuerzo): calculaba solo `DATEDIFF(HoraEntrada, HoraSalida)` → 50% de las horas para empleados con almuerzo. Fix: `CASE WHEN HoraSalida2 IS NOT NULL THEN ... ELSE ...` con suma de ambos tramos.

4. **`DateTime.UtcNow` en marcado QR vs `GETDATE()` (hora local) en SQL**: empleados marcando tarde (UTC-5) podían registrarse en el día siguiente. Fix: `DateTime.Now`.

5. **Salida anterior a entrada aceptada en marcado manual**: no había validación `hora > HoraEntrada`. Fix: check en bloque SALIDA antes de cada UPDATE.

### Bugs de seguridad corregidos

6. **Cualquier empleado podía ver asistencia de todos**: `GET /lista` sin restricción de rol. Fix: si no es `Administracion`, el controller fuerza `empleadoId = empId` del usuario actual (no puede ver otros empleados).

7. **Endpoints de escritura de horarios sin rol**: `POST/PUT/DELETE horarios`, `PATCH toggle-activo`, `POST empleados/{id}/horario` y `PUT config-qr` tenían `[Authorize]` sin rol. Fix: todos cambiados a `[Authorize(Roles = "Administracion")]`.

### Bug de UI corregido

8. **`HoraEntrada2`/`HoraSalida2` no aparecían en la tabla ni tarjetas**: el DTO `RegistroAsistenciaItem` no incluía esos campos ni en `NexoApi/Dtos` ni en `NexoWeb/Common/Dtos/RrhhDtos.cs`. Fix: campos agregados al DTO en ambos proyectos, columnas `Entrada 2`/`Salida 2` en tabla, filas condicionales en tarjetas.

### Bugs menores pendientes (no bloqueantes)

- **BUG 10 — Turnos nocturnos no soportados**: `Fecha = hora.Date` falla si la salida es el día siguiente. Requiere cambio de esquema (columna `FechaReferencia`) — pospuesto.
- **BUG 14 — UI no valida `HoraSalida > HoraEntrada` al crear/editar horarios**: en `NuevoHorarioDialog.razor` y `EditarHorarioDialog.razor`. Menor, el backend ya valida en marcado manual.
- **BUG 15 — Toggle desactiva horario con empleados sin advertencia**: el toggle deja de calcular tardanza para empleados asignados sin avisar. Menor, no corrompe datos.
- **BUG 16 — Etiqueta "Marcar SALIDA (almuerzo)"** en la primera salida aunque no sea almuerzo. En `MarcarAsistencia.razor`.
- **BUG 17 — Error silencioso en `VerHorarioDialog` al cargar empleados**: `catch { _asignados = []; }` sin Snackbar.
- **BUG 18 — UNIQUE constraint no previene duplicados con `Semana = NULL`**: SQL Server no garantiza unicidad sobre NULL. Fix sugerido: índice filtrado `WHERE Semana IS NULL`. No implementado todavía.

## 47. Subproductos anclados a Orden de Producción (octubre 2026)

Implementa la generación automática de subproductos/mermas aprovechables (ej. aserrín, sobrantes) al cerrar una OP.

### Tablas nuevas

- **`Produccion.RecetaBOM_Subproducto`** — define qué subproductos genera cada receta, con cantidad por lote base y bodega destino opcional por subproducto.
- **`Produccion.OrdenProduccionSubproducto`** — registra los subproductos realmente generados al cerrar cada OP (lote, cantidad, kardex ID).

### Tipo Kardex nuevo

- **`ENTRADA_SUBPRODUCTO` (ID 13, signo +1)** — distingue en el kardex las entradas de subproductos de las entradas de PT.

### SP modificado: `sp_CerrarOrdenProduccion`

Ahora incluye cursor `curSub` al final de la transacción (justo antes del COMMIT). Si la receta no tiene subproductos activos, el cursor abre y cierra con 0 iteraciones — comportamiento existente intacto. Por cada subproducto activo:
1. Calcula `CantidadGenerada = CantidadPorLoteBase × (CantidadProducidaReal / RendimientoBase)`.
2. Crea lote `SUB-OP{id}-A{subID}` en `Inventario.Lotes`.
3. Actualiza `Inventario.InventarioStock` via MERGE en la bodega destino (o `BodegaDestinoPT` si no tiene bodega propia).
4. Inserta movimiento Kardex `ENTRADA_SUBPRODUCTO`.
5. Inserta fila en `Produccion.OrdenProduccionSubproducto`.

### Endpoints API nuevos

| Método | Ruta | Descripción |
|--------|------|-------------|
| GET  | `api/produccion/ordenes/recetas/{recetaId}/subproductos` | Lista subproductos de la receta |
| POST | `api/produccion/ordenes/recetas/{recetaId}/subproductos` | Agrega subproducto a receta |
| DELETE | `api/produccion/ordenes/recetas/subproductos/{id}` | Elimina subproducto de receta |
| GET  | `api/produccion/ordenes/{id}/subproductos` | Lista subproductos generados por una OP |

### Archivos modificados

- `NexoApi/Features/Produccion/Dtos/OrdenProduccionDtos.cs` — DTOs: `SubproductoRecetaItem`, `SubproductoOpItem`, `AgregarSubproductoRecetaRequest`
- `NexoApi/Features/Produccion/OrdenesProduccionService.cs` — 4 métodos nuevos + interface actualizada
- `NexoApi/Features/Produccion/OrdenesProduccionController.cs` — 4 endpoints nuevos
- `SQL/nexosql_compat2016.sql` — tablas, FKs, tipo Kardex, SP modificado
- `SQL/patch_subproductos_op.sql` — patch idempotente para BDs existentes en producción

### Pendiente

- Ejecutar `patch_subproductos_op.sql` en cada BD cliente en `45.171.180.182\VISIONS`.
- UI en Blazor: panel "Subproductos" en la vista de receta BOM y en la ficha de OP cerrada.

## 48. Módulo Carpintería — Sistema de Medidas (octubre 2026)

Activa con toggle **Settings → Tipo de Negocio → Sistema de Medidas** (columna `SistemaMedidas BIT` en `Organizacion.ConfiguracionEmpresa`, surfaceado en `ConfiguracionEmpresaState.SistemaMedidas`).

### Tablas nuevas (5)

| Tabla | Descripción |
|---|---|
| `Produccion.DespiecePiezas` | Piezas de corte por línea BOM (RecetaDetalleID FK) |
| `Produccion.PlanCorte` | Cabecera plan de corte por OP; AnchoSierra DECIMAL(8,2) |
| `Produccion.PlanCortePieza` | Piezas dentro del plan; FK ON DELETE CASCADE a PlanCorte |
| `Produccion.OrdenEtapa` | Etapas por OP (PENDIENTE/EN_PROCESO/COMPLETADA); FechaCreacion |
| `Produccion.SobranteMaterial` | Retazos reutilizables; estados DISPONIBLE/USADO/DESECHADO |

**Script:** `SQL/patch_carpinteria_v1.sql` — idéntico a los bloques en `nexosql_compat2016.sql`.

### Controllers API nuevos (en NexoApi/Features/Produccion/)

- `DespiecePiezasController.cs` — rutas bajo `api/produccion`
- `PlanCorteController.cs` — incluye `CalcularEstadisticas` (aprovechamiento %, kerf, pies tabla)
- `OrdenEtapaController.cs` — inicializa 6 etapas default: CORTE→MECANIZADO→ARMADO→LIJADO→PINTURA→DESPACHO
- `SobranteMaterialController.cs` — `api/produccion/sobrantes`

### DTOs Web

`NexoWeb/Common/Dtos/CarpinteriaDtos.cs` — todos los records cliente para los 4 controllers.

### Componentes UI nuevos (NexoWeb/Components/Pages/Produccion/)

| Componente | Acceso |
|---|---|
| `DespiecePiezasDialog.razor` | Recetas → detalle → ícono ✂️ por línea BOM |
| `PlanCorteDialog.razor` | Órdenes → ícono ✂️ por orden |
| `EtapasOrdenDialog.razor` | Órdenes → ícono árbol por orden |
| `SobrantesPage.razor` | `/produccion/sobrantes` (nav lateral, solo si SistemaMedidas=true) |

### Archivos modificados

- `Settings.razor` — toggle SistemaMedidas en sección Tipo de Negocio
- `EditarArticulo.razor` — sección Dimensiones físicas (Área, Volumen, Pies tabla, Peso)
- `RecetaDetalleDialog.razor` — columna Despiece cuando SistemaMedidas=true
- `ListaOrdenes.razor` — botones Plan de corte + Etapas cuando SistemaMedidas=true
- `NavMenu.razor` — enlace Sobrantes bajo Producción cuando SistemaMedidas=true
- `GestionEmpleadoDialog.razor` — tab Horas Extras (`Rrhh.HorasExtras`)
- `nexosql_compat2016.sql` — 5 tablas carpintería + `SistemaMedidas` en ConfiguracionEmpresa + `Produccion.MedidasArticulo` + `Rrhh.HorasExtras`

### Pendiente

- Ejecutar `patch_carpinteria_v1.sql` en cada BD cliente en `45.171.180.182\VISIONS`.

## 49. RRHH v3 — Contratos, Saldo Vacaciones, Alertas, Export Excel (octubre 2026)

### Nuevas tablas (1)
- `Rrhh.Contratos`: contrato laboral por empleado. Campos: TipoContrato (FIJO/INDEFINIDO/OBRA_LABOR/TEMPORAL/PRACTICAS), FechaInicio, FechaFin (nullable), SalarioBase, Notas, Estado (ACTIVO/TERMINADO/NO_RENOVADO).

### Nuevos controllers
- `ContratosController.cs` — `GET/POST api/rrhh/empleados/{id}/contratos`, `PATCH api/rrhh/contratos/{id}/estado`, `DELETE api/rrhh/contratos/{id}`

### Nuevos endpoints en EmpleadosController
- `GET api/rrhh/empleados/{id}/saldo-vacaciones` — computa DiasGanados (15/año pro-rata), DiasTomados (ausencias VACACIONES+APROBADA), DiasDisponibles.
- `GET api/rrhh/empleados/alertas` — capacitaciones por vencer (30 días) + contratos por vencer (30 días, tolera tabla ausente) + ausencias PENDIENTE.
- `GET api/rrhh/empleados/exportar/excel` — Excel con listado completo de empleados (ClosedXML via ExportService.GenerarExcelEmpleados).

### ExportService
- `GenerarExcelEmpleados(IEnumerable<EmpleadoExportRow>)` — 12 columnas, mismo patrón que GenerarExcelArticulos.

### UI
- `GestionEmpleadoDialog.razor` — nuevo tab "Contratos" (form crear + tabla) + bloque saldo vacaciones al inicio del tab Ausencias. `OnInitializedAsync` usa `Task.WhenAll` para cargar todo en paralelo.
- `Empleados.razor` — banner de alertas debajo de InfoAyuda (chips agrupados por tipo); botón icono Export Excel en header.

### Nuevos DTOs (ambos proyectos)
- `ContratoItem`, `CrearContratoRequest`, `ActualizarEstadoContratoRequest`, `SaldoVacacionesItem`, `AlertaRrhh`, `EmpleadoExportRow` (solo API).

### Pendiente
- Ejecutar `patch_rrhh_contratos.sql` en cada BD cliente en `45.171.180.182\VISIONS`.

## 50. PDF de Facturas y Órdenes de Compra (octubre 2026)

### Nuevos archivos (API)
- `NexoApi/Features/Facturacion/FacturaPdfService.cs` — QuestPDF A4; logo empresa, datos cliente, tabla de líneas zebra, totales, detalle de pagos, notas.
- `NexoApi/Features/Compras/OrdenCompraPdfService.cs` — QuestPDF A4; logo empresa, datos proveedor, tabla de líneas con columnas Pedido/Recibido, totales.

### Nuevos endpoints
- `GET api/facturacion/facturas/{id}/pdf` → `FacturacionController` inyecta `FacturaPdfService`.
- `GET api/compras/ordenes/{id}/pdf` → `OrdenesCompraController` inyecta `OrdenCompraPdfService`.

### UI
- `Facturas.razor` — `@inject IJSRuntime JS` + botón `PictureAsPdf` en tabla Pendientes, cards Pendientes, tabla Historial. `DescargarPdfAsync(int, string?)` usa `ApiClient.GetBytesAsync` → `nexoDescargarArchivo`.
- `ListaOrdenesCompra.razor` — `@inject IJSRuntime JS` + botón PDF en panel detalle, cards Historial, tabla Historial. `DescargarPdfOCAsync(int)` mismo patrón.

### Registrado en Program.cs
```csharp
builder.Services.AddScoped<NexoApi.Features.Facturacion.FacturaPdfService>();
builder.Services.AddScoped<NexoApi.Features.Compras.OrdenCompraPdfService>();
```

### Sin cambios de BD ni SQL pendiente.

---

## 51. Cuadrar Horario (octubre 2026)

Nuevo módulo en RRHH > Tiempo (tab 4 "Cuadrar Horario").

### Tablas nuevas (SQL en `NexoApi/sql/migration_cuadre_horario_v1.sql` — pendiente ejecutar)
- `Rrhh.PlantillaHorario` — plantillas de optimización (nombre, empleado opcional, horario base opcional)
- `Rrhh.RestriccionHorario` — reglas/restricciones por plantilla, ON DELETE CASCADE
- `Rrhh.HorarioGenerado` — horarios generados (modo, rango, totales)
- `Rrhh.HorarioGeneradoDia` — días individuales del horario generado

### Tipos de restricción soportados
| TipoRestriccion | Parámetros JSON | Efecto |
|---|---|---|
| `SIEMPRE_LIBRE` | `{"DiaSemana":6}` | Ese día de semana siempre libre |
| `SIEMPRE_TRABAJA` | `{"DiaSemana":6}` | Ese día de semana siempre trabaja |
| `PRIMER_DIA_SEMANA_MES` | `{"DiaSemana":6}` | Primer [día] del mes = trabajo |
| `ULTIMO_DIA_SEMANA_MES` | `{"DiaSemana":6}` | Último [día] del mes = trabajo |
| `TURNO_DIA_SEMANA` | `{"DiaSemana":6,"Entrada":"08:00","Salida":"14:00"}` | Horario diferente ese día |
| `FECHA_TRABAJA` | `{"Fecha":"2026-12-25"}` | Fecha específica = trabajo |
| `FECHA_LIBRE` | `{"Fecha":"2026-12-25"}` | Fecha específica = libre |
| `MAX_DIAS_CONSECUTIVOS` | `{"Max":5}` | Fuerza descanso al exceder racha |
| `MIN_HORAS_SEMANA` | `{"Horas":40}` | Alerta si semana queda bajo mínimo |
| `MAX_HORAS_SEMANA` | `{"Horas":48}` | Alerta si semana excede máximo |

### Modos de generación
- `MES`: 1 mes desde fecha inicio
- `ANO`: 12 meses desde fecha inicio
- `PERMANENTE`: 2 años hacia adelante
- `TEMPORAL`: rango personalizado

### API (`api/rrhh/cuadre/...`)
- CRUD plantillas + restricciones
- `POST plantillas/{id}/generar` → genera y persiste
- `GET generados/{id}/exportar/pdf` → QuestPDF calendario A4 landscape
- `GET generados/{id}/exportar/excel` → ClosedXML 2 hojas (Resumen + Horario)

### Archivos clave
- `NexoApi/Features/Rrhh/HorarioCuadreService.cs` — algoritmo puro C#, sin SP
- `NexoApi/Features/Rrhh/HorarioCuadreController.cs`
- `NexoApi/Features/Rrhh/HorarioCuadrePdfService.cs`
- `NexoApi/Common/Export/ExportService.cs` → `GenerarExcelHorario()`
- `NexoWeb/Components/Pages/Rrhh/CuadrarHorario.razor` — componente completo con todos los diálogos

## 52. NEXO↔Visions TipDoc/TipoMovimiento + limpieza de menú (octubre 2026)

### TipDoc/TipoMovimiento flow — NEXO→VISIONS (salidas y entradas)

Completado el flujo bidireccional de selección de tipo de documento al confirmar en VISIONS.

#### Salidas (NEXO→VISIONS vía frm_nexo + FRMVENTAS)
- `frm_nexo.vb`: combo `cbo_tipdoc` rellena con `{FACTURA, COTIZACION, REMISION, ORDEN COMPRA}` (TIQUETE quitado — no existe en FRMVENTAS). Al seleccionar fila, pre-carga el TipDoc de NEXO. btn_facturar_Click guarda `Variables.NEXO_TIPDOC_PENDIENTE` antes de llamar `facturar_pedido_web`.
- `FRMVENTAS.vb` — confirm post-GRABAR: usa `NEXO_TIPDOC_PENDIENTE` para TipDocVisions; solo limpia vars si SP retorna True (conditional reset — permite reintentar si falla).
- `FRMVENTAS.vb` — `select_tipdoc()` (~línea 1462): guard `If Variables.NEXO_FACTURA_PENDIENTE = 0 Then` alrededor de los overrides `FIJAORDCOM`/`BORRASALI` — evita que BUSCACONSECUTIVO corra con TipDoc incorrecto.

#### Entradas (NEXO→VISIONS vía frm_nexo_entradas + FRMENTRADAS)
- `frm_nexo_entradas.vb`: nuevo `cbo_tipmov {FACTURA, REMISION, PEDIDO}`. NEXO devuelve `TipoMovimiento='COMPRA'` por defecto → mapeado a `FACTURA`. btn_recibir_Click guarda `Variables.NEXO_TIPMOV_PENDIENTE` antes de llamar `recibir_pedido_nexo`.
- `FRMENTRADAS.vb` — `recibir_pedido_nexo`: re-aplica `NEXO_TIPMOV_PENDIENTE` DESPUÉS de `buscarDocumento()` (rama N>1 puede sobreescribir TIPDOC en líneas 3782/3796) y llama `BUSCACONSECUTIVO()`. NroDoc usa `txt_prefijo + NRODOC`. Conditional reset. FormClosing + LIMPIAR() también limpian vars.

#### Variables nuevas en Variables.vb
```vb
Public Shared NEXO_TIPDOC_PENDIENTE As String = ""   ' TipDoc elegido en frm_nexo
Public Shared NEXO_TIPMOV_PENDIENTE As String = ""   ' TipDoc elegido en frm_nexo_entradas
```

#### TareaInicializarVisions — guard Estado='PENDIENTE'
`NEXO_SP_ConfirmarFactura` y `NEXO_SP_ConfirmarPedido` ahora incluyen `AND Estado = 'PENDIENTE'` en el WHERE — impide reconfirmar documentos ya procesados si el agente reinicia.

### VISIONS→NEXO cotización — sin movimiento de inventario (confirmado)

`IntegracionService.cs` líneas 258-267: cuando llega un evento con `TipDoc='COTIZACION'`, solo marca `Procesado=1` **sin** ejecutar `sp_ProcesarEventoEntrante`. El SP de inventario solo corre para FACTURA/REMISION/TIQUETE. Al convertir cotización a factura en VISIONS, se genera un documento nuevo (FACTURA en MOVDETALLES) que el agente exporta como evento separado con stock real.

**Script limpieza BDs existentes**: `SQL/patch_limpieza_cotizaciones_visions.sql` — inserta en `FacturasExportadasVisions` las cotizaciones antiguas (pre-Fix A) con VisionsConfirmado=0 y sin cotización activa referenciándolas, para que el agente no las re-exporte.

### Limpieza NavMenu.razor

Items removidos (contenido ya accesible desde workspace o dashboard):

| Item removido | Estaba en workspace |
|---|---|
| Cotizaciones (`/crm/cotizaciones`) | Módulo desactivado |
| Horarios | `TiempoWorkspace` (`/rrhh/tiempo`) |
| Asistencia | `TiempoWorkspace` |
| Ausencias y Vacaciones | `TiempoWorkspace` |
| Cargos y Departamentos | `EstructuraWorkspace` (`/rrhh/estructura`) |
| Organigrama | `EstructuraWorkspace` |
| Comisiones | `CompensacionWorkspace` (`/rrhh/compensacion`) |
| Reportes > Comparativo Sedes | Ya en dashboard BI |

RRHH nav resultado: **Empleados · Gestión de Tiempo · Compensación · Estructura**

### ImportarXmlController — error format

`catch (Exception ex)` ahora devuelve `StatusCode(500, new { error = "..." })` en lugar de string plano — el cliente puede parsear el mensaje real en vez de mostrar "Internal Server Error".

### ConocimientoController — constructor duplicado eliminado

Había dos constructores (uno sin `IWebHostEnvironment`). El segundo causaba error al intentar acceder `_env` en `SubirImagen`/`ServirImagen`. Eliminado. La tabla `Conocimiento.Articulos` ya existe en `nexosql_compat2016.sql` — si la BD de producción da error 500 en Base de Conocimiento, verificar que el compat fue ejecutado en esa BD.

### Imágenes en BD, no en disco — Conocimiento y Soporte (octubre 2026)

`ConocimientoController` y `SoporteController` ya **no** usan `IWebHostEnvironment` ni carpeta `Storage/`. Las imágenes se guardan en BD como `VARBINARY(MAX)`.

**Tablas nuevas** (idempotentes en compat):
- `Conocimiento.Imagenes` — `ImagenID UNIQUEIDENTIFIER PK`, `Nombre NVARCHAR(200) UNIQUE`, `Contenido VARBINARY(MAX)`, `ContentType NVARCHAR(100)`, `FechaCreacion DATETIME2`
- `Soporte.Imagenes` — misma estructura

**Flujo**:
- `POST api/conocimiento/imagenes` → lee bytes en `MemoryStream`, `INSERT INTO Conocimiento.Imagenes`, devuelve `{ Url = "api/conocimiento/imagenes/{guid.ext}" }`
- `GET api/conocimiento/imagenes/{nombre}` → `SELECT Contenido, ContentType WHERE Nombre = @Nombre`, devuelve `File(bytes, contentType)`
- Idem para `api/soporte/imagenes`

**Dependencia de inyección**: ambos controllers reciben `IDbConnectionFactory _db` (Dapper, igual que servicios). No inyectan `IWebHostEnvironment`.

**Pendiente en producción**: ejecutar scripts en cada BD de cliente antes de subir esta versión de la API:
```sql
-- Conocimiento.Imagenes
IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA='Conocimiento' AND TABLE_NAME='Imagenes')
CREATE TABLE Conocimiento.Imagenes ( ... );  -- ver nexosql_compat2016.sql

-- Soporte.Imagenes
IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA='Soporte' AND TABLE_NAME='Imagenes')
CREATE TABLE Soporte.Imagenes ( ... );  -- ver nexosql_compat2016.sql
```

## 53. Grupos Base de Conocimiento (octubre 2026)

Artículos de Base de Conocimiento pueden anclarse a un grupo. Grupos son filtrables desde `ConocimientoIndex.razor` con chips.

### Tablas nuevas (en nexosql_compat2016.sql — **pendiente en producción**)
```sql
Conocimiento.Grupos (GrupoID PK IDENTITY, Nombre NVARCHAR(100) NOT NULL, Descripcion NVARCHAR(500) NULL,
                     Orden INT DEFAULT 0, Activo BIT DEFAULT 1)
-- Columna nueva en tabla existente:
ALTER TABLE Conocimiento.Articulos ADD GrupoID INT NULL
-- FK: FK_ConocimientoArticulos_Grupos → Conocimiento.Grupos(GrupoID)
```

### Archivos clave
- `ConocimientoService.cs` — `ListarGruposAsync`, `CrearGrupoAsync`, `ActualizarGrupoAsync`, `EliminarGrupoAsync` (soft delete); LEFT JOINs incluyen `AND g.Activo = 1` para no mostrar grupos eliminados
- `ConocimientoDtos.cs` — `GrupoItem`, `CrearGrupoRequest`, `ActualizarGrupoRequest`; `ArticuloResumenItem` y `ArticuloItem` incluyen `int? GrupoID, string? GrupoNombre`
- `ConocimientoController.cs` — endpoints `GET/POST/PUT/DELETE api/conocimiento/grupos`; `GET api/conocimiento` acepta `?grupoId={int}`
- `GestionarGruposDialog.razor` — dialog CRUD inline (edición en fila, agregar al pie); `MudDialogInstance` (no `IMudDialogInstance`)
- `ConocimientoIndex.razor` — chips "Todos" + uno por grupo activo; icono carpeta abre dialog
- `ArticuloEditar.razor` — `MudSelect T="int?"` con Placeholder="Sin grupo"; limpia `_grupoId` si grupo fue soft-deleted
- `ArticuloVer.razor` — chip `Color.Secondary Filled` para grupo antes del chip de categoría

### Reglas UX
- `GrupoID` nullable — artículo sin grupo es válido
- Soft delete (`Activo=0`) no rompe artículos existentes; solo desaparece de filtros y selects
- `_guardando` siempre en `try/finally` en el dialog para no atascar botones ante error de API

### Bugs corregidos post-review (misma sesión oct 2026)
1. `GestionarGruposDialog` — `EliminarGrupo` llamaba `MudDialog.Close()` → cerraba al primer delete; eliminado, solo `Cerrar()` cierra el dialog
2. `GestionarGruposDialog` — `AgregarGrupo` y `GuardarEdicion` sin `try/finally` → `_guardando` atascado si API falla; envueltos en `try/finally`
3. `ConocimientoService` — LEFT JOIN sin `AND g.Activo = 1` → grupos soft-deleted aparecían en chips de artículos; corregido en ambas queries (`ListarAsync` y `ObtenerAsync`)
4. `ArticuloEditar` — al editar artículo con grupo soft-deleted, `_grupoId` retenía el ID eliminado; ahora se limpia si grupo no está en lista activa: `art.GrupoID.HasValue && _grupos.Any(g => g.GrupoID == art.GrupoID) ? art.GrupoID : null`

## 55. Bugs corregidos oct 2026 — Barras + Comisiones

### XmlComprasService — Invalid column name 'Barras'
`Catalogo.Tarjetas` no tiene columna `Barras`. `XmlComprasService.cs` la referenciaba en SELECT y WHERE.
Fix: query simplificado a solo `WHERE Referencia IN @Codigos`. Artículos sin `Referencia` coincidente van a "Sin resolver". `TarjetaRow` record actualizado sin `Barras`.
**Pendiente futuro:** si se necesita matching por código de barras, agregar `Barras NVARCHAR(100) NULL` a `Catalogo.Tarjetas` y restaurar búsqueda dual.

### Comisiones — error 500 al cargar
`Rrhh.ConfigComision` y `Facturacion.Facturas.VendedorID` nunca se migraron a BD.
Fix: ambos agregados a `nexosql_compat2016.sql` (idempotentes). **Ejecutar script en cada BD cliente.**
- `Facturacion.Facturas.VendedorID INT NULL` + FK a `Rrhh.Empleados`
- `Rrhh.ConfigComision` (ConfigID PK, EmpleadoID UNIQUE, PorcentajeBase, MetaMensual, BonoPorMeta, Activo)
Facturas existentes quedan con `VendedorID NULL` → comisiones históricas en $0 (esperado).

## 56. Mejoras Base de Conocimiento — Imágenes + Excerpt + Búsqueda (oct 2026)

### Proxy de imágenes en Program.cs (NexoWeb)
`/api/conocimiento/imagenes/{nombre}` y `/api/soporte/imagenes/{nombre}` no tenían proxy en NexoWeb. Las imágenes en `<img src="...">` llegaban a NexoWeb → 404. Agregadas ambas rutas usando la función `ProxyImagen` existente, igual que otros endpoints de imagen.

### Editor — imágenes como thumbnails (no markdown en textarea)
`ArticuloEditar.razor` ya no inserta `![imagen](url)` en `_contenido`. Ahora:
- Imágenes subidas van a `List<string> _imagenesAdjuntas`
- Se muestran como thumbnails 52×52 debajo del textarea con botón × para eliminar
- Al cargar artículo existente: regex `!\[[^\]]*\]\(([^)]+)\)` extrae URLs de imágenes del contenido y las separa a `_imagenesAdjuntas`; `_contenido` muestra solo texto
- `ContenidoFinal()` recompone `_contenido + "\n" + imágenes markdown` antes de guardar

### Index — excerpt + thumbnail en tarjetas
`ConocimientoIndex.razor` tarjetas ahora muestran:
- Excerpt de 110 chars del contenido (markdown de imágenes removido con regex)
- Thumbnail 52×52 de primera imagen si el artículo tiene una
- Helpers `Excerpt(contenido)` y `PrimerImagen(contenido)` inline en `@code`

### Búsqueda en contenido
`ConocimientoService.ListarAsync` WHERE ahora incluye `OR a.Contenido LIKE '%' + @Busqueda + '%'`. `ArticuloResumenItem` DTO incluye `string? Contenido` tanto en API como en Web.

## 54. Devoluciones (octubre 2026)

Módulo en `Features/Facturacion/` — `DevolucionController`, `DevolucionService`, `DevolucionDialog.razor`.

### Tipos
| Tipo | Acción inventario | Kardex |
|---|---|---|
| `CLIENTE` | Stock sube (MERGE InventarioStock) | `ENTRADA_DEVOLUCION_CLIENTE` |
| `PROVEEDOR` | Stock baja (UPDATE, valida disponible) | `SALIDA_DEVOLUCION_PROVEEDOR` |

### Flujo `CrearAsync`
1. INSERT cabecera `Facturacion.Devoluciones` (con `FacturaOrigenID` nullable)
2. Resuelve `TipoMovID` de `Kardex.TiposMovimientoKardex` por `Codigo` — lanza si no existe
3. Resuelve `BodegaVentaVisionsID` de `Organizacion.CentrosCosto` — **requerido**, lanza si NULL
4. Por cada línea: INSERT `Facturacion.DevolucionLineas` → MERGE/UPDATE `Inventario.InventarioStock` → INSERT `Kardex.KardexMovimientos`
5. UPDATE `StockRestituido=1` → commit

### Restricciones
- `CentroCostoID` requerido con `BodegaVentaVisionsID` configurado
- PROVEEDOR valida stock disponible antes de restar — error explícito con cantidades
- Sin reverso: no existe endpoint de anulación
- No genera nota crédito electrónica DIAN

## 57. Fixes Reportes + Canal Visions + Estado Facturas (oct 2026)

### 57.1 — Fix CanalPrincipal incorrecto en reportes
- **Problema**: reportes mostraban canal "NEXO" para artículos vendidos solo en Visions POS
- **Causa**: CTEs `nexo` en `ReportesService.cs` no excluían facturas creadas por el agente (`VisionsConfirmado = 1`)
- **Fix**: `AND f.VisionsConfirmado = 0` en los 5 CTEs nexo de: `ventas_por_periodo`, `ventas_por_articulo`, `ventas_por_cliente`, `top_articulos`, `rotacion_inventario`

### 57.2 — Chip "Pag. Visions" en Facturas.razor
- **Problema**: facturas pagadas en Visions mostraban chip rojo "Pendiente" en NEXO (pagos ocurren en Visions, tabla Pagos de NEXO queda vacía → Estado="PENDIENTE")
- **Fix**: cuando `VisionsConfirmado = true` → chip verde "Pag. Visions" en las 4 ubicaciones (tabla/cards × PENDIENTES/HISTORIAL)
- La pestaña PENDIENTES ya los filtraba correctamente (soloNoPagadas=true agrega `AND f.VisionsConfirmado = 0`)

### 57.3 — Reportes: Excel con fechas + PDF
- Excel: 3 filas cabecera (título en azul bold 14pt, rango "Período: DD/MM/YYYY — DD/MM/YYYY" en gris itálico, separador), datos inician fila 5
- PDF: endpoint `POST api/reportes/exportar-pdf`, `ExportarPdfAsync` con QuestPDF (landscape si >5 columnas, header azul, rayas, paginado)
- Botón "Exportar PDF" (Color.Error) en `/reportes` y en cada tarjeta de submodulos

### 57.4 — Fix títulos invisibles en modo oscuro (reportes)
- **Causa**: 4 páginas de reportes sin `.razor.css` → CSS isolation de Blazor no aplica `.inv-header__title { color: var(--n-text-1) }` → browser default negro invisible en fondo oscuro
- **Fix**: creados `Reportes.razor.css`, `VentasReportes.razor.css`, `InventarioReportes.razor.css`, `ClientesReportes.razor.css` con bloque `inv-header` estándar

### 57.5 — Fix cotizaciones procesadas como facturas (patch SQL ejecutado)
- **Problema**: versiones anteriores del agente llamaban `sp_ProcesarEventoEntrante` para TipDoc=COTIZACION → decrementaba stock, creaba Kardex, aumentaba `InventarioReportadoVisions`
- **Fix agente**: `esCotizacion` check en `IntegracionService.cs` líneas ~260 y ~1085 (main + reproceso) — bug no puede repetirse
- **Patch BD**: `SQL/patch_reproceso_cotizaciones.sql` — revertir stock/kardex/InventarioReportadoVisions de cotizaciones ya procesadas. **Ejecutar en producción** (cambiar ROLLBACK→COMMIT después de verificar diagnóstico)

## 58. Fix doble descuento ENTREGA+FACTURA (oct 2026)

### Problema
Visions genera dos eventos `TipoEvento='VENTA'` para una misma venta cuando existe flujo ENTREGA?FACTURA:
- ENTREGA (fecha entrega f�sica) ? NEXO procesaba y descontaba stock
- FACTURA (fecha facturaci�n, 1 d�a despu�s) ? NEXO volv�a a descontar stock

Resultado: stock doble-decrementado para esas referencias. Detectado comparando reporte Visions "RPREFERENCIASVENDIDAS" vs `EventosEntrantes`: REF 473 (+1 ud) y REF 630 (+2 uds) en el per�odo 29/09�29/10/2026.

### Fix en c�digo (`IntegracionService.cs` ~l�nea 260)
Cuando llega `TipDoc='FACTURA'`: verificar si existe `ENTREGA` procesada del mismo art�culo en �3 d�as.
- Si existe ? marcar FACTURA como procesada sin descontar stock (ENTREGA ya lo hizo)
- Si no existe ? procesar FACTURA normalmente (venta directa sin ENTREGA previa)

```csharp
var facturaConEntregaPrevia = false;
if (string.Equals(r.TipDoc, "FACTURA", StringComparison.OrdinalIgnoreCase))
{
    facturaConEntregaPrevia = await connection.ExecuteScalarAsync<int>(@"
        SELECT COUNT(1) FROM Integracion.EventosEntrantes
        WHERE CodigoArticuloVisions = @Ref AND CentroCostoID = @CcId
          AND TipDoc = 'ENTREGA' AND Procesado = 1
          AND ABS(DATEDIFF(day, FechaEventoOrigen, @Fecha)) <= 3",
        new { Ref = r.CodigoArticuloVisions, CcId = centroCostoId, Fecha = r.FechaEventoOrigen }) > 0;
}
if (esCotizacion || facturaConEntregaPrevia) { /* solo Procesado=1, sin stock */ }
```

### Patch BD
`SQL/patch_revertir_factura_entrega_duplicada.sql` � **pendiente ejecutar en producci�n**
- Revierte Kardex de las 2 FACTURAs duplicadas (REF 473: 1 ud, REF 630: 2 uds)
- Suma 3 unidades a `InventarioStock` de los art�culos afectados

### Nota sobre precios
`PrecioArticuloVisions` en `EventosEntrantes` es precio snapshot al momento del evento.
Si Visions aplica descuento o cambia precio en la factura final, NEXO NO recibe ese cambio
(el trigger solo dispara en INSERT de MOVDETALLES, no en UPDATE de precios).
Diferencia detectada en comparativo: $17.7M entre total PDF Visions y total NEXO para per�odo 29/09�29/10/2026 � causa normal, no bug.

## 59. Dashboard BI � Tab Inventario fix + Tab Cotizaciones nuevo (noviembre 2026)

### 59.1 � Fix Tab Inventario: fecha no filtraba articulos top

`sqlTop` en `DashboardService.cs` consultaba `Inventario.vw_StockConsolidado` (snapshot sin filtro de fecha).
Reemplazado por query directo a `Kardex.KardexMovimientos` filtrado por `@Desde`/`@Hasta`.
Los top articulos ahora reflejan el periodo seleccionado, no el stock actual total.

Nuevos DTOs en ambos `DashboardDtos.cs` (Api y Web):
- `MovimientoDiaItem(DateTime Fecha, decimal Entradas, decimal Salidas)` � un punto por dia
- `MovimientosInventarioPeriodo` ampliado con `List<MovimientoDiaItem> MovimientosDiarios`

Nuevo endpoint `GET api/dashboard/movimientos-inventario` acepta `DateTime? desde, DateTime?
 hasta` (nullable con defaults de 30 dias � corregido en code review, ver 59.3).

Nuevo grafico de barras diario Entradas/Salidas en el tab Inventario del Dashboard.

### 59.2 � Tab Cotizaciones (nuevo, indice 7) � Reportes pasa a indice 8

Tab completo de BI para cotizaciones. Lazy load en `OnTabChangedAsync(index == 7)`.

**Endpoint:** `GET api/dashboard/cotizaciones?desde=&hasta=`
**Metodo servicio:** `ObtenerResumenCotizacionesPeriodoAsync(DateTime desde, DateTime hasta)`

**DTOs nuevos** (en ambos `DashboardDtos.cs`):
```csharp
record CotizacionPorEstadoItem(string Estado, int Cantidad, decimal Monto)
record CotizacionPorMesItem(int Anio, int Mes, string NombreMes, int Cotizaciones, int Convertidas, decimal MontoCotizado, decimal MontoConvertido)
record TopClienteCotizacionItem(int ClienteID, string Cliente, int Cotizaciones, decimal MontoTotal, decimal MontoConvertido)
record ResumenCotizacionesPeriodo(int Total, decimal MontoTotal, decimal MontoConvertido, decimal TasaConversionPct, double DiasPromedioConversion, List<CotizacionPorEstadoItem> PorEstado, List<CotizacionPorMesItem> PorMes, List<TopClienteCotizacionItem> TopClientes)
```

**Contenido del tab:**
- 5 KPI cards: Total, Monto cotizado, Monto convertido (verde), Tasa conversion % (morado), Dias promedio conversion
- Grafico de barras: Cotizadas vs Convertidas por mes (`_seriesCotMes` / `_labelsCotMes`)
- Grafico donut: Estado del pipeline (por `PorEstado`)
- MudTable: Top 5 clientes con columnas Cliente / Cotizaciones / Monto total / Convertido / % Conv.
- Date pickers `_cotDesde` / `_cotHasta` + boton Filtrar (`OnRangoCotCambiadoAsync`)

**Indices de tab en `OnTabChangedAsync`:**
General=0, Facturacion=1, Produccion=2, CRM=3, Inventario=4, Financiero=5, Sedes=6, Cotizaciones=7 (nuevo), Reportes=8.

### 59.3 � Bugs corregidos en code review (misma sesion)

1. **DashboardService.cs ~linea 227** � `QuerySingleAsync<(decimal, decimal)>` violaba �20.30 (Dapper+ValueTuple).
   Fix: `private record MovResumen(decimal TotalEntradas, decimal TotalSalidas)` dentro de la clase;
   usar `QuerySingleAsync<MovResumen>` como tipo.

2. **ObtenerResumenCotizacionesPeriodoAsync** � 3 queries escalares redundantes (`total`, `montoTotal`,
   `montoConvertido`) hacian round-trip extra cuando los valores ya estaban en `porEstado`.
   Fix: derivar los 3 valores de `porEstado.Sum()` en C# despues de cargar la lista.

3. **DashboardController `movimientos-inventario`** � parametros `DateTime desde, hasta` no-nullable
   causaban `DateTime.MinValue` si se llamaba sin query params.
   Fix: `DateTime? desde, DateTime? hasta` con defaults igual que el endpoint `cotizaciones`.

4. **Labels de meses** � `DATENAME(month, ...)` devuelve nombres en ingles si SQL Server tiene collation
   en ingles. Fix: calcular abreviaturas en C# con `new DateTime(m.Anio, m.Mes, 1).ToString("MMM", CultureInfo("es-CO"))`.

5. **Propiedades computadas en Razor** � `_seriesCotMes`, `_labelsMovInvDiario` etc. eran propiedades `=>`
   que creaban listas nuevas en cada render de Blazor. Fix: convertir a campos planos; poblarlos
   una vez en `CargarTabCotizacionesAsync` / `CargarMovimientosInvAsync`.

## 60. Dashboard BI � correcciones post-deploy (noviembre 2026)

### 60.1 � Fix Cotizaciones SQL: columna Total no existe en Crm.Cotizaciones

`Crm.Cotizaciones` no tiene columna `Total`. Los 3 queries de `ObtenerResumenCotizacionesPeriodoAsync`
usaban `c.Total` y fallaban con 500 (error interno). Fix: cada query usa un CTE `CotTot` que calcula
`ISNULL(SUM(l.Cantidad * l.PrecioUnitario), 0)` haciendo LEFT JOIN con `Crm.CotizacionLineas`.

Esquema real `Crm.Cotizaciones`: CotizacionID, ClienteID, OportunidadID, Fecha, ValidoHasta,
Estado, Notas, FacturaID, FechaCreacion, UsuarioID, CentroCostoID � SIN columna Total.
Esquema real `Crm.CotizacionLineas`: LineaID, CotizacionID, ArticuloID, Cantidad, PrecioUnitario.

### 60.2 � Tab Reportes eliminado del Dashboard

El `<MudTabPanel Text="Reportes">` fue eliminado completamente de Dashboard.razor.
El Dashboard ahora termina en Cotizaciones (indice 7). La ruta `/reportes` sigue existiendo como pagina independiente.

### 60.3 � Pickers de Inventario: layout fijo + Actualizar como unico trigger

Los `MudDatePicker` de Inventario estaban estir�ndose en el contenedor flex.
Fix: cada picker envuelto en `<div style="width:165px;flex-shrink:0">`.
El `DateChanged` solo asigna el valor (`d => _invDesde = d ?? _invDesde`); el reload solo ocurre al
hacer clic en el boton "Actualizar". NO usar @bind-Date en MudDatePicker en esta version de MudBlazor
-- genera error CS1503 (EventCallback<DateTime> incompatible).

### 60.4 � KPI "Stock al Cierre del Per�odo" filtrable por fecha

`sqlValor` en `ObtenerMovimientosInventarioPeriodoAsync` ya no lee `Inventario.vw_StockConsolidado`
(snapshot invariante). Ahora calcula:
```sql
SELECT ISNULL(SUM(km.Cantidad * km.CostoUnitario), 0)
FROM Kardex.KardexMovimientos km
WHERE km.Fecha <= @Hasta
```
Esto da el valor acumulado neto del stock al cierre del periodo seleccionado.
KPI renombrado de "Valor Total de Stock" a "Stock al Cierre del Per�odo".
No requiere cambio de esquema -- solo logica C#/SQL.
## �61 � Plan de mejoras noviembre 2026 (7 gaps)

### 61.1 � Resumen asistencia mensual consolidado (Gap #1)

Nuevo endpoint GET api/rrhh/asistencia/resumen-mensual?a�o=&mes=&empleadoId= y DTO ResumenMensualAsistenciaItem
(EmpleadoID, NombreCompleto, DiasTrabajados, TotalHorasEfectivas, MinutosTardanzaTotal, DiasConTardanza).
Asistencia.razor reorganizado con dos tabs: "Registros" y "Resumen Mensual".
El resumen incluye fila de totales al pie de la tabla.
Mismo guard de seguridad que el listado: empleados no-Admin solo ven sus propios datos.

### 61.2 � Export Excel asistencia (Gap #2)

ExportService.cs ampliado con dos metodos:
- GenerarExcelAsistencia � 9 columnas, celdas con tardanza >0 en amber #D97706.
- GenerarExcelResumenAsistencia � 5 columnas, nombre de hoja en espa�ol via es-CO CultureInfo.

Nuevos endpoints en AsistenciaController.cs:
- GET api/rrhh/asistencia/exportar � registros con filtros de empleado y rango de fechas.
- GET api/rrhh/asistencia/resumen-mensual/exportar � resumen del mes.

ExportButton.razor integrado en ambos tabs de Asistencia.razor.

### 61.3 � Filtro SoloVerAsignados en CRM (Gap #3)

Nueva columna Seguridad.Usuarios.SoloVerAsignados bit NOT NULL DEFAULT 0.
Migration: 
exosql_compat2016.sql (idempotente con IF NOT EXISTS sys.columns).
Claim SoloVerAsignados=true emitido en JWT solo cuando es verdadero (tokens compactos).
CrmController.cs agrega helper ForzarResponsable() que fuerza esponsableId = UsuarioActualId
en los 5 endpoints de listado (Clientes, ClientesPaginados, Leads, Oportunidades, Pipeline).
Toggle visible en UsuarioDialog.razor solo en modo edicion, con tooltip explicativo.

### 61.4 � Separadores de seccion en menu lateral (Gap #4)

NavMenu.razor agrega headers de seccion (Operaciones / Comercial / Personas / Configuracion)
como <div class="nexo-nav-section-header">. Implementado via GruposConSecciones (IEnumerable
de tuples Key+SectionHeader) que preserva el orden de preferencia del usuario e inyecta el header
solo cuando cambia la seccion. CSS en NavMenu.razor.css.

### 61.5 � Generar Factura desde Despacho (Gap #5)

Despachos.razor carga combos activos (pi/marketing/combos) en OnInitializedAsync.
Nuevo boton "Facturar" en despachos ENTREGADO (lista y cards).
GenerarFacturaDesdeDespachoAsync(DespachoItem d) abre FacturaDialog pre-relleno con
ClienteIdPre, ClienteNombrePre, CentroCostoIdPre y CombosActivos del despacho.
Requiere @using NexoWeb.Components.Pages.Facturacion en Despachos.razor.

### 61.6 � Buscador global ampliado (Gap #6)

BusquedaService.cs agrega indexacion de Calendario.Eventos (titulo LIKE @patron)
para roles Admin+Jefes+Empleados. Resultado enlaza a /planificacion/calendario.
Privado record EventoCalendarioBusqueda(int EventoID, string Titulo, string TipoEvento, DateOnly Fecha).

### 61.7 � Campana de notificaciones ampliada (Gap #7)

NotificacionesService.cs agrega dos nuevas categorias:
- **F � Contratos RRHH por vencer** (<=30 dias): Rrhh.Contratos JOIN Rrhh.Empleados, rol Admin+Jefes.
  Enlaza a /rrhh/empleados.
- **G � Despachos sin confirmar entrega** (>3 dias en DESPACHADO): Logistica.Despachos, rol Admin+Empleados.
  Enlaza a /logistica/despachos.
Siguen el mismo patron de agregacion por categoria (un item con conteo + hasta 3 nombres, no fila por fila).

