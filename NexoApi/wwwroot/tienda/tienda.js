/* ── Config & state ──────────────────────────────────────── */
const API = '';                       // same origin
let tiendaInfo = null;
let catalogo   = [];
let cart       = JSON.parse(localStorage.getItem('nexo_cart') || '[]');
let modalProducto = null;
let selectedTalla = null;
let selectedColor = null;
let qty = 1;

/* ── Helpers ─────────────────────────────────────────────── */
const fmt = n => '$' + Number(n).toLocaleString('es-CO');
const qs  = s => document.querySelector(s);
const qsa = s => document.querySelectorAll(s);

function saveCart() {
  localStorage.setItem('nexo_cart', JSON.stringify(cart));
  updateCartUI();
}

function toast(msg, duration = 2500) {
  const c = qs('.toast-container');
  const t = document.createElement('div');
  t.className = 'toast';
  t.textContent = msg;
  c.appendChild(t);
  setTimeout(() => t.remove(), duration);
}

/* ── Boot ────────────────────────────────────────────────── */
document.addEventListener('DOMContentLoaded', async () => {
  // Apply primary color from meta tag (set by server in index.html)
  const meta = document.querySelector('meta[name="color-primary"]');
  if (meta) document.documentElement.style.setProperty('--color-primary', meta.content);

  const activa = await loadTiendaInfo();
  if (!activa) return;
  await loadCatalogo();
  bindUI();
});

/* ── Load tienda info ────────────────────────────────────── */
function mostrarTiendaInactiva() {
  document.body.innerHTML = `
    <div style="display:flex;flex-direction:column;align-items:center;justify-content:center;
                min-height:100vh;gap:16px;font-family:Inter,sans-serif;color:#374151">
      <svg width="64" height="64" viewBox="0 0 24 24" fill="none" stroke="#9ca3af" stroke-width="1.5">
        <path stroke-linecap="round" stroke-linejoin="round"
          d="M13.5 21v-7.5a.75.75 0 01.75-.75h3a.75.75 0 01.75.75V21m-4.5 0H2.36m11.14 0H18m0 0h3.64m-1.39 0V9.349m-16.5 11.65V9.35m0 0a3.001 3.001 0 003.75-.615A2.993 2.993 0 009.75 9.75c.896 0 1.7-.393 2.25-1.016a2.993 2.993 0 002.25 1.016c.896 0 1.7-.393 2.25-1.016a3.001 3.001 0 003.75.614m-16.5 0a3.004 3.004 0 01-.621-4.72L4.318 3.44A1.5 1.5 0 015.378 3h13.243a1.5 1.5 0 011.06.44l1.19 1.189a3 3 0 01-.621 4.72m-13.5 8.65h3.75a.75.75 0 00.75-.75V13.5a.75.75 0 00-.75-.75H6.75a.75.75 0 00-.75.75v3.75c0 .415.336.75.75.75z"/>
      </svg>
      <p style="font-size:1.25rem;font-weight:600">Tienda no disponible</p>
      <p style="color:#6b7280">Esta tienda está temporalmente cerrada.</p>
    </div>`;
}

async function loadTiendaInfo() {
  try {
    const r = await fetch(`${API}/api/marketplace/publico/info`, {
      headers: { 'X-Tenant': getTenant() }
    });
    if (!r.ok) { mostrarTiendaInactiva(); return false; }
    tiendaInfo = await r.json();
    if (!tiendaInfo?.nombreTienda) { mostrarTiendaInactiva(); return false; }
    document.title = tiendaInfo.nombreTienda;
    qs('.topbar__logo').textContent = tiendaInfo.nombreTienda;
    if (tiendaInfo.bannerUrl) {
      const banner = qs('.banner__img');
      if (banner) banner.src = tiendaInfo.bannerUrl;
    }
    if (tiendaInfo.colorPrimario)
      document.documentElement.style.setProperty('--color-primary', tiendaInfo.colorPrimario);

    // WhatsApp flotante
    if (tiendaInfo.whatsApp) {
      const btn = qs('#whatsapp-btn');
      if (btn) {
        btn.href = `https://wa.me/${tiendaInfo.whatsApp}`;
        btn.style.display = 'flex';
      }
    }
    return true;
  } catch(e) { console.error('loadTiendaInfo', e); return false; }
}

