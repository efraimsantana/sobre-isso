// Botão "Instalar" da página inicial (Pages/Index.cshtml).
// - Android/Chrome e afins: guarda o evento beforeinstallprompt e mostra o botão, que abre o diálogo do navegador.
// - iPhone/iPad: não existe instalação por script; o botão abre o passo a passo do Safari.
// - App já instalado (aberto em tela cheia): esconde a seção.
// - Outros navegadores ou sem JavaScript: ficam as instruções manuais do HTML.
(function () {
  const secao = document.querySelector('[data-cn-instalar-secao]');
  if (!secao) return;
  const botao = secao.querySelector('[data-cn-instalar]');
  const guiaIos = secao.querySelector('[data-cn-instalar-ios]');
  const manual = secao.querySelector('[data-cn-instalar-manual]');

  const instalado = window.matchMedia('(display-mode: standalone)').matches || window.navigator.standalone === true;
  if (instalado) { secao.hidden = true; return; }

  // iPadOS 13+ se apresenta como Mac; o toque denuncia.
  const ios = /iphone|ipad|ipod/i.test(navigator.userAgent)
    || (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1);

  const avisar = (msg) => { if (window.cnToast) window.cnToast(msg, 'sucesso'); };
  let pedido = null; // evento beforeinstallprompt guardado

  function mostrarBotao() {
    botao.hidden = false;
    manual.hidden = true;
  }

  if (ios) {
    botao.setAttribute('aria-expanded', 'false');
    mostrarBotao();
  } else {
    botao.removeAttribute('aria-controls');
  }

  window.addEventListener('beforeinstallprompt', (e) => {
    e.preventDefault(); // o diálogo só abre quando a pessoa toca em "Instalar"
    pedido = e;
    mostrarBotao();
  });

  window.addEventListener('appinstalled', () => {
    pedido = null;
    secao.hidden = true;
    avisar('App instalado! Procure o ícone do CN Endurance na tela de início.');
  });

  botao.addEventListener('click', async () => {
    if (ios) {
      const abrir = guiaIos.hidden;
      guiaIos.hidden = !abrir;
      botao.setAttribute('aria-expanded', String(abrir));
      const reduzido = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
      if (abrir) guiaIos.scrollIntoView({ block: 'nearest', behavior: reduzido ? 'auto' : 'smooth' });
      return;
    }
    if (!pedido) return;
    const evento = pedido;
    pedido = null; // o prompt() só pode ser chamado uma vez por evento
    botao.disabled = true;
    try {
      await evento.prompt();
      const { outcome } = await evento.userChoice;
      // Recusou: o evento não serve mais; ficam as instruções manuais (o navegador pode oferecer de novo depois).
      if (outcome !== 'accepted') { botao.hidden = true; manual.hidden = false; }
    } catch {
      botao.hidden = true;
      manual.hidden = false;
    } finally {
      botao.disabled = false;
    }
  });
})();
