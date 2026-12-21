# Melhorias de interface (backlog)

Levantamento de dez/2026 sobre o que falta para a interface ficar mais acabada. O design system (`DESIGN.md`) já
está maduro (tokens, contraste AA, alvos de 44px, temas escuro/claro); o que falta é **feedback, movimento e
acabamento**. Itens em ordem de impacto. Marque o status ao avançar.

Legenda: `[ ]` pendente · `[~]` em andamento · `[x]` feito

---

## 1. Feedback de carregamento e ação `[x]`

> Entregue na **0.7.0** (branch `ui-feedback-htmx`, mesclada no `master`). Detalhes em `DESIGN.md` e
> `docs/ARQUITETURA.md`. Helper htmx: `Response.Toast(...)` (`Infrastructure/Toasts.cs`); excluir um formulário
> do travamento: `data-cn-sem-carregando`. Pendente: conferir com rede lenta real e falha de rede do htmx.

**Problema:** nenhuma página usa `hx-indicator`/`hx-disabled-elt` e o CSS não tem `.htmx-request` nem transições.
Com rede ruim o botão não dá retorno visual e o usuário toca de novo (envio duplo). Fere o princípio "Funcionar na rua".

- [x] Botões/formulários em andamento ficam desabilitados com spinner — solução central em `wwwroot/js/site.js`,
      valendo também para POSTs comuns (não htmx).
- [x] Prioridades: "Registrar treino" com fotos (`feedback-register.js`), ações do calendário (`calendar.js`),
      prescrição em lote.
- [x] Toast de confirmação no tom da marca ("Treino registrado! Seu treinador vai ver em breve.") no `_Layout`,
      acionado por `TempData` (redirect) e pelo cabeçalho `HX-Trigger` (htmx), com `aria-live`.
- [x] Toast de erro em falha de requisição htmx (`htmx:responseError` / `htmx:sendError`): "Sem conexão. Tente de novo."
- [x] Subir versão (MINOR) e `CHANGELOG.md`.

## 2. Movimento sutil `[x]`

> Concluído na branch `ui-movimento` (versão sobe junto com o resto, no `master`). Tudo em `wwwroot/css/site.css`
> e `wwwroot/js/site.js`; detalhes em `DESIGN.md` › Movimento. Pendente: conferir em aparelho real (Android Chrome
> e iPhone Safari, onde só o fade dos detalhes e a View Transition do Safari 18.2+ valem).

- [x] Transições curtas (150–180ms) no conteúdo trocado pelo htmx e no toast (0.7.0).
- [x] Realce de item novo e abrir/fechar de detalhes.
      → `.cn-realce` (tinta de laranja ou verde que some em ~1 s) por `data-cn-chave`/`data-cn-realce`/`cnRealce`:
      comentário enviado, membro do grupo, item do plano, solicitação decidida, treino remarcado no calendário.
      `<details>` abre e fecha em 180 ms via `::details-content` (sem suporte, abre seco). Não há colapso do
      Bootstrap nas páginas.
- [x] `prefers-reduced-motion` desligando as animações (0.7.0; vale para tudo acima).
- [x] View Transitions API entre páginas: `@view-transition { navigation: auto }`, fade de 160 ms com barra
      superior e navegação paradas. Nas trocas do htmx, não (já têm o fade próprio e a transição travaria o toque).

## 3. Tela "Hoje" do atleta `[x]`

> Feito na branch `ui-tela-hoje` (entra na próxima versão; ver `CHANGELOG.md` › Não lançado). Regra pura do resumo
> em `Features/Calendar/ResumoSemana.cs` (`ResumoSemanaRegras`, testada em `ResumoSemanaTests`); CSS em
> `wwwroot/css/calendar.css`. Ordem da tela: treino de hoje → semana → prova → próximos.

Arquivo: `BackEnd/src/CnEndurance.Web/Pages/Calendar/Today.cshtml`.

- [x] **Laranja em excesso** (quebra a regra "Laranja Escasso" do `DESIGN.md`): número do card de prova
      (`text-brand`), "Adicionar treino" (`btn-outline-primary`) e "Registrar treino" (`btn-primary`) juntos.
      "Adicionar treino" deve virar botão neutro (`btn-outline-secondary`) ou só-ícone (`.cn-btn-icone`).
      → "+" neutro só-ícone; cartão de prova sem laranja (número e bandeira em texto/cinza, sem barra laranja).
- [x] **Resumo da semana**: "3 de 5 treinos · 24/40 km" em barra simples, sem virar painel de TrainingPeaks.
      → semana seg–dom no fuso de Brasília; descanso não conta; parcial conta como feito; planejado = estimativa
      nas zonas do atleta; barra verde (status concluído) com o texto ao lado.
- [x] **Estados vazios úteis**: em vez de só texto cinza, mostrar o próximo treino, atalho para o calendário,
      contagem para a prova.
      → sem treino hoje: próximo treino (mesmo além de 7 dias) + "Calendário" e "Adicionar treino"; sem prova:
      convite para cadastrar em Provas e ver a contagem.

## 4. Página inicial pública `[x]`

