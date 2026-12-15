// Service worker mínimo (Fase 0): cache-first para assets estáticos + página offline.
// A Fase 5 (Notifications/offline) amplia: network-first para Hoje/Calendário e Web Push.
const VERSION = 'cn-v1';
const PRECACHE = [
  '/offline',
  '/css/site.css',
  '/css/fonts.css',
  '/js/site.js',
  '/lib/bootstrap/dist/css/bootstrap.min.css',
  '/lib/bootstrap/dist/js/bootstrap.bundle.min.js',
  '/lib/bootstrap-icons/bootstrap-icons.min.css',
  '/lib/htmx/htmx.min.js',
  '/icons/icon-192.png',
  '/img/monogram-dark.png',
];
const ASSET = /\.(css|js|woff2?|png|jpg|jpeg|svg|ico|webp)$/i;

self.addEventListener('install', (e) => {
  e.waitUntil(caches.open(VERSION).then((c) => c.addAll(PRECACHE)).then(() => self.skipWaiting()));
});

self.addEventListener('activate', (e) => {
  e.waitUntil(
    caches.keys()
      .then((keys) => Promise.all(keys.filter((k) => k !== VERSION).map((k) => caches.delete(k))))
      .then(() => self.clients.claim())
  );
});

self.addEventListener('fetch', (e) => {
  const req = e.request;
  if (req.method !== 'GET') return;
  const url = new URL(req.url);
  if (url.origin !== self.location.origin) return;

  if (ASSET.test(url.pathname)) {
    e.respondWith(
      caches.match(req).then((hit) => hit || fetch(req).then((res) => {
        if (res.ok) { const copy = res.clone(); caches.open(VERSION).then((c) => c.put(req, copy)); }
        return res;
      }))
    );
    return;
  }

  if (req.mode === 'navigate') {
    e.respondWith(fetch(req).catch(() => caches.match('/offline')));
  }
});
