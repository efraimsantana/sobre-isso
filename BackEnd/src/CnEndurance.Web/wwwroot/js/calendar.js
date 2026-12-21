// Calendário (feature Calendar): FullCalendar com eventos do handler ?handler=Eventos.
// Arrastar os treinos que quem vê criou remarca (POST ?handler=Remarcar): treinador nos que prescreveu, atleta nos
// treinos próprios. Clique no treino abre o detalhe (htmx → modal); clique no dia abre o cadastro (data-novo).
(function () {
  'use strict';
  var el = document.getElementById('cn-calendar');
  if (!el || !window.FullCalendar) return;

  var ds = el.dataset;
  var treinador = ds.treinador === 'true';
  var token = (document.querySelector('meta[name="request-verification-token"]') || {}).content || '';
  var mq = window.matchMedia('(max-width: 767.98px)');
  var msg = document.getElementById('cn-cal-msg');
  var modalEl = document.getElementById('cn-cal-modal');
  var modal = modalEl && window.bootstrap ? bootstrap.Modal.getOrCreateInstance(modalEl) : null;

  function aviso(texto, tipo) {
    if (!msg) return;
    msg.innerHTML = '';
    if (!texto) return;
    var div = document.createElement('div');
    div.className = 'alert alert-' + (tipo || 'info') + ' alert-dismissible py-2';
    div.setAttribute('role', 'alert');
    div.textContent = texto;
    var fechar = document.createElement('button');
    fechar.type = 'button';
    fechar.className = 'btn-close';
    fechar.setAttribute('data-bs-dismiss', 'alert');
    fechar.setAttribute('aria-label', 'Fechar');
    div.appendChild(fechar);
    msg.appendChild(div);
  }

  function iso(d) {
    var m = String(d.getMonth() + 1).padStart(2, '0');
    var dia = String(d.getDate()).padStart(2, '0');
    return d.getFullYear() + '-' + m + '-' + dia;
  }

  function inicioDaSemana(d) {
    var r = new Date(d.getFullYear(), d.getMonth(), d.getDate());
    r.setDate(r.getDate() - ((r.getDay() + 6) % 7));
    return r;
  }

  function span(cls, texto, titulo) {
    var s = document.createElement('span');
    if (cls) s.className = cls;
    if (texto) s.textContent = texto;
    if (titulo) { s.title = titulo; s.setAttribute('aria-label', titulo); }
    return s;
  }

  function pontoTreinador(p) {
    var dot = span('cn-cal-dot', '', 'Treinador: ' + p.treinador);
    dot.style.background = p.corTreinador || 'var(--cn-brand)';
    return dot;
  }

  function conteudo(arg) {
    var p = arg.event.extendedProps;
    var wrap = document.createElement('div');
    wrap.className = 'cn-fc-ev';
    if (p.kind === 'treino') {
      var lista = arg.view.type.indexOf('list') === 0;
      // No grid o fundo do evento já é a cor do tipo e o ponto marca o treinador; na lista o status vira etiqueta
      // escrita (o ícone sozinho confundia) e o treinador não aparece.
      if (!lista) {
        wrap.appendChild(pontoTreinador(p));
        wrap.appendChild(span('cn-fc-status bi ' + p.statusIcone, '', p.status));
      }
      if (p.conflito) wrap.appendChild(span('bi bi-exclamation-triangle-fill cn-fc-conflito-ico', '', 'Outro treinador tem treino neste dia'));
      if (p.resumo) wrap.appendChild(span('bi bi-lock cn-fc-lock', '', 'Somente leitura'));
      if (p.doAtleta) wrap.appendChild(span('bi bi-person cn-fc-do-atleta-ico', '', p.proprio ? 'Treino que você criou' : 'Treino cadastrado pelo atleta'));
      wrap.appendChild(span('cn-fc-titulo', arg.event.title));
      // Na lista, status, tipo e estimativa vão numa linha própria abaixo do título: o "·" nunca abre linha.
      if (lista) {
        var sub = span('cn-fc-sub text-muted cn-num');
        var tag = span('cn-fc-tag-status cn-fc-tag-status-' + (p.statusChave || 'planned'), '', 'Status: ' + p.status);
        var ico = span('bi ' + p.statusIcone);
        ico.setAttribute('aria-hidden', 'true');
        tag.appendChild(ico);
        tag.appendChild(document.createTextNode(' ' + p.status));
        sub.appendChild(tag);
        // Etiqueta do tipo com o nome escrito (cor nunca sozinha); no resumo o título já é o tipo.
        if (!p.resumo && p.tipo) {
          var tipo = span('cn-fc-tipo', p.tipo, 'Tipo: ' + p.tipo);
          tipo.style.background = arg.event.backgroundColor;
          tipo.style.color = arg.event.textColor;
          sub.appendChild(tipo);
        }
        if (p.estimativa) sub.appendChild(span('', p.estimativa));
        wrap.appendChild(sub);
      }
    } else {
      wrap.appendChild(span('cn-fc-titulo', arg.event.title));
      if (p.prioridade) wrap.appendChild(span('badge cn-fc-prio', p.prioridade, 'Prioridade ' + p.prioridade));
    }
    return { domNodes: [wrap] };
  }

  function abrirDetalhe(id) {
    if (!modal || !window.htmx) { return; }
    var alvo = document.getElementById('cn-cal-detalhe');
    alvo.innerHTML = '<div class="modal-body text-muted">Carregando…</div>';
    modal.show();
    htmx.ajax('GET', ds.detalhe + (ds.detalhe.indexOf('?') >= 0 ? '&' : '?') + 'id=' + encodeURIComponent(id),
      { target: '#cn-cal-detalhe', swap: 'innerHTML' });
  }

  // Enquanto o servidor confirma a remarcação, o treino fica esmaecido (com spinner) e não arrasta de novo.
  // Pelas props do evento, não pelo info.el: o FullCalendar redesenha o elemento a cada setProp.
  function salvando(info, sim) {
    var ev = info.event;
    var classes = ev.classNames.filter(function (c) { return c !== 'cn-fc-salvando'; });
    ev.setProp('classNames', sim ? classes.concat('cn-fc-salvando') : classes);
    ev.setProp('startEditable', !sim);
  }

  // Treino recém-remarcado: realce breve (cnRealce, site.js) no novo dia, também depois do refetch, que redesenha.
  var remarcado = null;
  function realcarRemarcado(info) {
    if (remarcado && info.event.extendedProps.workoutId === remarcado && window.cnRealce) window.cnRealce(info.el);
  }

  function remarcar(info) {
    var p = info.event.extendedProps;
    salvando(info, true);
    var body = new URLSearchParams();
    body.set('workoutId', p.workoutId);
    body.set('data', info.event.startStr.substring(0, 10));
    fetch(ds.remarcar, {
      method: 'POST',
      headers: { 'Content-Type': 'application/x-www-form-urlencoded', 'RequestVerificationToken': token },
      body: body.toString(),
      credentials: 'same-origin'
    }).then(function (r) {
      // Sessão expirada: o cookie de login redireciona para a tela de entrar (200 em HTML, não JSON).
      var json = (r.headers.get('Content-Type') || '').indexOf('application/json') >= 0;
      if (r.redirected || r.status === 401 || (r.ok && !json)) throw new Error('Sua sessão expirou. Entre de novo para remarcar.');
      if (r.status === 403 || r.status === 404) throw new Error(treinador
        ? 'Você só pode remarcar os treinos que prescreveu.'
        : 'Você só pode remarcar os treinos que você criou. Os do treinador só ele altera.');
      if (!r.ok) throw new Error('Não foi possível remarcar agora. Tente de novo em instantes.');
      return r.json();
    }).then(function (j) {
      salvando(info, false);
      if (!j.ok) {
        info.revert();
        aviso((j.erros || []).join(' ') || 'Não foi possível remarcar.', 'danger');
        return;
      }
      if (j.avisos && j.avisos.length) aviso('Treino remarcado. ' + j.avisos.join(' '), 'warning');
      else {
        // Sucesso sem ressalva: toast curto; o aviso fixo na página fica para o que pede leitura (conflito, erro).
        aviso('');
        var texto = 'Treino remarcado para ' + info.event.start.toLocaleDateString('pt-BR') + '.';
        if (window.cnToast) window.cnToast(texto, 'sucesso'); else aviso(texto, 'success');
      }
      remarcado = p.workoutId;
      setTimeout(function () { remarcado = null; }, 1500);
      cal.refetchEvents(); // atualiza os avisos de conflito
    }).catch(function (e) {
      salvando(info, false);
      info.revert();
      // Falha de rede chega como TypeError do fetch, com texto do navegador em inglês.
      aviso(e instanceof TypeError ? 'Sem conexão: o treino voltou para o dia original. Tente de novo quando a internet voltar.' : e.message, 'danger');
    });
  }

  document.body.addEventListener('htmx:responseError', function (e) {
    var alvo = document.getElementById('cn-cal-detalhe');
    if (alvo && e.detail.target === alvo) alvo.innerHTML = '<div class="modal-body text-muted">Treino não encontrado.</div>';
  });
  document.body.addEventListener('htmx:sendError', function (e) {
    var alvo = document.getElementById('cn-cal-detalhe');
    if (alvo && e.detail.target === alvo) alvo.innerHTML = '<div class="modal-body text-muted">Sem conexão. Feche e toque no treino de novo quando a internet voltar.</div>';
  });

  var cal = new FullCalendar.Calendar(el, {
    locale: 'pt-br',
    firstDay: 1,
    height: 'auto',
    initialDate: ds.data || undefined,
    initialView: mq.matches ? 'listWeek' : 'dayGridMonth',
    headerToolbar: mq.matches
      ? { left: 'prev,next', center: 'title', right: 'today' }
      : { left: 'prev,next today', center: 'title', right: 'dayGridMonth,dayGridWeek,listWeek' },
    buttonText: { listWeek: 'Lista' },
    listDayFormat: { weekday: 'long' },
    listDaySideFormat: { day: '2-digit', month: '2-digit' },
    noEventsContent: 'Nada por aqui nesta semana.',
    dayMaxEvents: 4,
    editable: false,
    eventInteractive: true, // eventos entram no Tab e abrem com Enter (sem isso, só com clique)
    eventDurationEditable: false,
    eventOrder: 'kind,start',
    events: {
      url: ds.eventos,
      extraParams: { atleta: ds.atleta },
      failure: function () { aviso('Não foi possível carregar o calendário. Confira sua conexão.', 'danger'); }
    },
    eventContent: conteudo,
    eventClick: function (info) {
      info.jsEvent.preventDefault();
      var p = info.event.extendedProps;
      if (p.kind === 'prova') { window.location.href = '/provas/editar/' + p.goalId; return; }
      abrirDetalhe(p.workoutId);
    },
    eventDrop: remarcar,
    eventDidMount: realcarRemarcado,
    // Treinador: prescrever para o atleta; atleta: cadastrar treino próprio no dia.
    dateClick: ds.novo ? function (info) {
      window.location.href = ds.novo + '?data=' + info.dateStr.substring(0, 10);
    } : undefined,
    datesSet: function (info) {
      // Mantém ?data= na URL e atualiza os atalhos "Treino" e "Copiar semana" para o período visível.
      // Se a data pedida (?data=) está no período visível, mantém; senão usa o início do período.
      var ref = info.view.currentStart;
      var url = new URL(window.location.href);
      var pedida = url.searchParams.get('data');
      if (pedida && /^\d{4}-\d{2}-\d{2}$/.test(pedida)) {
        var p = pedida.split('-');
        var d = new Date(+p[0], +p[1] - 1, +p[2]);
        if (d >= info.view.currentStart && d < info.view.currentEnd) ref = d;
      }
      url.searchParams.set('data', iso(ref));
      window.history.replaceState(null, '', url);
      var copiar = document.getElementById('cn-cal-copiar');
      if (copiar) copiar.href = ds.copiar + '?semana=' + iso(inicioDaSemana(ref));
      var novo = document.getElementById('cn-cal-novo');
      if (novo) novo.href = ds.novo + '?data=' + iso(ref);
    }
  });
  cal.render();

  mq.addEventListener('change', function (e) {
    cal.changeView(e.matches ? 'listWeek' : 'dayGridMonth');
    cal.setOption('headerToolbar', e.matches
      ? { left: 'prev,next', center: 'title', right: 'today' }
      : { left: 'prev,next today', center: 'title', right: 'dayGridMonth,dayGridWeek,listWeek' });
  });
})();
