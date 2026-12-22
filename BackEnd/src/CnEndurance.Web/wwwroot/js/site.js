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

// Seletor modalidade → tipo ([data-cn-tipo-escolha]: formulário de treino e item avulso do plano). A modalidade
// ([data-cn-modalidade], rádio ou select) mostra só o grupo de tipos dela ([data-cn-tipos-de]) e desabilita os demais
// (campo desabilitado não é enviado). Descanso existe em todas: continua marcado ao trocar; senão, marca o primeiro tipo.
// Trocar modalidade ou tipo aciona o editor de passos (#cn-editor-modalidade), quando houver.
(function () {
  const campos = (g) => g.matches('input, select') ? [g] : [...g.querySelectorAll('input, select')];
  const valor = (g) => {
    const c = campos(g);
    return c[0] instanceof HTMLSelectElement ? c[0].value : c.find((i) => i.checked)?.value;
  };
  const marcar = (g, tipo) => {
    const c = campos(g);
    if (c[0] instanceof HTMLSelectElement) {
      const s = c[0];
      s.value = [...s.options].some((o) => o.value === tipo) ? tipo : s.options[0]?.value;
    } else {
      (c.find((i) => i.value === tipo) ?? c[0]).checked = true;
    }
  };
  document.addEventListener('change', (e) => {
    const el = e.target;
    if (!(el instanceof HTMLInputElement || el instanceof HTMLSelectElement)) return;
    const box = el.closest('[data-cn-tipo-escolha]');
    if (!box) return;
    const trocaModalidade = el.hasAttribute('data-cn-modalidade');
    if (trocaModalidade) {
      const anterior = [...box.querySelectorAll('[data-cn-tipos-de]')].find((g) => !g.hidden);
      const manter = anterior && valor(anterior) === 'Descanso' ? 'Descanso' : null;
      box.querySelectorAll('[data-cn-tipos-de]').forEach((g) => {
        const ativo = g.dataset.cnTiposDe === el.value;
        g.hidden = !ativo;
        campos(g).forEach((c) => { c.disabled = !ativo; });
        if (ativo) marcar(g, manter);
      });
    }
    if (trocaModalidade || el.closest('[data-cn-tipos-de]')) document.getElementById('cn-editor-modalidade')?.click();
  });
})();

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

// Toast curto (região #cn-toasts do _Layout, ver Infrastructure/Toasts.cs): window.cnToast(msg, 'sucesso'|'erro').
// Chega de três jeitos: mensagem de sucesso do TempData já renderizada no layout; evento "cn:toast" do cabeçalho
// HX-Trigger; e falha de requisição htmx. Sucesso some em ~4,5 s, erro em ~7 s; pausa com o dedo/mouse ou o foco
// em cima. A região é aria-live="polite"; o erro entra com role="alert".
window.cnToast = (function () {
  const MAX = 3;
  const ICONES = { sucesso: 'bi-check-circle-fill', erro: 'bi-exclamation-triangle-fill' };
  const regiao = () => document.getElementById('cn-toasts');

  function fechar(t) {
    if (!t || !t.isConnected || t.classList.contains('cn-toast-saindo')) return;
    clearTimeout(t._cnTimer);
    const reduzido = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    if (reduzido) { t.remove(); return; }
    t.classList.add('cn-toast-saindo');
    t.addEventListener('animationend', () => t.remove(), { once: true });
    setTimeout(() => t.remove(), 400); // garantia se a animação não rodar
  }

  function agendar(t) {
    const ms = t.classList.contains('cn-toast-erro') ? 7000 : 4500;
    clearTimeout(t._cnTimer);
    t._cnTimer = setTimeout(() => fechar(t), ms);
  }

  function preparar(t) {
    const pausar = () => clearTimeout(t._cnTimer);
    const seguir = () => { if (!t.matches(':hover, :focus-within')) agendar(t); };
    t.addEventListener('pointerenter', pausar);
    t.addEventListener('pointerleave', seguir);
    t.addEventListener('focusin', pausar);
    t.addEventListener('focusout', seguir);
    agendar(t);
  }

  function mostrar(msg, tipo) {
    const r = regiao();
    if (!r || !msg) return;
    tipo = tipo === 'erro' ? 'erro' : 'sucesso';
    // A mesma mensagem já na tela (ex.: dois toques sem rede): só reinicia o tempo dela.
    const igual = Array.from(r.children).find((t) => t.dataset.cnMsg === msg && !t.classList.contains('cn-toast-saindo'));
    if (igual) { agendar(igual); return; }
    const t = document.createElement('div');
    t.className = 'cn-toast cn-toast-' + tipo;
    t.dataset.cnMsg = msg;
    if (tipo === 'erro') t.setAttribute('role', 'alert');
    const ico = document.createElement('i');
    ico.className = 'bi ' + ICONES[tipo];
    ico.setAttribute('aria-hidden', 'true');
    const texto = document.createElement('div');
    texto.className = 'cn-toast-msg';
    texto.textContent = msg;
    const x = document.createElement('button');
    x.type = 'button';
    x.className = 'btn-close';
    x.setAttribute('aria-label', 'Fechar aviso');
    x.dataset.cnToastFechar = '';
    t.append(ico, texto, x);
    r.appendChild(t);
    while (r.children.length > MAX) r.firstElementChild.remove();
    preparar(t);
  }

  document.addEventListener('click', (e) => {
    const x = e.target.closest?.('[data-cn-toast-fechar]');
    if (x) fechar(x.closest('.cn-toast'));
  });

  // Toast vindo do servidor no carregamento: o leitor de tela não anuncia o que já estava na região ao abrir a
  // página, então o texto sai e volta (agora como mudança da região viva).
  document.querySelectorAll('[data-cn-toast-inicial]').forEach((t) => {
    const msg = t.querySelector('.cn-toast-msg')?.textContent.trim();
    t.remove();
    setTimeout(() => mostrar(msg, 'sucesso'), 150);
  });

  // HX-Trigger: {"cn:toast": {"msg": "…", "tipo": "sucesso"}}
  document.addEventListener('cn:toast', (e) => mostrar(e.detail?.msg, e.detail?.tipo));

  // Falha de requisição htmx. Só para ações da pessoa (verbo diferente de GET ou disparadas por botão, link, campo
  // ou formulário): o contador de notificações, que consulta sozinho a cada minuto, não enche a tela de avisos sem
  // rede. data-cn-sem-toast desliga para um trecho que já mostra o erro do seu jeito.
  function acaoDaPessoa(d) {
    const elt = d.elt;
    if (!(elt instanceof Element) || elt.closest('[data-cn-sem-toast]')) return false;
    const verbo = (d.requestConfig?.verb || 'get').toLowerCase();
    return verbo !== 'get' || elt.matches('button, a, input, select, textarea, form, .btn');
  }
  function falhaHttp(status) {
    if (status === 404) return 'Isso não está mais disponível. Atualize a página.';
    if (status === 429) return 'Muitas tentativas seguidas. Espere um pouco e tente de novo.';
    if (status === 401 || status === 403) return 'Sua sessão expirou. Entre de novo.';
    return 'Não deu para concluir agora. Tente de novo.';
  }
  document.addEventListener('htmx:responseError', (e) => {
    if (acaoDaPessoa(e.detail)) mostrar(falhaHttp(e.detail.xhr?.status), 'erro');
  });
  ['htmx:sendError', 'htmx:timeout'].forEach((ev) => document.addEventListener(ev, (e) => {
    if (acaoDaPessoa(e.detail)) mostrar('Sem conexão. Tente de novo.', 'erro');
  }));

  return mostrar;
})();

