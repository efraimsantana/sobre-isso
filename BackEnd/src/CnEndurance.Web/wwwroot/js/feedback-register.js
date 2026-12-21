// CN Endurance — Registrar treino (feature Feedback): campos condicionais, pace ao vivo e envio de fotos
// com compressão no navegador (canvas → JPEG até 1600 px). O servidor valida de novo e remove EXIF/GPS.
(function () {
  const form = document.getElementById('cn-fb-form');
  if (form) {
    const detalhes = document.getElementById('cn-fb-detalhes');
    const dor = document.getElementById('cn-fb-dor');
    const teveDor = form.querySelector('[name="Input.TeveDor"][type="checkbox"]');
    const sync = () => {
      const res = form.querySelector('[name="Input.Resultado"]:checked')?.value;
      if (detalhes) detalhes.hidden = res === 'NaoFiz';
      if (dor && teveDor) dor.hidden = !teveDor.checked;
    };
    form.addEventListener('change', sync);
    sync();

    // Pace médio = tempo / distância, na unidade do usuário.
    const out = document.getElementById('cn-fb-pace');
    const dist = form.querySelector('[name="Input.Distancia"]');
    const tempo = form.querySelector('[name="Input.Tempo"]');
    const unidade = form.dataset.unidade || 'km';
    const parseTempo = (t) => {
      const p = (t || '').trim().split(':').map((x) => (/^\d+$/.test(x) ? parseInt(x, 10) : NaN));
      if (p.some(isNaN) || p.length === 0 || p.length > 3) return null;
      if (p.length === 1) return p[0] * 60;
      if (p.length === 2) return p[0] * 60 + p[1];
      return p[0] * 3600 + p[1] * 60 + p[2];
    };
    const calc = () => {
      const d = parseFloat((dist?.value || '').replace(',', '.'));
      const s = parseTempo(tempo?.value);
      if (!out) return;
      if (!(d > 0) || !(s > 0)) { out.textContent = '–'; return; }
      const pace = Math.round(s / d);
      out.textContent = `${Math.floor(pace / 60)}:${String(pace % 60).padStart(2, '0')}/${unidade}`;
    };
    dist?.addEventListener('input', calc);
    tempo?.addEventListener('input', calc);
    // Depois de um POST com erro, distância e tempo voltam preenchidos mas o servidor só calcula o pace do registro salvo.
    if (dist?.value && tempo?.value) calc();

    // Erro de validação: leva o foco (e a rolagem) ao primeiro campo com erro, que pode estar no fim do formulário.
    // RPE e sensação são radios desenhados à mão (sem a classe de erro): parte da mensagem e foca o campo do grupo dela.
    const msg = Array.from(form.querySelectorAll('.field-validation-error')).find((m) => !m.closest('[hidden]'));
    const grupo = msg?.closest('fieldset, [class^="col-"], .mb-3');
    const campo = grupo?.querySelector('.input-validation-error') || grupo?.querySelector('input:not([type=hidden]), select, textarea');
    campo?.focus();
  }

  // ---------- Fotos ----------
  const fotosForm = document.getElementById('cn-fb-fotos-form');
  const input = document.getElementById('cn-fb-fotos');
  const status = document.getElementById('cn-fb-fotos-status');
  if (!fotosForm || !input) return;
  const botao = fotosForm.querySelector('label[for="cn-fb-fotos"]');
  // Enquanto prepara e envia: campo travado e spinner no botão "Adicionar fotos" (sem segundo envio por cima).
  const ocupado = (sim) => {
    input.disabled = sim;
    if (!botao) return;
    botao.classList.toggle('disabled', sim);
    if (sim) window.cnCarregando?.marcar(botao); else window.cnCarregando?.desmarcar(botao);
  };
  const MAX_LADO = 1600;
  const max = parseInt(fotosForm.dataset.max || '5', 10);
  const maxBytes = parseInt(fotosForm.dataset.maxBytes || '10485760', 10);

  async function comprimir(file) {
    try {
      const bmp = await createImageBitmap(file, { imageOrientation: 'from-image' });
      const escala = Math.min(1, MAX_LADO / Math.max(bmp.width, bmp.height));
      const canvas = document.createElement('canvas');
      canvas.width = Math.round(bmp.width * escala);
      canvas.height = Math.round(bmp.height * escala);
      const ctx = canvas.getContext('2d');
      ctx.fillStyle = '#fff';
      ctx.fillRect(0, 0, canvas.width, canvas.height);
      ctx.drawImage(bmp, 0, 0, canvas.width, canvas.height);
      bmp.close?.();
      const blob = await new Promise((ok) => canvas.toBlob(ok, 'image/jpeg', 0.85));
      if (!blob) return file;
      return new File([blob], file.name.replace(/\.[^.]+$/, '') + '.jpg', { type: 'image/jpeg' });
    } catch {
      return file; // navegador não decodifica (ex.: HEIC fora do Safari): o servidor tenta e responde.
    }
  }

  input.addEventListener('change', async () => {
    const arquivos = Array.from(input.files || []);
    if (arquivos.length === 0) return;
    const erros = [];
    if (arquivos.length > max) erros.push(`Só cabem mais ${max} foto(s) neste treino.`);
    status.className = 'small mt-1';
    status.textContent = 'Preparando fotos…';
    ocupado(true);
    const data = new FormData(fotosForm);
    data.delete('fotosEnviadas');
    let n = 0;
    for (const f of arquivos.slice(0, max)) {
      const c = await comprimir(f);
      if (c.size > maxBytes) { erros.push(`"${f.name}" passa de 10 MB.`); continue; }
      data.append('fotosEnviadas', c, c.name);
      n++;
    }
    if (n === 0) { status.textContent = erros.join(' '); status.className = 'small mt-1 text-danger'; ocupado(false); input.value = ''; return; }
    status.textContent = `Enviando ${n} foto(s)…` + (erros.length ? ' ' + erros.join(' ') : '');
    try {
      // Cabeçalho X-CN-Fetch: o servidor grava a mensagem (TempData) e responde 204; recarregamos a página, que a
      // mostra como toast. O botão segue travado até a página nova chegar.
      const resp = await fetch(fotosForm.action, { method: 'POST', body: data, credentials: 'same-origin', headers: { 'X-CN-Fetch': '1' } });
      if (!resp.ok) throw new Error(String(resp.status));
      window.location.hash = 'fotos';
      window.location.reload();
    } catch (err) {
      status.textContent = 'Não deu para enviar agora. Confira a conexão e tente de novo.';
      status.className = 'small mt-1 text-danger';
      // Falha de rede chega como TypeError do fetch; resposta de erro do servidor, como Error(status).
      window.cnToast?.(err instanceof TypeError
        ? 'Sem conexão. As fotos não foram enviadas; tente de novo.'
        : 'Não deu para enviar as fotos agora. Tente de novo.', 'erro');
      ocupado(false);
      input.value = '';
    }
  });
})();