/* ── Load catalog ────────────────────────────────────────── */
async function loadCatalogo(busqueda = '', grupo = '') {
  const grid = qs('#product-grid');
  grid.innerHTML = skeletons(8);
  try {
    const params = new URLSearchParams();
    if (busqueda) params.set('busqueda', busqueda);
    if (grupo)    params.set('grupo', grupo);
    const r = await fetch(`${API}/api/marketplace/publico/catalogo?${params}`, {
      headers: { 'X-Tenant': getTenant() }
    });
    catalogo = await r.json();
    renderGrid(catalogo);
  } catch(e) {
    grid.innerHTML = `<div class="empty"><div class="empty__icon">🛍️</div><p>No se pudo cargar el catálogo.</p></div>`;
  }
}

function skeletons(n) {
  return Array.from({length:n}, () =>
    `<div class="card"><div class="card__img-wrap skeleton" style="aspect-ratio:1"></div>
     <div class="card__body"><div class="skeleton" style="height:14px;margin-bottom:6px"></div>
     <div class="skeleton" style="height:14px;width:60%"></div></div></div>`
  ).join('');
}

/* ── Render product grid ─────────────────────────────────── */
function renderGrid(productos) {
  const grid = qs('#product-grid');
  if (!productos.length) {
    grid.innerHTML = `<div class="empty" style="grid-column:1/-1">
      <div class="empty__icon">🔍</div><p>No se encontraron productos.</p></div>`;
    return;
  }
  grid.innerHTML = productos.map(p => cardHTML(p)).join('');
  grid.querySelectorAll('.card').forEach((el, i) => {
    el.addEventListener('click', () => openProductModal(productos[i]));
  });
}

function cardHTML(p) {
  const agotado = p.stock <= 0 && !p.tieneVariantes
    ? `<div class="card__agotado"><span class="card__agotado-label">Agotado</span></div>` : '';
  const img = p.imagenUrl
    ? `<img src="${p.imagenUrl}" alt="${escHTML(p.nombre)}" loading="lazy">`
    : `<div style="width:100%;height:100%;display:flex;align-items:center;justify-content:center;color:#94a3b8;font-size:2rem">🛍️</div>`;
  return `
    <div class="card">
      <div class="card__img-wrap">${img}${agotado}</div>
      <div class="card__body">
        <div class="card__name">${escHTML(p.nombre)}</div>
        ${p.grupoMayor ? `<div class="card__grupo">${escHTML(p.grupoMayor)}</div>` : ''}
        <div class="card__price">${fmt(p.precio)}</div>
      </div>
    </div>`;
}

/* ── Product modal ───────────────────────────────────────── */
async function openProductModal(producto) {
  selectedTalla = null; selectedColor = null; qty = 1;
  const backdrop = qs('#modal-backdrop');
  const content  = qs('#modal-content');
  content.innerHTML = `<div class="skeleton" style="height:300px"></div>`;
  backdrop.classList.add('open');

  try {
    const r = await fetch(`${API}/api/marketplace/publico/productos/${producto.id}`, {
      headers: { 'X-Tenant': getTenant() }
    });
    const data = await r.json();
    modalProducto = data.producto;
    renderModal(data.producto, data.variantes || []);
  } catch(e) {
    content.innerHTML = `<p style="padding:32px;color:#ef4444">Error al cargar el producto.</p>`;
  }
}