> Feito na branch `ui-inicio-pwa` (versão sobe junto com o resto, no `master`). Página em `Pages/Index.cshtml`,
> estilo em `wwwroot/css/inicio.css`, botão em `wwwroot/js/instalar.js`. Prints em `wwwroot/img/inicio/*.webp`,
> capturados do app rodando com os dados de dev (atleta/treinador do `DevSeeder`), viewport 390×844 @2x, WebP
> sem perdas. Para atualizar, capture de novo nas mesmas telas (`/registrar/{id}`, `/treinos/{id}/execucao`) e
> mantenha os nomes. Pendente: conferir a instalação em aparelho real (Android Chrome e iPhone Safari).

- [x] Mostrar o que o app faz com prints reais (treino por zona resolvido no pace do atleta; circuito
      treino → registro → avaliação), usando a faixa `.cn-stripes`. **Não fabricar** depoimentos nem números
      (`PRODUCT.md` › Evidence on Hand).
- [x] Botão "Instalar" de verdade (`beforeinstallprompt` no Android; guia visual no iOS) no lugar do texto fixo.
      Sem JavaScript ou em navegador sem instalação, ficam as instruções manuais; com o app já instalado, a seção some.

## 5. Experiência de PWA `[x]`

> Aviso de offline e puxar para atualizar feitos na branch `ui-pwa-offline` (entra na próxima versão; ver
> `CHANGELOG.md` › Não lançado). Código em `wwwroot/js/pwa.js` e `wwwroot/css/pwa.css`; no `_Layout`, só os
> `<link>`/`<script>` e a região `#cn-offline` dentro da barra superior. Testes: `Integration/PwaOfflineTests`
> e o E2E `PwaOfflineTests` (rede desligada pelo Playwright; gesto com toques via CDP e `navigator.standalone`
> simulado). Pendente: conferir em aparelho real (Android Chrome e iPhone Safari instalados), com rede ruim de
> verdade e com leitor de tela.

Arquivo: `BackEnd/src/CnEndurance.Web/wwwroot/manifest.webmanifest` e `wwwroot/sw.js`.

- [x] `shortcuts` no manifest (Hoje, Registrar) ao segurar o ícone (branch `ui-inicio-pwa`).
- [x] `screenshots` no manifest (instalação mais rica no Android): duas capturas `narrow` em
      `wwwroot/img/inicio/tela-*.webp`. Sem captura `wide` (instalação rica no desktop) por enquanto.
- [x] Aviso de offline ("Você está offline — mostrando dados salvos."): faixa na barra superior, `aria-live`,
      ligada pelos eventos `online`/`offline`, por falha de rede do htmx e pelas respostas que o `sw.js` serve do
      cache (marcadas com `X-CN-Do-Cache` e `data-cn-do-cache` no `<html>`, porque `navigator.onLine` mente no
      Wi-Fi sem internet). Some quando uma sonda em `/health` responde, com o toast "Conexão de volta.".
- [x] Pull-to-refresh em Hoje e Calendário, só com o app instalado (`display-mode: standalone`), onde não há o
      gesto nativo: puxar no topo recarrega a página. Não começa em treino arrastável do FullCalendar, campo ou
      modal; `overscroll-behavior-y: contain` só nesse modo.
- [x] `sw.js` (`cn-v3`): `pwa.js`/`pwa.css` no precache; GETs de dados feitos de dentro de Hoje/Calendário
      (eventos do FullCalendar, detalhe via htmx) passam a ser network-first num cache próprio (`cn-dados`, limpo
      no logout como `cn-pages`) — antes o Calendário offline abria sem treinos.

Na branch `ui-inicio-pwa` o `sw.js` não mudou: os arquivos da página inicial entram no cache sob demanda pela regra
de assets (cache-first), e a página inicial não faz parte das páginas offline.

## 6. Acessibilidade e acabamento `[~]`

- [ ] Auditoria de acessibilidade WCAG 2.1 AA (pendência em `docs/ARQUITETURA.md` e `PRODUCT.md`).
- [x] E2E também no WebKit, o motor do Safari (`CN_E2E_BROWSER=webkit`, ver o README do E2E): os 4 E2E passam nos
      dois motores e o visual da tela Hoje confere. Limites: o cache offline só é conferido no Chromium (a rede desligada
      do Playwright no WebKit barra o service worker) e o WebKit do Windows não é o Safari do iOS.
- [ ] Testes em aparelhos reais: Android Chrome e iPhone Safari (PWA instalado, Web Push, área segura, offline de
      verdade, puxar para atualizar, View Transitions).
- [ ] Observação: o Chromium registra no console `InvalidStateError: Transition was aborted… ViewTransition opt-in
      disabled` quando descarta uma View Transition entre páginas. A página abre normal; só ruído no console.
- [ ] Estados vazios de tela inteira com ícone grande ou ilustração da marca em vez de uma linha de texto.

---

**Ordem sugerida:** 1 → 3 → 2 → 5 → 4 → 6. Cada item que muda o sistema termina com subida de versão
(ver `CLAUDE.md` › Versão).
