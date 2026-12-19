# Módulos, Submódulos y Workspaces — NEXO ERP

Última actualización: 2026-11-07

## Estructura

Cada fila de `Seguridad.Modulos` tiene un `Codigo` que el frontend evalúa con `Modulos.EsVisible(codigo)`.  
Los **módulos de nav** tienen enlace visible en el sidebar. Los **workspaces** son tabs o paneles dentro de otra página — no aparecen en el nav, pero pueden tener permisos propios.

---

## BI — Business Intelligence
| Código | Nav | Ruta | Notas |
|--------|-----|------|-------|
| `BI` | ✅ `/` | Dashboard raíz | También controla visibilidad de grupo Reportes |

---

## COMERCIAL (grupo visual)
> Grupo visual en Roles y Módulos. En BD los códigos pertenecen a OPERACIONES, CRM y FINANZAS.

| Código | Nombre UI | Nav | Ruta |
|--------|-----------|-----|------|
| `OPERACIONES` | — (grupo padre) | — | — |
| `OPERACIONES.FACTURACION` | Salidas / Entradas / Cargar XML | ✅ | `/facturacion`, `/compras/ordenes`, `/compras/cargar-xml` |
| `OPERACIONES.DESPACHOS` | Despachos | ✅ (oculto si UsaVisions) | `/logistica/despachos` |
| `CRM.CLIENTES` | Clientes | ✅ | `/crm/clientes` |
| `CRM.COTIZACIONES` | Cotizaciones | 🔲 workspace | `/crm/cotizaciones` — tab dentro de Pipeline/Cliente |
| `FINANZAS` | — (grupo padre) | — | — |
| `FINANZAS.GASTOS` | Gastos Operativos | ✅ | `/finanzas/gastos` |

---

## CRM & MARKETING (grupo visual)
| Código | Nombre UI | Nav | Ruta |
|--------|-----------|-----|------|
| `CRM` | — (grupo padre) | — | — |
| `CRM.PIPELINE` | Pipeline | ✅ | `/crm/pipeline` |
| `CRM.LEADS` | Leads (legado) | 🔲 workspace | `/crm/leads` — tab dentro de Pipeline |
| `CRM.OPORTUNIDADES` | Oportunidades (legado) | 🔲 workspace | `/crm/oportunidades` — tab dentro de Pipeline |
| `CRM.ACTIVIDADES` | Actividades | 🔲 workspace | Visible desde ficha de cliente/pipeline |
| `CRM.CAMPANAS` | Campañas | ✅ | `/crm/campanas` |
| `CRM.COMBOS` | Combos / Ofertas | ✅ (oculto si UsaVisions) | `/marketing/combos` |
| `CRM.CONOCIMIENTO` | Base de Conocimiento | ✅ | `/conocimiento` |
| `FORMULARIOS.GESTOR` | Formularios | ✅ | `/formularios` |
| `SOPORTE.TICKETS` | Tickets de Soporte | ✅ | `/soporte/tickets` |

---

## CATÁLOGO
| Código | Nombre UI | Nav | Ruta |
|--------|-----------|-----|------|
| `CATALOGO` | — (grupo padre) | — | — |
| `CATALOGO.ARTICULOS` | Artículos | ✅ | `/catalogo/articulos` |
| `CATALOGO.MAESTROS` | Catálogos Maestros | ✅ | `/catalogo/maestros` |
| `CATALOGO.PROVEEDORES` | Proveedores | ✅ | `/catalogo/proveedores` |
| `CATALOGO.BODEGAS` | Bodegas | 🔲 workspace | Tab dentro de Artículos o Catálogos Maestros |
| `CATALOGO.CENTROSCOSTO` | Centros de Costo | 🔲 workspace | Tab de configuración |
| `CATALOGO.CENTROSTRABAJO` | Centros de Trabajo | 🔲 workspace | Tab de configuración |

---

## PRODUCCIÓN
| Código | Nombre UI | Nav | Ruta |
|--------|-----------|-----|------|
| `PRODUCCION` | — (grupo padre) | — | — |
| `PRODUCCION.ORDENES` | Órdenes de Producción | ✅ | `/produccion/ordenes` |
| `PRODUCCION.RECETAS` | Recetas (BOM) | ✅ | `/produccion/recetas` |
| `PRODUCCION.CONTROL_CONSUMOS` | Control de Consumos | ✅ | `/produccion/control-consumos` |
| `PRODUCCION.MAQUINARIA` | Maquinaria | ✅ | `/produccion/maquinaria` |
| `PRODUCCION.CENTROS` | Centros | ✅ | `/catalogo/centros` |
| `PRODUCCION.SOBRANTES` | Sobrantes | 🔲 workspace | Tab dentro de Órdenes de Producción |

---