function renderModal(p, variantes) {
  const content = qs('#modal-content');
  const tallas  = [...new Set(variantes.map(v => v.talla).filter(Boolean))];
  const colores  = [...new Set(variantes.map(v => v.color).filter(Boolean))];

  const imgHTML  = p.imagenUrl
    ? `<img src="${p.imagenUrl}" alt="${escHTML(p.nombre)}">`
    : `<div style="display:flex;align-items:center;justify-content:center;height:100%;font-size:4rem;color:#94a3b8">🛍️</div>`;

  const tallasHTML = tallas.length ? `
    <div class="variant-group">
      <span class="variant-label">Talla</span>
      <div class="variant-chips" id="chips-talla">
        ${tallas.map(t => `<button class="variant-chip" data-talla="${escHTML(t)}">${escHTML(t)}</button>`).join('')}
      </div>
    </div>` : '';

  const coloresHTML = colores.length ? `
    <div class="variant-group">
      <span class="variant-label">Color</span>
      <div class="variant-chips" id="chips-color">
        ${colores.map(c => `<button class="variant-chip" data-color="${escHTML(c)}">${escHTML(c)}</button>`).join('')}
      </div>
    </div>` : '';

  const agotadoBadge = p.stock <= 0 && !variantes.length
    ? `<span style="background:#ef4444;color:#fff;padding:4px 12px;border-radius:999px;font-size:.8rem;font-weight:700">Agotado</span>` : '';

  content.innerHTML = `
    <div class="modal__img-col">${imgHTML}</div>
    <div class="modal__content">
      <button class="modal__close" id="btn-modal-close">✕</button>
      <div class="modal__name">${escHTML(p.nombre)}</div>
      ${p.descripcion ? `<div class="modal__desc">${escHTML(p.descripcion)}</div>` : ''}
      <div class="modal__price">${fmt(p.precio)}</div>
      ${agotadoBadge}
      ${tallasHTML}
      ${coloresHTML}
      <div class="qty-row">
        <div class="qty-ctrl">
          <button id="qty-minus">−</button>
          <span id="qty-val">1</span>
          <button id="qty-plus">+</button>
        </div>
        <button class="btn-add" id="btn-add-cart">Agregar al carrito</button>
      </div>
    </div>`;

  // Events
  qs('#btn-modal-close').onclick = closeModal;
  qs('#qty-minus').onclick = () => { if(qty>1){qty--;qs('#qty-val').textContent=qty;} };
  qs('#qty-plus').onclick = () => { qty++; qs('#qty-val').textContent=qty; };
  qs('#btn-add-cart').onclick = () => addToCart(p, variantes);

  // Variant chip events
  content.querySelectorAll('[data-talla]').forEach(btn => {
    btn.onclick = () => { selectedTalla = btn.dataset.talla; updateChips('[data-talla]', selectedTalla, 'data-talla'); updateAddBtn(p, variantes); };
  });
  content.querySelectorAll('[data-color]').forEach(btn => {
    btn.onclick = () => { selectedColor = btn.dataset.color; updateChips('[data-color]', selectedColor, 'data-color'); updateAddBtn(p, variantes); };
  });

  updateAddBtn(p, variantes);
}

function updateChips(selector, value, attr) {
  qs('#modal-content').querySelectorAll(selector).forEach(b => {
    b.classList.toggle('selected', b.dataset[attr.replace('data-','')] === value);
  });
}

function updateAddBtn(p, variantes) {
  const btn = qs('#btn-add-cart');
  if (!btn) return;
  if (!variantes.length) { btn.disabled = p.stock <= 0; return; }
  const tallas = [...new Set(variantes.map(v => v.talla).filter(Boolean))];
  const colores = [...new Set(variantes.map(v => v.color).filter(Boolean))];
  const needTalla = tallas.length > 0 && !selectedTalla;
  const needColor = colores.length > 0 && !selectedColor;
  if (needTalla || needColor) { btn.disabled = true; return; }
  const variante = variantes.find(v =>
    (!selectedTalla || v.talla === selectedTalla) &&
    (!selectedColor || v.color === selectedColor));
  btn.disabled = !variante || variante.stock <= 0;
  if (variante && variante.stock <= 0) btn.textContent = 'Agotado';
  else btn.textContent = 'Agregar al carrito';
}

function closeModal() {
  qs('#modal-backdrop').classList.remove('open');
  modalProducto = null;
}

/* ── Cart ────────────────────────────────────────────────── */
function addToCart(p, variantes) {
  const tallas = [...new Set(variantes.map(v => v.talla).filter(Boolean))];
  const colores = [...new Set(variantes.map(v => v.color).filter(Boolean))];
  if ((tallas.length && !selectedTalla) || (colores.length && !selectedColor)) {
    toast('Selecciona talla y color antes de agregar.');
    return;
  }

  let varianteId = null;
  let varianteName = '';
  if (variantes.length) {
    const v = variantes.find(x =>
      (!selectedTalla || x.talla === selectedTalla) &&
      (!selectedColor || x.color === selectedColor));
    if (!v || v.stock <= 0) { toast('Esta variante está agotada.'); return; }
    varianteId = v.articuloID;
    varianteName = [selectedTalla, selectedColor].filter(Boolean).join(' / ');
  }

  const key = `${p.id}_${varianteId ?? 'base'}`;
  const existing = cart.find(c => c.key === key);
  if (existing) { existing.cantidad += qty; }
  else {
    cart.push({
      key, articuloID: varianteId ?? p.id,
      nombre: p.nombre, variante: varianteName,
      imagenUrl: p.imagenUrl, precio: p.precio, cantidad: qty
    });
  }
  saveCart();
  toast(`${p.nombre} agregado al carrito.`);
  closeModal();
}

