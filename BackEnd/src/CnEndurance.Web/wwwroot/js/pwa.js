// CN Endurance — experiência de PWA (docs/MELHORIAS-UI.md › item 5): aviso de offline e puxar para atualizar.
// Estilo em css/pwa.css. Usa o toast de site.js (window.cnToast), carregado antes.
(function () {
  'use strict';
  var raiz = document.documentElement;
  var toast = function (msg, tipo) { if (window.cnToast) window.cnToast(msg, tipo); };

  // ---------- Aviso de offline ----------
  // Faixa #cn-offline (região viva no _Layout, dentro da barra superior). Liga quando:
  // - o navegador avisa que perdeu a rede (evento "offline" / navigator.onLine falso);
  // - uma requisição htmx falha por rede (htmx:sendError);
  // - a página ou a resposta htmx veio do cache do sw.js por falta de rede (data-cn-do-cache / X-CN-Do-Cache):
  //   cobre o Wi-Fi sem internet, em que navigator.onLine continua verdadeiro.
  // Desliga quando uma sonda em /health (sem cache) responde e então mostra o toast
  // "Conexão de volta.". Com navigator.onLine falso não sonda: espera o evento "online".
  (function () {
    var faixa = document.getElementById('cn-offline');
    var ativo = false;
    var timer = null;
    var sondando = false;
    var SONDA_MS = 10000;

    function mostrar() {
      if (!faixa) return;
      // A região já existe vazia na página: inserir o texto é o que o leitor de tela anuncia.
      faixa.innerHTML = '<i class="bi bi-wifi-off" aria-hidden="true"></i>' +
        '<span>Você está offline — mostrando dados salvos.</span>';
    }

    function agendar(ms) {
      clearTimeout(timer);
      if (ativo && navigator.onLine && document.visibilityState === 'visible') timer = setTimeout(sondar, ms || SONDA_MS);
    }

    function entrar() {
      if (!ativo) { ativo = true; mostrar(); }
      agendar();
    }

    function sair() {
      clearTimeout(timer);
      if (!ativo) return;
      ativo = false;
      if (faixa) faixa.textContent = '';
      toast('Conexão de volta.', 'sucesso');
    }

    function sondar() {
      if (!ativo || sondando) return;
      if (!navigator.onLine) { clearTimeout(timer); return; }
      sondando = true;
      var opcoes = { cache: 'no-store', credentials: 'omit' };
      if (window.AbortSignal && AbortSignal.timeout) opcoes.signal = AbortSignal.timeout(6000);
      // Qualquer resposta HTTP (até 503 do health check) prova que há caminho até o servidor.
      fetch('/health', opcoes)
        .then(function () { sair(); }, function () { agendar(); })
        .then(function () { sondando = false; });
    }

    if (!navigator.onLine || raiz.hasAttribute('data-cn-do-cache')) entrar();

    window.addEventListener('offline', entrar);
    window.addEventListener('online', function () { if (ativo) sondar(); });
    document.addEventListener('visibilitychange', function () { if (ativo) agendar(500); });
    // Volta pelo botão "voltar" (bfcache): a página pode ter ficado parada com outro estado da rede.
    window.addEventListener('pageshow', function (e) { if (e.persisted && !navigator.onLine) entrar(); else if (e.persisted && ativo) sondar(); });

    document.addEventListener('htmx:sendError', entrar);
    document.addEventListener('htmx:afterRequest', function (e) {
      var xhr = e.detail && e.detail.xhr;
      if (!xhr || !xhr.status) return;
      if (xhr.getResponseHeader('X-CN-Do-Cache')) entrar();
      // Resposta "boa" não prova conexão (pode ter saído do cache HTTP do navegador): confirma pela sonda.
      else if (ativo) sondar();
    });
  })();

  // ---------- Puxar para atualizar ----------
  // Só em Hoje e Calendário e só com o app instalado (display-mode: standalone): ali o navegador não tem o gesto
  // nativo. Na aba comum do navegador nada muda. Puxar no topo da página recarrega (o sw.js busca na rede e
  // atualiza a cópia offline). Não começa em cima de treino arrastável do calendário, de campo, de modal aberto,
  // nem quando a página ou um contêiner está rolado; o gesto só vale se o primeiro movimento for para baixo.
  (function () {
    var PAGINAS = ['/hoje', '/calendario'];
    var caminho = location.pathname.toLowerCase();
    var instalado = window.matchMedia('(display-mode: standalone)').matches || window.navigator.standalone === true;
    if (!instalado || !('ontouchstart' in window)) return;
    if (!PAGINAS.some(function (p) { return caminho === p || caminho.indexOf(p + '/') === 0; })) return;

    var LIMIAR = 64;   // px já com resistência (~130px de dedo)
    var MAXIMO = 96;
    var FOLGA = 8;     // px de movimento antes de decidir entre puxar e rolar
    var IGNORAR = '.fc-event-draggable, .modal, dialog, input, textarea, select, [contenteditable], [data-cn-sem-puxar]';

    raiz.classList.add('cn-ptr'); // overscroll-behavior em pwa.css: sem o "elástico" do iOS competindo com o gesto
    var ind = document.createElement('div');
    ind.className = 'cn-ptr-ind';
    ind.setAttribute('aria-hidden', 'true');
    ind.innerHTML = '<i class="bi bi-arrow-down"></i>';
    document.body.appendChild(ind);
    var seta = ind.firstChild;
    var barra = document.querySelector('.cn-topbar');

    var y0 = null, x0 = 0, dist = 0, puxando = false, atualizando = false;

    function noTopo(el) {
      if ((document.scrollingElement || raiz).scrollTop > 0) return false;
      for (var n = el; n && n !== document.body && n.nodeType === 1; n = n.parentElement) {
        if (n.scrollTop > 0) return false;
      }
      return true;
    }

    function desenhar() {
      ind.style.setProperty('--cn-ptr-y', dist + 'px');
      var pronto = dist >= LIMIAR; // seta para baixo enquanto puxa; para cima = "solte para atualizar"
      ind.classList.toggle('cn-ptr-pronto', pronto);
      seta.className = 'bi ' + (pronto ? 'bi-arrow-up' : 'bi-arrow-down');
    }

    function recolher() {
      puxando = false;
      dist = 0;
      ind.classList.add('cn-ptr-voltando');
      ind.classList.remove('cn-ptr-visivel', 'cn-ptr-pronto');
      desenhar();
    }

    function atualizar() {
      if (!navigator.onLine) {
        recolher();
        toast('Sem conexão. Tente de novo quando a internet voltar.', 'erro');
        return;
      }
      atualizando = true;
      dist = LIMIAR;
      ind.classList.add('cn-ptr-voltando', 'cn-ptr-atualizando');
      desenhar();
      location.reload();
    }

    window.addEventListener('touchstart', function (e) {
      y0 = null;
      if (atualizando || e.touches.length !== 1 || document.body.classList.contains('modal-open')) return;
      var alvo = e.target;
      if (alvo.closest && alvo.closest(IGNORAR)) return;
      if (!noTopo(alvo)) return;
      y0 = e.touches[0].clientY;
      x0 = e.touches[0].clientX;
    }, { passive: true });

    // Não passivo só para poder segurar a rolagem enquanto puxa; fora do gesto não chama preventDefault.
    window.addEventListener('touchmove', function (e) {
      if (y0 === null) return;
      if (e.touches.length !== 1) { if (puxando) recolher(); y0 = null; return; }
      var t = e.touches[0];
      var dy = t.clientY - y0, dx = t.clientX - x0;
      if (!puxando) {
        if (Math.abs(dy) < FOLGA && Math.abs(dx) < FOLGA) return;
        if (dy <= 0 || Math.abs(dx) > dy || !noTopo(e.target)) { y0 = null; return; } // rolagem normal
        puxando = true;
        if (barra) ind.style.top = barra.getBoundingClientRect().bottom + 'px';
        ind.classList.remove('cn-ptr-voltando');
        ind.classList.add('cn-ptr-visivel');
      }
      if (e.cancelable) e.preventDefault();
      dist = Math.min(MAXIMO, Math.max(0, (dy - FOLGA) * 0.5));
      desenhar();
    }, { passive: false });

    function soltar() {
      if (y0 === null) return;
      y0 = null;
      if (!puxando) return;
      if (dist >= LIMIAR) atualizar(); else recolher();
    }
    window.addEventListener('touchend', soltar, { passive: true });
    window.addEventListener('touchcancel', function () { if (puxando) recolher(); y0 = null; }, { passive: true });
  })();
})();
