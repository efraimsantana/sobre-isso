// Feature Coaching — compartilhar/copiar o link de convite (Web Share API com fallback para a área de transferência).
document.addEventListener('click', async (e) => {
  const btn = e.target.closest('[data-cn-share]');
  if (!btn) return;
  const url = btn.dataset.cnShare;
  const texto = btn.dataset.cnShareText || '';
  if (navigator.share && btn.dataset.cnCopyOnly === undefined) {
    try { await navigator.share({ title: 'CN Endurance', text: texto, url }); return; } catch { /* cancelado */ }
  }
  try {
    await navigator.clipboard.writeText(url);
    const original = btn.innerHTML;
    btn.innerHTML = '<i class="bi bi-check2" aria-hidden="true"></i> Link copiado';
    setTimeout(() => (btn.innerHTML = original), 2000);
  } catch {
    window.prompt('Copie o link:', url);
  }
});

// Confirmação antes de enviar formulários marcados com data-cn-confirm (texto vem de atributo, sem montar JS com dados do usuário).
document.addEventListener('submit', (e) => {
  const msg = e.target.dataset?.cnConfirm;
  if (msg && !window.confirm(msg)) e.preventDefault();
});