function removeFromCart(key) {
  cart = cart.filter(c => c.key !== key);
  saveCart();
}

function updateCartUI() {
  const total = cart.reduce((s, c) => s + c.precio * c.cantidad, 0);
  const count = cart.reduce((s, c) => s + c.cantidad, 0);
  qs('.cart-badge').textContent = count;
  qs('.cart-badge').style.display = count ? 'inline-flex' : 'none';
  qs('.drawer-total span:last-child').textContent = fmt(total);
  qs('.drawer-items').innerHTML = cart.length ? cart.map(c => `
    <div class="drawer-item">
      ${c.imagenUrl ? `<img class="drawer-item__img" src="${c.imagenUrl}" alt="">` : `<div class="drawer-item__img" style="display:flex;align-items:center;justify-content:center;font-size:1.4rem">🛍️</div>`}
      <div class="drawer-item__info">
        <div class="drawer-item__name">${escHTML(c.nombre)}</div>
        ${c.variante ? `<div class="drawer-item__sub">${escHTML(c.variante)}</div>` : ''}
        <div class="drawer-item__sub">${c.cantidad} × ${fmt(c.precio)}</div>
      </div>
      <div class="drawer-item__price">${fmt(c.precio * c.cantidad)}</div>
      <button class="drawer-item__remove" onclick="removeFromCart('${c.key}')">✕</button>
    </div>`).join('')
    : `<div class="empty" style="padding:32px"><p>Tu carrito está vacío.</p></div>`;
}

/* ── Cupón ───────────────────────────────────────────────── */
let cuponAplicado = null; // { codigo, descuento, descripcion }

async function validarCupon() {
  const input = qs('#cupon-input');
  const codigo = input?.value?.trim();
  if (!codigo) return;

  const subtotal = cart.reduce((s, c) => s + c.precio * c.cantidad, 0);
  const r = await fetch(`${API}/api/marketplace/publico/cupones/validar`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', 'X-Tenant': getTenant() },
    body: JSON.stringify({ codigo, subtotal })
  });
  const data = await r.json();

  const msg = qs('#cupon-msg');
  if (data.valido) {
    cuponAplicado = { codigo, descuento: data.descuento, descripcion: data.descripcion };
    if (msg) { msg.style.color = '#16a34a'; msg.textContent = `✓ ${data.descripcion || 'Cupón aplicado'} — -$${Number(data.descuento).toLocaleString('es-CO')}`; }
    updateTotalesCheckout();
    toast('Cupón aplicado.');
  } else {
    cuponAplicado = null;
    if (msg) { msg.style.color = '#ef4444'; msg.textContent = data.error || 'Cupón inválido.'; }
    updateTotalesCheckout();
  }
}

function updateTotalesCheckout() {
  const subtotal = cart.reduce((s, c) => s + c.precio * c.cantidad, 0);
  const descuento = cuponAplicado?.descuento ?? 0;
  const total = subtotal - descuento;

  const elSub = qs('#checkout-subtotal');
  const elDesc = qs('#checkout-descuento-row');
  const elTotal = qs('#checkout-total');

  if (elSub) elSub.textContent = fmt(subtotal);
  if (elDesc) elDesc.style.display = descuento > 0 ? 'flex' : 'none';
  if (qs('#checkout-descuento')) qs('#checkout-descuento').textContent = `-${fmt(descuento)}`;
  if (elTotal) elTotal.textContent = fmt(total);
}

/* ── Checkout ────────────────────────────────────────────── */
async function submitCheckout(e) {
  e.preventDefault();
  if (!cart.length) { toast('El carrito está vacío.'); return; }
  const form = e.target;
  const btn  = form.querySelector('.btn-pagar');
  btn.disabled = true; btn.textContent = 'Procesando...';

  const payload = {
    clienteNombre:    form.nombre.value.trim(),
    clienteEmail:     form.email.value.trim(),
    clienteNIT:       form.nit.value.trim() || null,
    clienteTelefono:  form.telefono.value.trim() || null,
    tipoEntrega:      form.entrega.value,
    direccionEntrega: form.direccion.value.trim() || null,
    notas:            form.notas.value.trim() || null,
    codigoCupon:      cuponAplicado?.codigo || null,
    lineas: cart.map(c => ({ articuloID: c.articuloID, cantidad: c.cantidad }))
  };

  try {
    const r = await fetch(`${API}/api/marketplace/publico/checkout`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', 'X-Tenant': getTenant() },
      body: JSON.stringify(payload)
    });
    if (!r.ok) { const err = await r.json(); toast(err.message || 'Error al crear el pedido.'); btn.disabled=false; btn.textContent='Pagar con Wompi'; return; }
    const data = await r.json();
    // Redirect to Wompi checkout
    cart = []; saveCart();
    qs('#checkout-modal').classList.remove('open');
    launchWompi(data);
  } catch(err) {
    toast('Error de red. Intenta de nuevo.'); btn.disabled=false; btn.textContent='Pagar con Wompi';
  }
}

