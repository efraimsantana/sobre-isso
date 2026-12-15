// CN Endurance — inscrição Web Push (feature Notifications).
// O pedido de permissão acontece SOMENTE a partir do toque no botão "Ativar" (exigência do iOS 16.4+,
// que além disso só permite push com o app instalado na Tela de Início).
(function () {
  const card = document.getElementById('cn-push-card');
  if (!card) return;
  const vapidKey = card.dataset.vapidKey;
  const btnAtivar = card.querySelector('[data-push-ativar]');
  const btnDesativar = card.querySelector('[data-push-desativar]');
  const titulo = card.querySelector('[data-push-titulo]');
  const texto = card.querySelector('[data-push-texto]');

  const suportado = 'serviceWorker' in navigator && 'PushManager' in window && 'Notification' in window;
  const ios = /iphone|ipad|ipod/i.test(navigator.userAgent) || (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1);
  const instalado = window.matchMedia('(display-mode: standalone)').matches || navigator.standalone === true;

  function mostrar(estado) {
    card.classList.remove('d-none');
    btnAtivar.classList.toggle('d-none', estado !== 'desativado');
    btnDesativar.classList.toggle('d-none', estado !== 'ativado');
    if (estado === 'ativado') {
      titulo.textContent = 'Avisos ativados neste aparelho';
      texto.textContent = 'Você recebe novos treinos, lembretes e recados do treinador.';
    } else if (estado === 'bloqueado') {
      titulo.textContent = 'Avisos bloqueados';
      texto.textContent = 'Libere as notificações do CN Endurance nas configurações do navegador.';
    } else if (estado === 'instalar') {
      titulo.textContent = 'Instale o app para receber avisos';
      texto.textContent = 'No iPhone: toque em Compartilhar → "Adicionar à Tela de Início" e abra o CN Endurance por lá.';
    } else if (estado === 'erro') {
      titulo.textContent = 'Não deu para ativar agora';
      texto.textContent = 'Tente de novo em instantes.';
      btnAtivar.classList.remove('d-none');
    }
  }

  function token() {
    return document.querySelector('meta[name="request-verification-token"]')?.content || '';
  }

  function enviar(url, sub) {
    return fetch(url, {
      method: 'POST',
      credentials: 'same-origin',
      headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': token() },
      body: JSON.stringify(sub),
    });
  }

  function chave(base64Url) {
    const padding = '='.repeat((4 - (base64Url.length % 4)) % 4);
    const raw = atob((base64Url + padding).replace(/-/g, '+').replace(/_/g, '/'));
    return Uint8Array.from(raw, (c) => c.charCodeAt(0));
  }

  async function estadoAtual() {
    if (!vapidKey) return; // push desligado no servidor: não mostra o cartão
    if (!suportado) { if (ios && !instalado) mostrar('instalar'); return; }
    if (Notification.permission === 'denied') { mostrar('bloqueado'); return; }
    const reg = await navigator.serviceWorker.ready;
    const sub = await reg.pushManager.getSubscription();
    if (sub) {
      // Reenvia (idempotente) para manter o servidor em dia, ex.: troca de conta no mesmo aparelho.
      enviar('/notificacoes/push', sub.toJSON()).catch(() => {});
      mostrar('ativado');
    } else {
      mostrar('desativado');
    }
  }

  btnAtivar.addEventListener('click', async () => {
    btnAtivar.disabled = true;
    try {
      const permissao = await Notification.requestPermission();
      if (permissao !== 'granted') { mostrar(permissao === 'denied' ? 'bloqueado' : 'desativado'); return; }
      const reg = await navigator.serviceWorker.ready;
      const sub = await reg.pushManager.subscribe({ userVisibleOnly: true, applicationServerKey: chave(vapidKey) });
      const resp = await enviar('/notificacoes/push', sub.toJSON());
      mostrar(resp.ok ? 'ativado' : 'erro');
    } catch (e) {
      console.warn('push', e);
      mostrar('erro');
    } finally {
      btnAtivar.disabled = false;
    }
  });

  btnDesativar.addEventListener('click', async () => {
    btnDesativar.disabled = true;
    try {
      const reg = await navigator.serviceWorker.ready;
      const sub = await reg.pushManager.getSubscription();
      if (sub) {
        await enviar('/notificacoes/push?handler=Remover', sub.toJSON()).catch(() => {});
        await sub.unsubscribe();
      }
      mostrar('desativado');
    } finally {
      btnDesativar.disabled = false;
    }
  });

  estadoAtual().catch(() => {});
})();
