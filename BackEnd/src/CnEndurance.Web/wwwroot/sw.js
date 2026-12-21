// CN Endurance — service worker (PLANO §7).
// - Assets versionados (?v=…, /lib/, /fonts/): cache-first.
// - "Hoje" e "Calendário": network-first com cópia em cache (treinos da semana sem sinal). Os pedidos de dados
//   dessas páginas (eventos do FullCalendar, detalhe do treino via htmx) também, num cache à parte.
// - Demais navegações: rede; sem conexão → página /offline.
// - Resposta servida do cache por falta de rede vai marcada: cabeçalho X-CN-Do-Cache e, no HTML, o atributo
//   data-cn-do-cache no <html>. É o que liga o aviso de offline (js/pwa.js) mesmo quando navigator.onLine
//   diz "conectado" (Wi-Fi sem internet, sinal que cai no meio do pedido).
// - Web Push: evento "push" mostra a notificação; "notificationclick" abre/foca a URL.
// Troque VERSION quando mudar a lista de PRECACHE ou a lógica deste arquivo.
const VERSION = 'cn-v3';
const ASSETS_CACHE = `${VERSION}-assets`;
const PAGES_CACHE = 'cn-pages'; // páginas do usuário logado — limpo no logout
const DATA_CACHE = 'cn-dados';   // dados (JSON/htmx) dessas páginas — limpo junto
const USER_CACHES = [PAGES_CACHE, DATA_CACHE];
const PRECACHE = [
  '/offline',
  '/css/site.css',
  '/css/fonts.css',
  '/css/pwa.css',
  '/js/site.js',
  '/js/pwa.js',
  '/lib/bootstrap/dist/css/bootstrap.min.css',
  '/lib/bootstrap/dist/js/bootstrap.bundle.min.js',
  '/lib/bootstrap-icons/bootstrap-icons.min.css',
  '/lib/bootstrap-icons/fonts/bootstrap-icons.woff2',
  '/lib/htmx/htmx.min.js',
  '/icons/icon-192.png',
  '/img/monogram-dark.png',
];
const OFFLINE_PAGES = ['/hoje', '/calendario'];
const ASSET = /\.(css|js|woff2?|png|jpg|jpeg|svg|ico|webp)$/i;

self.addEventListener('install', (e) => {
  e.waitUntil(
    caches.open(ASSETS_CACHE)
      // addAll falha inteiro se 1 item falhar; adiciona um a um para não travar a instalação.
      .then((c) => Promise.all(PRECACHE.map((u) => c.add(u).catch(() => {}))))
      .then(() => self.skipWaiting())
  );
});

self.addEventListener('activate', (e) => {
  e.waitUntil(
    caches.keys()
      .then((keys) => Promise.all(keys.filter((k) => k !== ASSETS_CACHE && !USER_CACHES.includes(k)).map((k) => caches.delete(k))))
      .then(() => self.clients.claim())
  );
});

function isOfflinePage(pathname) {
  return OFFLINE_PAGES.some((p) => pathname === p || pathname.startsWith(p + '/'));
}

async function cacheFirst(req) {
  const hit = await caches.match(req);
  if (hit) return hit;
  try {
    const res = await fetch(req);
    if (res.ok) { const copy = res.clone(); caches.open(ASSETS_CACHE).then((c) => c.put(req, copy)); }
    return res;
  } catch (err) {
    // Sem rede: aceita outra versão do mesmo arquivo (ex.: site.css?v=antigo).
    const qualquer = await caches.match(req, { ignoreSearch: true });
    if (qualquer) return qualquer;
    throw err;
  }
}

function limparDadosDoUsuario() {
  return Promise.all(USER_CACHES.map((c) => caches.delete(c)));
}

// Marca a resposta tirada do cache (ver o cabeçalho do arquivo). HTML de página ganha o atributo no <html>;
// parcial htmx e JSON ficam só com o cabeçalho.
async function doCache(res) {
  if (!res) return res;
  const headers = new Headers(res.headers);
  headers.set('X-CN-Do-Cache', '1');
  const init = { status: res.status, statusText: res.statusText, headers };
  if ((headers.get('Content-Type') || '').includes('text/html')) {
    headers.delete('Content-Length');
    return new Response((await res.text()).replace(/<html\b/i, '<html data-cn-do-cache'), init);
  }
  return new Response(res.body, init);
}

// pagina = navegação: sem cópia exata, aceita a mesma página com outra query (?data=…) e, por fim, /offline.
// Dados: só a resposta do mesmo endereço (o período do calendário está na query).
async function networkFirst(req, pagina) {
  const cache = await caches.open(pagina ? PAGES_CACHE : DATA_CACHE);
  try {
    const res = await fetch(req);
    const url = new URL(res.url || req.url);
    if (res.ok && !res.redirected && isOfflinePage(url.pathname)) {
      await cache.put(req, res.clone());
    } else if (res.redirected && url.pathname.toLowerCase().startsWith('/account/login')) {
      await limparDadosDoUsuario(); // sessão expirou: não manter dados do usuário
    }
    return res;
  } catch (err) {
    const salvo = (await cache.match(req, { ignoreSearch: pagina })) || (pagina && (await caches.match('/offline')));
    if (salvo) return doCache(salvo);
    throw err;
  }
}

self.addEventListener('fetch', (e) => {
  const req = e.request;
  const url = new URL(req.url);
  if (url.origin !== self.location.origin) return;

  if (req.method === 'POST' && url.pathname.toLowerCase().startsWith('/account/logout')) {
    e.waitUntil(limparDadosDoUsuario());
    return;
  }
  if (req.method !== 'GET') return;

  if (ASSET.test(url.pathname)) {
    e.respondWith(cacheFirst(req));
    return;
  }

  if (req.mode === 'navigate') {
    if (isOfflinePage(url.pathname)) {
      e.respondWith(networkFirst(req, true));
    } else {
      e.respondWith(fetch(req).catch(async () => doCache(await caches.match('/offline'))));
    }
    return;
  }

  // Pedidos de dados feitos de dentro de Hoje/Calendário (FullCalendar, htmx).
  if (isOfflinePage(url.pathname)) e.respondWith(networkFirst(req, false));
});

// ---------- Web Push ----------
self.addEventListener('push', (e) => {
  let data = {};
  try { data = e.data ? e.data.json() : {}; } catch { data = { body: e.data && e.data.text() }; }
  const title = data.title || 'CN Endurance';
  e.waitUntil(self.registration.showNotification(title, {
    body: data.body || '',
    icon: '/icons/icon-192.png',
    badge: '/icons/icon-192.png',
    tag: data.tag,
    data: { url: data.url || '/notificacoes' },
  }));
});

self.addEventListener('notificationclick', (e) => {
  e.notification.close();
  const destino = new URL((e.notification.data && e.notification.data.url) || '/notificacoes', self.location.origin);
  if (destino.origin !== self.location.origin) return;
  e.waitUntil((async () => {
    const janelas = await self.clients.matchAll({ type: 'window', includeUncontrolled: true });
    for (const c of janelas) {
      if (new URL(c.url).origin === self.location.origin && 'focus' in c) {
        await c.focus();
        if ('navigate' in c) return c.navigate(destino.href);
        return;
      }
    }
    return self.clients.openWindow(destino.href);
  })());
});
