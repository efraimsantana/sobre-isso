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

// Confirmação de ações destrutivas: <form data-cn-confirm="Pergunta?" data-cn-confirm-acao="Excluir">.
// Usa um <dialog> na própria página em vez de window.confirm(), que navegadores embutidos (link aberto a partir
// do Strava, Instagram, WhatsApp…) costumam ignorar devolvendo false — o formulário nunca era enviado.
(function () {
  let dialog, texto, botaoOk, pendente;

  function criar() {
    dialog = document.createElement('dialog');
    dialog.className = 'cn-confirm';
    dialog.setAttribute('aria-labelledby', 'cn-confirm-texto');
    dialog.innerHTML =
      '<form method="dialog">' +
      '<p id="cn-confirm-texto" class="cn-confirm-texto"></p>' +
      '<div class="cn-confirm-acoes">' +
      '<button type="submit" value="cancelar" class="btn btn-outline-secondary">Cancelar</button>' +
      '<button type="submit" value="ok" class="btn btn-outline-danger"></button>' +
      '</div></form>';
    document.body.appendChild(dialog);
    texto = dialog.querySelector('.cn-confirm-texto');
    botaoOk = dialog.querySelector('button[value="ok"]');
    dialog.addEventListener('click', (e) => { if (e.target === dialog) dialog.close('cancelar'); }); // toque fora
    dialog.addEventListener('close', () => {
      const p = pendente;
      pendente = null;
      if (!p || dialog.returnValue !== 'ok') return;
      p.form.dataset.cnConfirmado = '1';
      if (p.form.requestSubmit) p.form.requestSubmit(p.submitter || undefined);
      else p.form.submit();
    });
  }

  document.addEventListener('submit', (e) => {
    const form = e.target;
    const msg = form.dataset?.cnConfirm;
    if (!msg) return;
    if (form.dataset.cnConfirmado) { delete form.dataset.cnConfirmado; return; }
    e.preventDefault();
    if (!dialog) criar();
    if (typeof dialog.showModal !== 'function') { // navegador sem <dialog>: volta ao confirm nativo
      if (window.confirm(msg)) { form.dataset.cnConfirmado = '1'; form.submit(); }
      return;
    }
    pendente = { form, submitter: e.submitter };
    texto.textContent = msg;
    botaoOk.textContent = form.dataset.cnConfirmAcao || 'Confirmar';
    dialog.returnValue = '';
    dialog.showModal();
    botaoOk.focus();
  });
})();
