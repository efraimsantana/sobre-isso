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

// Campos de pace e de tempo: o teclado numérico do celular não tem ":", então os dígitos ganham os ":" enquanto
// o usuário digita, da direita para a esquerda.
// - <input class="cn-pace">    m:ss    ("430" → "4:30"). O servidor também aceita "430", "4.30" e "4,30".
// - <input class="cn-duracao"> h:mm:ss ("45" = 45 min; "4500" → "45:00"; "15500" → "1:55:00").
document.addEventListener('input', (e) => {
  const el = e.target;
  if (!(el instanceof HTMLInputElement)) return;
  const pace = el.classList.contains('cn-pace');
  if (!pace && !el.classList.contains('cn-duracao')) return;
  const d = el.value.replace(/\D/g, '').slice(0, pace ? 4 : 6);
  let novo = d;
  if (d.length > 4) novo = d.slice(0, -4) + ':' + d.slice(-4, -2) + ':' + d.slice(-2);
  else if (d.length > 2) novo = d.slice(0, -2) + ':' + d.slice(-2);
  if (novo !== el.value) el.value = novo;
});

// Campo que vale tempo ou distância conforme um seletor ao lado (<select data-cn-medida> com "Tempo"/"Distancia"
// e o <input> no mesmo .input-group): liga/desliga a máscara de tempo e o teclado numérico ao trocar a medida.
document.addEventListener('change', (e) => {
  const sel = e.target;
  if (!(sel instanceof HTMLSelectElement) || !sel.hasAttribute('data-cn-medida')) return;
  const campo = sel.closest('.input-group')?.querySelector('input');
  if (!campo) return;
  const porTempo = sel.value === 'Tempo';
  campo.classList.toggle('cn-duracao', porTempo);
  campo.inputMode = porTempo ? 'numeric' : 'text';
  campo.placeholder = porTempo ? '45:00' : '8';
});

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