// Conteúdo trocado pelo htmx entra com um fade curto (.cn-entrando, 180 ms em site.css; nada com movimento
// reduzido). htmx:load dispara em cada nó novo; o do carregamento da página (body) fica de fora, e também
// trechos com data-cn-sem-transicao.
document.addEventListener('htmx:load', (e) => {
  const el = e.detail?.elt;
  if (!(el instanceof HTMLElement) || el === document.body || el.closest('[data-cn-sem-transicao]')) return;
  el.classList.add('cn-entrando');
  el.addEventListener('animationend', () => el.classList.remove('cn-entrando'), { once: true });
});

// Realce de item novo ou alterado (.cn-realce, ~1 s em site.css; nada com movimento reduzido).
// - window.cnRealce(el, 'sucesso'?) realça na hora (ex.: treino remarcado no calendário).
// - Itens de lista com data-cn-chave="…" (único na página): depois de uma troca do htmx, os que chegaram com uma
//   chave que não estava na tela antes da troca são realçados (comentário enviado, atleta adicionado ao grupo).
//   Para um item alterado realçar, a chave muda junto (ex.: inclui a data). Um trecho que esconde itens enquanto
//   está aberto (ex.: formulário no lugar da célula) lista as chaves deles em data-cn-chaves="a b c".
// - Elemento com data-cn-realce (valor opcional "sucesso") realça sempre que chega por troca do htmx.
window.cnRealce = (function () {
  const reduzido = () => window.matchMedia('(prefers-reduced-motion: reduce)').matches;
  let antes = null; // chaves na tela no momento da última troca

  function realcar(el, tipo) {
    if (!(el instanceof Element) || reduzido()) return;
    el.classList.remove('cn-realce', 'cn-realce-sucesso');
    void el.offsetWidth; // reinicia a animação se o item já estava realçado
    el.classList.add('cn-realce');
    if (tipo === 'sucesso') el.classList.add('cn-realce-sucesso');
    const limpar = (e) => {
      if (e.target !== el || e.animationName !== 'cn-realce') return;
      el.classList.remove('cn-realce', 'cn-realce-sucesso');
      el.removeEventListener('animationend', limpar);
    };
    el.addEventListener('animationend', limpar);
  }

  function chaves() {
    const s = new Set();
    document.querySelectorAll('[data-cn-chave]').forEach((el) => s.add(el.dataset.cnChave));
    document.querySelectorAll('[data-cn-chaves]').forEach((el) =>
      el.dataset.cnChaves.split(/\s+/).forEach((c) => c && s.add(c)));
    return s;
  }

  document.addEventListener('htmx:beforeSwap', () => { antes = chaves(); });
  document.addEventListener('htmx:load', (e) => {
    const el = e.detail?.elt;
    if (!antes || !(el instanceof Element) || el === document.body) return;
    if (el.hasAttribute('data-cn-realce')) realcar(el, el.dataset.cnRealce);
    const itens = Array.from(el.querySelectorAll('[data-cn-chave]'));
    if (el.hasAttribute('data-cn-chave')) itens.unshift(el);
    itens.filter((i) => !antes.has(i.dataset.cnChave)).forEach((i) => realcar(i));
  });

  return realcar;
})();