## INVENTARIO
| Código | Nombre UI | Nav | Ruta |
|--------|-----------|-----|------|
| `INVENTARIO` | — (grupo padre) | — | — |
| `INVENTARIO.STOCK` | Consulta de Stock | ✅ | `/inventario/stock` |
| `INVENTARIO.KARDEX` | Kardex de Artículos | ✅ | `/inventario/kardex` |
| `INVENTARIO.AJUSTES` | Ajuste de Inventario | ✅ | `/inventario/ajustes` |
| `INVENTARIO.BAJAS` | Registrar Baja | ✅ | `/inventario/bajas` |
| `INVENTARIO.MERMAS` | Análisis de Mermas | ✅ | `/inventario/mermas` |
| `INVENTARIO.TRASPASOS` | Traspasos | ✅ | `/inventario/traspasos` |

---

## PLANIFICACIÓN
| Código | Nombre UI | Nav | Ruta |
|--------|-----------|-----|------|
| `PLANIFICACION` | — (grupo padre) | — | — |
| `PLANIFICACION.DEMANDA` | Metas y Demanda | ✅ (junto con METAS) | `/planificacion` |
| `PLANIFICACION.METAS` | Metas y Demanda | ✅ (junto con DEMANDA) | `/planificacion` |
| `PLANIFICACION.CALENDARIO` | Calendario | ✅ | `/planificacion/calendario` |
| `PLANIFICACION.PROYECTOS` | Proyectos | ✅ | `/proyectos` |

---

## HERRAMIENTAS
| Código | Nombre UI | Nav | Ruta |
|--------|-----------|-----|------|
| `HERRAMIENTAS` | — (grupo padre) | ✅ (controla grupo) | — |
| `HERRAMIENTAS.CONTRATOS` | Contratos y Docs | ✅ | `/documentos` |
| `HERRAMIENTAS.ETIQUETAS` | Etiquetas QR + Barcode | ✅ | `/herramientas/etiquetas` |
| `HERRAMIENTAS.QR` | Generador QR | ✅ | `/herramientas/qr` |
| `HERRAMIENTAS.POWERBI` | Power BI | ✅ | `/herramientas/powerbi` |

---

## RRHH — Recursos Humanos
| Código | Nombre UI | Nav | Ruta |
|--------|-----------|-----|------|
| `RRHH` | — (grupo padre) | — | — |
| `RRHH.EMPLEADOS` | Empleados | ✅ | `/rrhh/empleados` |
| `RRHH.TIEMPO` | Gestión de Tiempo | ✅ | `/rrhh/tiempo` |
| `RRHH.COMPENSACION` | Compensación | ✅ | `/rrhh/compensacion` |
| `RRHH.ESTRUCTURA` | Estructura | ✅ | `/rrhh/estructura` |
| `RRHH.CARGOS` | Cargos y Departamentos | 🔲 workspace | Tab dentro de Estructura |
| `RRHH.HORARIOS` | Horarios | 🔲 workspace | Tab dentro de Gestión de Tiempo |
| `RRHH.ASISTENCIA` | Asistencia | 🔲 workspace | Tab dentro de Gestión de Tiempo |
| `RRHH.AUSENCIAS` | Ausencias y Vacaciones | 🔲 workspace | Tab dentro de Gestión de Tiempo |
| `RRHH.COMISIONES` | Comisiones | 🔲 workspace | Tab dentro de Compensación |
| `RRHH.ORGANIGRAMA` | Organigrama | 🔲 workspace | Tab dentro de Estructura |
| `RRHH.USUARIOS` | Usuarios del Sistema | ✅ (Administración) | `/admin/usuarios` |

---

## REPORTES (grupo visual — sin módulos propios)
> Visibilidad controlada por `BI`. No tiene códigos de submódulo en Seguridad.Modulos.  
> Subitems: Ventas, Inventario, Clientes, Comparativo de Sedes, Todos los Reportes.

---

## ADMINISTRACIÓN (grupo visual — sin módulos en BD)
> Visible solo para rol `Administracion`. No usa `EsVisible`, usa `<AuthorizeView Roles="Administracion">`.

| Ítem nav | Ruta | Código usado |
|----------|------|--------------|
| Usuarios del Sistema | `/admin/usuarios` | `RRHH.USUARIOS` |
| Roles y Módulos | `/admin/roles` | — (solo rol Admin) |
| Audit Log | `/admin/audit-log` | — (solo rol Admin) |

---

## Notas de implementación

- `EsVisible(codigo)` resuelve primero override de usuario (`PermisoModuloUsuario`), luego rol (`PermisoModuloRol`).
- Si un módulo padre es invisible (`EsGrupo=1`), el grupo entero desaparece del nav aunque los hijos tengan permisos.
- Workspaces (🔲) mantienen módulo en BD para control de acceso a nivel de página, aunque no aparezcan en sidebar.
- El nav de Herramientas no tiene checks individuales por subitem — solo el grupo `HERRAMIENTAS`.
