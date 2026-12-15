// CN Endurance — JS mínimo do layout.

// Tema: "sistema" segue prefers-color-scheme; padrão do app é escuro (§11.3).
(function () {
  const root = document.documentElement;
  const pref = root.dataset.cnTheme; // Sistema | Claro | Escuro
  if (pref === 'Sistema') {
    const mq = window.matchMedia('(prefers-color-scheme: light)');
    const apply = () => root.setAttribute('data-bs-theme', mq.matches ? 'light' : 'dark');
    apply();
    mq.addEventListener('change', apply);
  }
})();

// htmx: envia o token antiforgery em toda requisição.
document.addEventListener('htmx:configRequest', (e) => {
  const token = document.querySelector('meta[name="request-verification-token"]')?.content;
  if (token) e.detail.headers['RequestVerificationToken'] = token;
});

// Service worker (PWA).
if ('serviceWorker' in navigator) {
  window.addEventListener('load', () => navigator.serviceWorker.register('/sw.js').catch(() => {}));
}
