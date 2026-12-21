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

// Requisição em andamento ("Funcionar na rua"): com rede ruim o toque não pode ficar sem resposta nem virar envio
// duplo. Enquanto a requisição corre, os botões de envio ficam desabilitados e o botão tocado mostra um spinner
// (.cn-carregando + aria-busy). Vale para htmx e para POST de formulário comum, sem marcar nada nas páginas.
// - <button data-cn-carregando-texto="Salvando…"> troca o rótulo enquanto carrega.
// - <form data-cn-sem-carregando> fica de fora (ex.: formulário que baixa arquivo e não navega).
window.cnCarregando = (function () {
  const presos = new WeakMap(); // elemento que disparou → botões desabilitados

  function botoesDeEnvio(form) {
    return Array.from(form.elements).filter((el) =>
      (el instanceof HTMLButtonElement && el.type === 'submit') ||
      (el instanceof HTMLInputElement && (el.type === 'submit' || el.type === 'image')));
  }

  function marcar(botao) {
    if (!botao || botao.classList.contains('cn-carregando')) return;
    botao.classList.add('cn-carregando');
    botao.setAttribute('aria-busy', 'true');
    const texto = botao.dataset.cnCarregandoTexto;
    if (texto && botao instanceof HTMLButtonElement) {
      botao.dataset.cnRotulo = botao.innerHTML;
      botao.textContent = texto;
    }
  }

  function desmarcar(botao) {
    botao.classList.remove('cn-carregando');
    botao.removeAttribute('aria-busy');
    if (botao.dataset.cnRotulo !== undefined) {
      botao.innerHTML = botao.dataset.cnRotulo;
      delete botao.dataset.cnRotulo;
    }
  }

  function prender(chave, botoes, tocado) {
    if (presos.has(chave)) return;
    const lista = botoes.filter((b) => !b.disabled);
    const marcado = tocado || lista[0];
    lista.forEach((b) => { b.disabled = true; b.dataset.cnPreso = ''; });
    marcar(marcado);
    presos.set(chave, { lista, marcado });
  }

  function soltar(chave) {
    const p = presos.get(chave);
    if (!p) return;
    presos.delete(chave);
    p.lista.forEach((b) => { b.disabled = false; delete b.dataset.cnPreso; });
    if (p.marcado) desmarcar(p.marcado);
  }

  // htmx: o htmx já leu os valores do formulário antes do beforeRequest, então desabilitar aqui não tira campos.
  // Só form e botão travam; campo com hx-trigger="change" (editor de passos, busca) não perde o foco.
  document.addEventListener('htmx:beforeRequest', (e) => {
    const elt = e.detail.elt;
    if (!(elt instanceof Element) || elt.closest('[data-cn-sem-carregando]')) return;
    if (elt instanceof HTMLFormElement) {
      const sub = e.detail.requestConfig?.triggeringEvent?.submitter;
      prender(elt, botoesDeEnvio(elt), sub);
    } else if (elt instanceof HTMLButtonElement || elt.classList.contains('btn')) {
      prender(elt, elt instanceof HTMLButtonElement ? [elt] : [], elt);
    }
  });
  ['htmx:afterRequest', 'htmx:sendError', 'htmx:timeout', 'htmx:sendAbort'].forEach((ev) =>
    document.addEventListener(ev, (e) => soltar(e.detail.elt)));

  // POST/GET comum: depois da confirmação (data-cn-confirm) e da validação, que cancelam o submit antes daqui.
  // Desabilita no próximo tique: um botão desabilitado já no submit sai dos dados enviados (name/value do
  // botão, ex.: seletor de modo Atleta/Treinador).
  document.addEventListener('submit', (e) => {
    const form = e.target;
    if (e.defaultPrevented || !(form instanceof HTMLFormElement)) return;
    if (form.method === 'dialog' || form.hasAttribute('data-cn-sem-carregando')) return;
    if ((e.submitter?.formTarget || form.target || '_self') !== '_self') return;
    const sub = e.submitter;
    setTimeout(() => prender(form, botoesDeEnvio(form), sub), 0);
  });

  // Voltar pelo navegador restaura a página do cache (bfcache) como estava: com os botões travados.
  window.addEventListener('pageshow', (e) => {
    if (!e.persisted) return;
    document.querySelectorAll('[data-cn-preso]').forEach((b) => { b.disabled = false; delete b.dataset.cnPreso; });
    document.querySelectorAll('.cn-carregando').forEach(desmarcar);
  });

  return { prender, soltar, marcar, desmarcar };
})();