function launchWompi(data) {
  // Wompi checkout widget
  const script = document.createElement('script');
  script.src = 'https://checkout.wompi.co/widget.js';
  script.setAttribute('data-render', 'button');
  script.setAttribute('data-public-key', tiendaInfo?.wompiPublicKey || '');
  script.setAttribute('data-currency', 'COP');
  script.setAttribute('data-amount-in-cents', String(Math.round(data.totalCentavos)));
  script.setAttribute('data-reference', data.wompiReferencia);
  script.setAttribute('data-redirect-url', window.location.href + '?pedido=' + data.pedidoID);
  document.getElementById('wompi-container').innerHTML = '';
  document.getElementById('wompi-container').appendChild(script);
  qs('#wompi-modal').classList.add('open');
}

/* ── UI bindings ─────────────────────────────────────────── */
function bindUI() {
  // Search
  qs('#search-input')?.addEventListener('keydown', e => {
    if (e.key === 'Enter') loadCatalogo(e.target.value);
  });
  qs('#search-btn')?.addEventListener('click', () => loadCatalogo(qs('#search-input').value));

  // Cupón
  qs('#btn-aplicar-cupon')?.addEventListener('click', validarCupon);
  qs('#cupon-input')?.addEventListener('keydown', e => { if (e.key === 'Enter') { e.preventDefault(); validarCupon(); } });

  // Cart
  qs('#btn-open-cart').addEventListener('click', () => {
    qs('.cart-drawer').classList.add('open');
    qs('.cart-drawer__overlay').classList.add('open');
  });
  qs('#btn-close-cart').addEventListener('click', closeCart);
  qs('.cart-drawer__overlay')?.addEventListener('click', closeCart);
  qs('#btn-to-checkout').addEventListener('click', () => {
    if (!cart.length) { toast('Agrega productos primero.'); return; }
    closeCart();
    cuponAplicado = null;
    const msg = qs('#cupon-msg'); if (msg) msg.textContent = '';
    const inp = qs('#cupon-input'); if (inp) inp.value = '';
    updateTotalesCheckout();
    qs('#checkout-modal').classList.add('open');
  });

  // Checkout form
  qs('#checkout-form')?.addEventListener('submit', submitCheckout);
  qs('#btn-close-checkout')?.addEventListener('click', () => qs('#checkout-modal').classList.remove('open'));

  // Wompi modal close
  qs('#btn-close-wompi')?.addEventListener('click', () => qs('#wompi-modal').classList.remove('open'));

  // Modal backdrop click
  qs('#modal-backdrop')?.addEventListener('click', e => { if(e.target === qs('#modal-backdrop')) closeModal(); });

  // Category filters
  qsa('.filter-chip').forEach(chip => {
    chip.addEventListener('click', () => {
      qsa('.filter-chip').forEach(c => c.classList.remove('active'));
      chip.classList.add('active');
      loadCatalogo('', chip.dataset.grupo || '');
    });
  });

  // Check pedido state from URL (after Wompi redirect)
  const params = new URLSearchParams(window.location.search);
  if (params.get('pedido')) toast('¡Pago recibido! Tu pedido está en proceso. Te notificaremos por email.');

  updateCartUI();
}

function closeCart() {
  qs('.cart-drawer').classList.remove('open');
  qs('.cart-drawer__overlay').classList.remove('open');
}

/* ── Tenant helper ───────────────────────────────────────── */
function getTenant() {
  // subdomain: nexo.mitienda.co → "mitienda"
  const host = window.location.hostname;
  const parts = host.split('.');
  if (parts.length >= 3) return parts[0];
  return 'default';
}

/* ── Sanitize ────────────────────────────────────────────── */
function escHTML(str) {
  if (!str) return '';
  return String(str).replace(/&/g,'&amp;').replace(/</g,'&lt;').replace(/>/g,'&gt;').replace(/"/g,'&quot;');
}
