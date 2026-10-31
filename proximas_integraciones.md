# Próximas Integraciones NEXO ERP

## 1. Sistema Restaurante

**Estado:** Toggle visual listo en Settings > Tipo de Negocio (deshabilitado).

**Arquitectura propuesta:**
- Toggle activa módulo **Mesas** en NEXO: plano visual de mesas, estado (libre/ocupada/cuenta pendiente)
- Comanda desde NEXO va directo a Visions POS o appTomaPedidos vía tablas `NEXO_*` ya existentes
- Cierre de mesa → genera factura automática en NEXO (mismo patrón que `ConvertirCotizacionAFactura`)
- Dashboard BI restaurante: ticket promedio, mesa más rentable, hora pico

**Sistemas relacionados:**
- `C:\Users\ASROCK\Desktop\TomaPedidos\appVision` — ASP.NET Web Forms 4.8, SQL remoto TOMAPEDIDOS
- `C:\Users\ASROCK\Desktop\appTomapedidos2` — ASP.NET Web Forms 4.8 + SQL Server
- Visions POS (`C:\VISIONS_DEV`) — ya recibe comandas vía `NEXO_*`

**Trabajo pendiente:**
- [ ] Tabla `Restaurante.Mesas` en NEXO
- [ ] Endpoint `api/restaurante/mesas`
- [ ] Componente `PlanoDeMesas.razor`
- [ ] Sync comandas → Visions via agente
- [ ] Activar toggle (conectar a `ConfiguracionEmpresa`)

---

## 2. Sistema Parqueaderos (ParkLink)

**Estado:** Toggle visual listo en Settings > Tipo de Negocio (deshabilitado).

**Arquitectura propuesta:**
- Toggle activa módulo **Parqueadero** en NEXO: panel web con entradas/salidas en tiempo real
- ParkLink MAUI sync periódico hacia NEXO vía `NEXO_PARKLINK` (columna ya prevista)
- NEXO como árbitro de tarifas y empresas (ParkLinkAdmin ya gestiona empresas/CCs/usuarios)
- Facturación mensual a empresas desde NEXO directamente

**Sistemas relacionados:**
- `C:\Users\ASROCK\Desktop\ParkLink` — .NET 10 MAUI, SQLite local, BT ESC/POS, Android/iOS
- `C:\Users\ASROCK\Desktop\ParkLinkAdmin` — WPF .NET 10, BD central `parklink`

**Trabajo pendiente:**
- [ ] Definir tabla `NEXO_PARKLINK` en visionsdbl1 (o BD parklink) para sync
- [ ] Endpoint `api/parqueadero/movimientos`
- [ ] Componente `PanelParqueadero.razor` con entradas/salidas en tiempo real
- [ ] ParkLink MAUI: job de sync periódico hacia NEXO API
- [ ] Facturación mensual: generar factura NEXO desde resumen del mes
- [ ] Activar toggle

---

## 3. Sistema de Seguimiento (PideYA)

**Estado:** Toggle visual listo en Settings > Tipo de Negocio (deshabilitado).

**Arquitectura — dos opciones:**

### Opción A — PideYA embebido en NEXO (recomendada corto plazo)
- Toggle activa panel "Seguimiento de Pedidos" en NEXO
- Pedidos de PideYA sincronizan a tabla `Crm.Pedidos` en NEXO vía webhook
- NEXO muestra estado en tiempo real: Recibido → En preparación → Despachado → Entregado
- Cliente recibe notificación WhatsApp en cada cambio de estado (canal ya existe en NEXO)

### Opción B — NEXO como backend de PideYA (largo plazo)
- PideYA consume `api/catalogo` y `api/facturacion` de NEXO directamente
- Pedido confirmado en PideYA = cotización/factura automática en NEXO
- Elimina duplicidad de datos entre sistemas

**Sistemas relacionados:**
- `C:\Users\ASROCK\Desktop\Proyecto_PideYa\AppPideYa` — Blazor WASM .NET 8
- `C:\Users\ASROCK\Desktop\Proyecto_PideYa\ApiPideYa\Api_PIDEYA` — ASP.NET Core (Axis_API.csproj)
- Desplegado en `apideya.colombiasis.com`

**Trabajo pendiente:**
- [ ] Definir tabla `Crm.Pedidos` + estados en NEXO
- [ ] Webhook receptor en NEXO API (`POST api/pedidos/webhook-pideya`)
- [ ] Componente `SeguimientoPedidos.razor`
- [ ] Notificaciones WhatsApp por cambio de estado
- [ ] Activar toggle

---

## Denominador común

Todos usan el mismo patrón ya establecido en NEXO:
- Tablas `NEXO_*` para sync entre sistemas externos
- Agente (`NexoSyncAgent`) para sincronización periódica
- Facturas/Cotizaciones como documentos base de facturación
- Toggle en Settings > Tipo de Negocio activa rutas en NavMenu + endpoints en API
