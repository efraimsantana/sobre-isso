---
name: CN Endurance
description: Seu treino, do plano à linha de chegada.
colors:
  laranja-cn: "#FD5602"
  laranja-cn-hover: "#FF6A1F"
  laranja-cn-pressed: "#E14C00"
  laranja-cn-texto-claro: "#C2410C"
  preto-cn: "#0A0A0A"
  superficie: "#161616"
  superficie-2: "#1F1F1F"
  borda: "#2A2A2A"
  texto: "#F5F5F5"
  texto-suave: "#A3A3A3"
  sucesso: "#34D27B"
  atencao: "#F5B544"
  perigo: "#F26B6B"
  fundo-claro: "#F5F5F5"
  superficie-clara: "#FFFFFF"
  superficie-2-clara: "#F0F0F0"
  borda-clara: "#E5E5E5"
  texto-suave-claro: "#525252"
  sucesso-claro: "#167C3A"
  atencao-claro: "#B45309"
  perigo-claro: "#DC2626"
  zona-z1: "#94A3B8"
  zona-z2: "#3B82F6"
  zona-z3: "#22C55E"
  zona-z4: "#F59E0B"
  zona-z5: "#EF4444"
  zona-z6: "#BE123C"
  zona-z7: "#7E22CE"
typography:
  display:
    fontFamily: "Saira, Inter, system-ui, sans-serif"
    fontSize: "2.5rem"
    fontWeight: 800
    lineHeight: 1.2
    letterSpacing: "-0.01em"
  titulo-pagina:
    fontFamily: "Saira, Inter, system-ui, sans-serif"
    fontSize: "1.875rem"
    fontWeight: 800
    lineHeight: 1.15
    letterSpacing: "-0.01em"
  titulo-entidade:
    fontFamily: "Saira, Inter, system-ui, sans-serif"
    fontSize: "1.625rem"
    fontWeight: 800
    lineHeight: 1.15
    letterSpacing: "-0.01em"
  headline:
    fontFamily: "Saira, Inter, system-ui, sans-serif"
    fontSize: "1.25rem"
    fontWeight: 700
    lineHeight: 1.2
    letterSpacing: "-0.01em"
  numero-grande:
    fontFamily: "Saira, Inter, system-ui, sans-serif"
    fontSize: "2rem"
    fontWeight: 700
    lineHeight: 1.2
    fontFeature: "tnum"
  metrica:
    fontFamily: "Saira, Inter, system-ui, sans-serif"
    fontSize: "1.25rem"
    fontWeight: 700
    lineHeight: 1.2
    fontFeature: "tnum"
  body:
    fontFamily: "Inter, system-ui, -apple-system, Segoe UI, Roboto, sans-serif"
    fontSize: "1rem"
    fontWeight: 400
    lineHeight: 1.5
  title:
    fontFamily: "Inter, system-ui, -apple-system, Segoe UI, Roboto, sans-serif"
    fontSize: "1rem"
    fontWeight: 600
    lineHeight: 1.5
  meta:
    fontFamily: "Inter, system-ui, -apple-system, Segoe UI, Roboto, sans-serif"
    fontSize: "0.875rem"
    fontWeight: 400
    lineHeight: 1.5
  label:
    fontFamily: "Inter, system-ui, -apple-system, Segoe UI, Roboto, sans-serif"
    fontSize: "0.8rem"
    fontWeight: 600
    lineHeight: 1.5
    letterSpacing: "0.06em"
  chip:
    fontFamily: "Inter, system-ui, -apple-system, Segoe UI, Roboto, sans-serif"
    fontSize: "0.8rem"
    fontWeight: 700
    lineHeight: 1.5
  micro:
    fontFamily: "Inter, system-ui, -apple-system, Segoe UI, Roboto, sans-serif"
    fontSize: "0.75rem"
    fontWeight: 500
    lineHeight: 1.2
rounded:
  xs: "6px"
  sm: "8px"
  md: "12px"
  lg: "16px"
  pill: "999px"
spacing:
  xs: "0.25rem"
  sm: "0.5rem"
  md: "1rem"
  lg: "1.5rem"
  toque: "44px"
  nav-inferior: "64px"
components:
  button-primary:
    backgroundColor: "{colors.laranja-cn}"
    textColor: "{colors.preto-cn}"
    rounded: "{rounded.md}"
    height: "{spacing.toque}"
  button-primary-hover:
    backgroundColor: "{colors.laranja-cn-hover}"
    textColor: "{colors.preto-cn}"
  button-primary-active:
    backgroundColor: "{colors.laranja-cn-pressed}"
    textColor: "{colors.preto-cn}"
  button-outline:
    backgroundColor: "transparent"
    textColor: "{colors.laranja-cn}"
    rounded: "{rounded.md}"
    height: "{spacing.toque}"
  button-outline-hover:
    backgroundColor: "{colors.laranja-cn}"
    textColor: "{colors.preto-cn}"
  card:
    backgroundColor: "{colors.superficie}"
    textColor: "{colors.texto}"
    rounded: "{rounded.md}"
    padding: "1rem"
  input:
    backgroundColor: "{colors.superficie-2}"
    textColor: "{colors.texto}"
    rounded: "{rounded.md}"
    height: "{spacing.toque}"
  nav-inferior:
    backgroundColor: "{colors.superficie}"
    textColor: "{colors.texto-suave}"
    height: "{spacing.nav-inferior}"
  nav-inferior-ativo:
    textColor: "{colors.laranja-cn}"
  chip-zona:
    textColor: "{colors.preto-cn}"
    typography: "{typography.chip}"
    rounded: "{rounded.pill}"
    padding: "0.1rem 0.5rem"
  tag:
    backgroundColor: "transparent"
    textColor: "{colors.texto-suave}"
    rounded: "{rounded.pill}"
    padding: "0.1rem 0.5rem"
---

# Design System: CN Endurance

## Overview

**Creative North Star: "A Planilha de Pista"**

O CN Endurance é o quadro que o treinador leva para a pista, não um painel corporativo. Cada tela responde a uma pergunta prática ("o que eu corro hoje?", "quem precisa de atenção?") com números grandes, zonas rotuladas e o laranja reservado ao que importa agora: o botão principal, o treino do dia, a aba ativa, a barra do gráfico. Tudo o mais fica em preto, grafite e cinza, para que o laranja tenha peso.

A precisão vem dos números. Paces, distâncias e tempos usam Saira em pé, com algarismos tabulares, quadrada como o letreiro do logo; o texto corrido usa Inter, sóbrio. O tema escuro é o padrão porque o app é aberto na rua, cedo ou à noite, e porque é a cor da marca; o claro existe como opção no perfil, com os mesmos papéis.

O sistema rejeita duas direções: o **SaaS genérico** (Bootstrap cru, cartões brancos idênticos, painel corporativo sem assunto) e o **clone de TrainingPeaks** (densidade de ferramenta profissional, gráficos demais, jargão sem tradução). Bootstrap é a base técnica, não a aparência: todo componente passa pelos tokens `--cn-*`.

**Key Characteristics:**
- Escuro por padrão, plano, com profundidade feita por tons de superfície e não por sombras.
- Laranja CN como sinal escasso; texto sobre laranja sempre preto.
- Números em Saira tabular; interface em Inter.
- Zonas e status sempre com rótulo ou ícone, nunca só cor.
- Mobile-first: alvos de 44px, navegação inferior, uma coluna até 960px.

## Colors

Uma paleta quase monocromática de pretos e grafites, com um único acento quente e um conjunto funcional de cores de dado (zonas, tipos, status) que nunca competem com a marca.

### Primary
- **Laranja CN** (#FD5602): botões principais, aba ativa da navegação inferior, barra lateral do treino em destaque (`cn-card-accent`), barras do gráfico de carga, anel de foco, dia de hoje no calendário (a 10% de opacidade). Hover clareia para #FF6A1F; pressionado escurece para #E14C00.
- **Laranja CN para texto no tema claro** (#C2410C): links e texto laranja sobre fundo claro, onde o #FD5602 não passa em contraste.

### Neutral
- **Preto CN** (#0A0A0A): fundo da página no escuro e cor do texto sobre o laranja.
- **Superfície** (#161616) e **Superfície 2** (#1F1F1F): cartões, e dentro deles campos, cartões aninhados e cabeçalhos de lista.
- **Borda** (#2A2A2A): contorno de cartões, divisores de lista, bordas de campo.
- **Texto** (#F5F5F5) e **Texto suave** (#A3A3A3): conteúdo e informação secundária.
- Tema claro: fundo #F5F5F5, superfície #FFFFFF, superfície 2 #F0F0F0, borda #E5E5E5, texto #0A0A0A, texto suave #525252.

### Funcionais
- **Status:** Sucesso (#34D27B; claro #167C3A, 4,6:1 ou mais nas superfícies claras) para treino concluído, Atenção (#F5B544; claro #B45309) para parcial e alertas de carga, Perigo (#F26B6B; claro #DC2626) para não realizado, dor e erros.
- **Zonas:** Z1 #94A3B8, Z2 #3B82F6, Z3 #22C55E, Z4 #F59E0B, Z5 #EF4444; só no ciclismo (7 zonas Coggan), Z6 #BE123C e Z7 #7E22CE. Z4 é âmbar para não se confundir com o laranja da marca.
- **Tipos de treino** (etiqueta do calendário, definidos em `Domain/TiposTreino.cs`): Regenerativo #94A3B8, Rodagem #3B82F6, Longão #8B5CF6, Tempo Run #F59E0B, Intervalado #EF4444, Fartlek #EAB308, Subida #A16207, Prova #FD5602, Fortalecimento #14B8A6, Descanso #525252. Modalidade Fortalecimento, em tons de verde-água/verde/ciano para ser reconhecida de longe: Força #0D9488, Hipertrofia #059669, Resistência muscular #10B981, Potência #84CC16, Core #2DD4BF, Mobilidade #06B6D4, Funcional / Circuito #22C55E, Prevenção #5EEAD4. Modalidade Ciclismo, na família rosa/magenta/fúcsia para ser reconhecida de longe sem colidir com corrida nem com força (sempre com o rótulo ao lado — Rótulo Sempre Rule): Recuperação #F9A8D4, Endurance #EC4899, Longo #BE185D, Tempo #D946EF, Sweet Spot #C026D3, Limiar #DB2777, VO2máx #A21CAF, Sprint / Anaeróbico #F472B6, Prova #E11D48.
- **Modalidades:** Corrida #FD5602, Ciclismo #D946EF (ícone `bi-bicycle`; antes reservada como #3B82F6, que já é a cor de Rodagem), Natação #06B6D4 (reservada para quando for ativada).
- **Tintas de status** (`--cn-success-bg`, `--cn-warning-bg`, `--cn-danger-bg`, `--cn-brand-bg` e as bordas `--cn-*-line`): a cor de status misturada à superfície (14% no escuro, 10% no claro; borda a 45%), sem transparência. Fundo de alertas, badges de status, opção marcada em escolhas segmentadas, item ativo de lista e o dia de hoje no calendário.
- **Texto de erro** (`--cn-danger-text`): igual ao Perigo no escuro; no claro #B91C1C (6,0:1 sobre #F5F5F5), porque #DC2626 fica em 4,4:1 no fundo da página.
- **Borda forte** (`--cn-border-strong`: #3D3D3D; claro #CFCFCF): contorno de controles neutros (botão secundário, opções não marcadas, checkbox).
- **Camada semântica do Bootstrap:** `text-*`, `text-bg-*`, `alert-*`, `*-bg-subtle`, `*-text-emphasis`, validação e listas são remapeados nos status CN em `site.css`. "Info" não tem matiz na paleta e vira neutro; nenhum azul compilado do Bootstrap (#0D6EFD, #86B7FE) deve aparecer em foco, seleção ou estado ativo.

### Named Rules
**The Preto-sobre-Laranja Rule.** Texto sobre o laranja CN é sempre #0A0A0A (6,1:1). Branco sobre laranja não passa no WCAG AA e é proibido.

**The Laranja Escasso Rule.** Numa tela, o laranja marca a ação principal e o estado ativo, e só. Se três coisas estão laranja, nenhuma está. Ação secundária usa o botão neutro; ícone de seção usa texto suave ou a cor de status que ele representa.

**The Rótulo Sempre Rule.** Cor de zona, tipo ou status nunca aparece sozinha: zona leva "Z1…Z5", status leva ✓ ◐ ✕, tipo leva o nome.

## Typography

**Display Font:** Saira (700 e 800, sem itálico), com fallback Inter e system-ui. Quadrada, conversa com o letreiro do logo e dá presença a títulos e números. Em pé de propósito: o itálico deixava números e emojis inclinados e menos legíveis no celular.
**Body Font:** Inter (400 a 700), com fallback system-ui. Neutra e legível em tela pequena.

Ambas são servidas localmente em `wwwroot/fonts` (woff2, latin e latin-ext) para funcionar offline no PWA.

### Hierarchy
Os tamanhos são tokens em `site.css` (`--cn-fs-page`, `--cn-fs-entity`, `--cn-fs-headline`, `--cn-fs-meta`, `--cn-fs-label`, `--cn-fs-micro`); CSS novo usa o token, não um rem solto.

- **Display** (Saira 800, até 2,5rem, responsivo pelo Bootstrap, tracking -0,01em): o `h1` sem classe da página inicial e `.cn-display`. Marcos.
- **Título de página** (Saira 800, 1,875rem fixo, entrelinha 1,15): `h1.h3`. Um passo nítido acima do headline; no celular o `.h3` responsivo do Bootstrap (≈23px) quase empatava com os títulos de seção (20px).
- **Título de entidade** (Saira 800, 1,625rem, entrelinha 1,15): `h1.h4`, o nome ao lado do avatar (perfil, atleta, treinador).
- **Nome do treino** (Saira 700, 1,25rem, entrelinha 1,2): `.cn-nome-treino`, no detalhe, no registro e no cartão de hoje. É texto livre e costuma ser longo ("Semana 1 - 3. Quarta - Fortalecimento Inferiores"); no tamanho e peso de entidade virava um bloco de quatro linhas.
- **Headline** (Saira 700, 1,25rem): títulos de cartão e de seção (`h2.h5`, `h3.h5`). O 800 fica só no `h1`; em `h2`/`h3` o Saira largo pesava demais no celular.
- **Número grande** (Saira 700, 2rem, tabular): `.cn-big-num`, o número herói de um cartão ("8,0 km", "4:35/km").
- **Métrica** (Saira 700, 1,25rem, tabular): valores de execução (`.cn-fb-metric .val`), sob um rótulo em caixa-alta de 0,75rem. Complemento em palavra ("Difícil" ao lado do RPE) vai em `.cn-fb-metric-txt`, Inter meta, não Saira.
- **Title** (Inter 600, 1rem): nome de item em listas, rótulo de passo do treino, botões, `<legend>` de grupo de campos (o 1,5rem do Reboot é anulado no `site.css`).
- **Body** (Inter 400, 1rem, altura de linha 1,5): texto de interface e comentários.
- **Meta** (Inter 400, 0,875rem): `small`/`.small`, texto secundário e de ajuda.
- **Label** (Inter 600, 0,8rem, caixa-alta, tracking 0,06em, texto suave): `.cn-section-title` e `.cn-fb-metric .lbl`, cabeçalhos de seção (inclusive "Dados"/"Grupos" dentro de cartão), mesmo quando o elemento é um `h2` (não herda o Saira dos títulos).
- **Micro** (Inter 500, 0,75rem, piso da escala): rótulos da navegação inferior, contador de notificações, prioridade de prova, eixo dos gráficos, grade do editor de planos. Nada abaixo disso.
- **Quebra de linha:** títulos e `legend` com `text-wrap: balance`; parágrafos, itens de lista e `small` com `text-wrap: pretty`.
- **Datas por extenso** ("Terça-feira, 15 de dezembro"): só a primeira letra em maiúscula, com `.cn-cap`; nunca `text-capitalize`, que gera "15 De Dezembro".

### Named Rules
**The Número Tabular Rule.** Todo pace, tempo, distância ou contagem usa `font-variant-numeric: tabular-nums` (`.cn-num`, `.cn-pace`), para os valores alinharem em coluna.

**The Saira com Propósito Rule.** Saira é para títulos e números, sempre em pé (nunca `font-style: italic`); nunca para parágrafos, rótulos de campo ou texto de botão comum.

## Layout

Mobile-first em uma coluna. A área principal (`.cn-main`) tem 1rem de respiro lateral, largura máxima de 960px centralizada, e reserva embaixo a altura da navegação inferior (64px) mais 1,5rem e a área segura do aparelho. Telas de autenticação estreitam para 440px.

O ritmo vertical segue a escala do Bootstrap (0,25 / 0,5 / 1 / 1,5rem); cartões empilham com `mb-3` (1rem). Quebras observadas: 768px (grade do plano vira 7 colunas, calendário ganha mais respiro) e 992px (desktop: a navegação inferior sobe para a barra superior como abas, a barra alinha logo e ações à coluna de 960px, o painel do treinador passa a duas colunas e o registro de treino põe a prescrição fixa à esquerda do formulário). Abaixo de 360px, grupos de botões segmentados escondem o ícone e mostram só o texto. A barra superior é fixa no topo, translúcida com desfoque, respeitando `safe-area-inset-top`.

Densidade moderada: listas com 0,75rem por item e divisor de 1px; formulários com campos em largura total e botões largos (`.btn-wide`).

## Elevation & Depth

O sistema é plano. Não há sombras de elevação; a profundidade vem de três tons empilhados (fundo #0A0A0A → superfície #161616 → superfície 2 #1F1F1F) e de bordas de 1px.

**Shadow Vocabulary:**
- `0 0 0 .2rem rgba(253, 86, 2, .35)`: anel de foco de campos e botões.
- `0 0 0 2px #FD5602`: contorno de uma prova no calendário em grade.
- `0 0 0 1px rgba(0,0,0,.35)`: aro do ponto de cor do treinador, para separá-lo de fundos coloridos.
- `backdrop-filter: blur(8px)` sobre fundo a 92%: só a barra superior.

**The Tom antes de Sombra Rule.** Para destacar uma camada, suba um tom de superfície ou use a borda; não adicione `box-shadow` de elevação.

## Shapes

Cantos suaves e consistentes: 12px em cartões, botões, campos, fotos e QR code; 16px na navegação inferior flutuante do desktop; 8px em células da grade do plano e botões do calendário; 6px em eventos do calendário e itens do plano; pílula (999px) em chips de zona e tags.

Destaque por **barra lateral de 4px** à esquerda: laranja CN no treino em destaque e nas repetições do editor de passos, âmbar ou vermelho nos alertas de carga, a cor do tipo (`.cn-tipo-bar` com `style="--cn-tipo: …"`) em cartões de treino, itens do plano e cabeçalho do detalhe. Passos aninhados do treino usam uma linha de 2px laranja.

O único ornamento é a **faixa diagonal** (`.cn-stripes`, listras a -60° em laranja), inspirada nos traços de velocidade do logo, para cabeçalhos e login, com moderação.

## Components

### Buttons
Largos, firmes, legíveis com o polegar.
- **Primário** (`.btn-primary`): fundo laranja CN, texto preto, peso 600, cantos de 12px, altura mínima de 44px. Hover #FF6A1F, pressionado #E14C00; desabilitado mantém as cores com a opacidade do Bootstrap.
- **Contorno** (`.btn-outline-primary`): borda laranja, texto laranja (claro: #C2410C); no hover enche de laranja com texto preto.
- **Secundário** (`.btn-outline-secondary`): ações neutras (cancelar, filtros, trocar foto, marcar como lida, resolver alerta), texto do corpo e borda forte. **Perigo** (`.btn-outline-danger`): excluir, encerrar vínculo, em `--cn-danger-text` com borda de tinta.
- **Escolha segmentada** (`.btn-check` + `.btn-outline-primary`: unidade, tema, origem; ou links num grupo `.cn-seg` com `.active`/`aria-current`: período da carga, filtro de grupo, modo Atleta/Treinador): opções neutras; a marcada ganha tinta laranja, borda laranja e texto laranja. Assim a escolha não compete com o botão primário da tela.
- **Só ícone** (`.cn-btn-icone`): quadrado de 44px, sempre com `title` e texto para leitor de tela. Em 320px, os grupos segmentados escondem o ícone, mas os botões só-ícone o mantêm.
- **Alvo de toque:** todo controle tem 44px de altura. Link de texto solto (`.cn-alvo`) e `summary` ganham o respiro como padding com margem negativa, sem mudar o layout; itens de lista clicáveis têm altura mínima de 44px. Links no meio de uma frase ficam fora da regra.
- **Alinhamento:** todo `.btn` é `inline-flex` centralizado com 0,375rem entre ícone e texto, para o rótulo não grudar no topo da altura mínima de 44px.
- **Foco:** anel laranja a 35% em botões e campos; links e `summary` ganham contorno laranja de 2px (no claro, o laranja de texto). A página tem `scroll-padding` do tamanho das barras fixas, para o foco por teclado nunca parar escondido sob elas.

### Cards
A unidade de conteúdo: fundo de superfície, borda de 1px, cantos de 12px, corpo com 1rem de respiro. A variante **destaque** (`.cn-card-accent`) leva a barra lateral laranja de 4px e marca o treino do dia ou o item que pede ação.

### Inputs
Campos em superfície 2, borda de 1px, cantos de 12px, altura mínima de 44px. No foco, a borda vira laranja com o anel de 0,2rem. Checkbox e rádio marcados ficam laranja. Grupos de escolha (RPE de 0 a 10, sensação por emoji) usam botões `btn-check` em grade que, marcados, enchem de laranja com texto preto.

### Navigation
- **Barra superior:** monograma CN (32px) à esquerda; seletor de modo Atleta/Treinador e sair à direita.
- **Navegação inferior (celular e tablet):** 5 itens em grade (Hoje · Calendário · Registrar ou Atletas · Notificações · Perfil), ícone Bootstrap Icons de 1,35rem sobre rótulo Micro (0,75rem); as colunas crescem até o rótulo caber (`minmax(min-content, 1fr)`), então "Notificações" não encosta no vizinho em 320px. Inativo em texto suave; ativo em laranja, com o ícone ativo declarado por item (nem todo ícone tem versão `-fill`) e `aria-current="page"`. Foco com contorno laranja de 2px por dentro.
- **Abas no topo (desktop, ≥992px):** o mesmo elemento de navegação, centralizado na barra superior, com ícone e rótulo Meta lado a lado; ativo em laranja com sublinhado de 2px no pé da barra. No HTML a navegação vem antes do `<main>`.

### Chips e tags
- **Chip de zona** (`.cn-zone`): pílula com o texto "Z1…Z5" em negrito 0,8rem sobre a cor da zona; texto preto em todas (Z2 5,4:1, Z5 5,3:1; branco ficava em 3,7:1).
- **Tag** (`.cn-tag`): pílula com contorno de 1px e texto suave de 0,75rem, para foco do vínculo, grupo e metadados.
- **Chip de tipo de treino** (`.cn-tipo-chip`, no formulário de treino): pílula de 44px com bolinha de 0,65rem na cor do tipo (a mesma da etiqueta do calendário) e o rótulo ao lado; é um `btn-check`, então a marcada ganha a tinta laranja da escolha segmentada. Aparecem só os tipos da modalidade escolhida logo acima (escolha segmentada `.cn-seg-igual`, opções de mesma largura, rótulo curto "Força" para Fortalecimento).

### Signature: estrutura do treino
A lista de passos (`_WorkoutStructure`) é o coração do app: cada passo tem rótulo em peso 600, duração alinhada à direita, e abaixo o alvo resolvido (chip de zona + pace/FC do atleta) em texto suave de 0,9rem. Repetições aninham com recuo e linha laranja de 2px. O editor equivalente (`.cn-step-edit`) usa caixas em superfície 2 com cantos de 12px, e as repetições ganham a barra laranja de 4px.

### Signature: calendário
FullCalendar tematizado pelos tokens: fundo de superfície com cantos de 12px, título do mês em Saira 800 (só a primeira letra em maiúscula: "Dezembro de 2026"), hoje em tinta laranja, botões de 44px e a vista ativa (Mês/Semana/Lista) como escolha segmentada, em tinta laranja. Provas e metas são repintadas pelos tokens do tema (`.cn-fc-prova-alvo`, `.cn-fc-meta`). Eventos com a cor do tipo, cantos de 6px, ícone de status (✓ ◐ ✕) e ponto da cor do treinador. Treinos de outro treinador aparecem esmaecidos e hachurados (somente leitura). No celular usa a lista semanal, sem coluna de horário e com o texto quebrando em vez de vazar; na lista não há o ponto do FullCalendar: abaixo do título vem uma etiqueta-pílula com o nome do tipo na cor dele (`.cn-fc-tipo`), depois a estimativa e o treinador com o ponto da cor dele ao lado do nome. O cabeçalho de cada dia na lista é um marco: dia da semana e data em Saira 700 (1,125rem, data em texto suave), faixa em superfície 2 com borda inferior forte e respiro na cor do fundo entre os dias; hoje ganha tinta laranja, borda laranja e a etiqueta "Hoje".

### Outros recorrentes
- **Métricas** (`.cn-fb-metrics`): grade automática de blocos com rótulo em caixa-alta e valor em Saira.
- **Conversa** (`.cn-fb-chat`): balões de 12px em superfície 2; os próprios em laranja misturado a 18% com a superfície, alinhados à direita.
- **Fotos** (`.cn-fb-photos`): grade quadrada de 96px mínimos, cantos de 12px.
- **Gráfico de carga:** SVG com barras em laranja CN (a semana atual em laranja a 65%), planejado em contorno tracejado de texto suave. O viewBox tem largura fixa (408) em qualquer período, para o eixo ficar legível; no máximo ~7 datas no eixo e, sem dados no período, uma frase no lugar do máximo.
- **Alerta de carga:** cartão com barra lateral de 4px em âmbar (atenção) ou vermelho (dor).
- **Alertas** (`.alert-*`): fundo em tinta de status, borda da mesma cor, texto do corpo; o ícone inicial leva a cor do status.
- **Toast** (`.cn-toast`, região `#cn-toasts` do `_Layout`, `window.cnToast(msg, 'sucesso'|'erro')`): confirmação curta depois de uma ação ("Treino registrado! Seu treinador vai ver em breve.") e falha de rede ("Sem conexão. Tente de novo."). Plano, em tinta de status com borda da mesma cor e ícone colorido (✓ ou ⚠), texto Meta, botão de fechar de 44px, sem sombra. No celular fica logo acima da navegação inferior; no desktop, no pé da tela. Sucesso some em ~4,5 s, erro em ~7 s (pausa com toque, mouse ou foco); a região é `aria-live="polite"` e o erro entra com `role="alert"`. Mensagem de sucesso do `TempData` (`_StatusMessage`) vira toast; erro continua como alerta na página, porque pede leitura. Em resposta htmx, o servidor usa `Response.Toast("…")` (evento `cn:toast` no `HX-Trigger`).
- **Aviso de offline** (`.cn-offline`, região `#cn-offline` na barra superior, `js/pwa.js` + `css/pwa.css`): faixa discreta e persistente "Você está offline — mostrando dados salvos.", numa linha própria abaixo do logo, fixa com a barra. Tinta de atenção vazando até as bordas da tela, ícone `bi-wifi-off` em âmbar (nunca só cor), texto do corpo em Meta, centralizada; sem botão de fechar (some sozinha quando a conexão volta, e aí entra o toast de sucesso "Conexão de volta."). A região fica vazia (escondida) com rede e é `role="status"`, então o leitor de tela anuncia quando o texto entra. Aparece também nas páginas servidas do cache do `sw.js` (Hoje, Calendário, página Offline).
- **Puxar para atualizar** (`.cn-ptr-ind`, `js/pwa.js`): só em Hoje e Calendário com o app instalado. Círculo neutro de 40px (superfície 2, borda forte, seta em texto suave) que sai de baixo da barra superior e desce com o dedo, com resistência; passou do ponto, a seta vira para cima e ganha a cor do texto; solto, vira spinner até a página recarregar. Sem laranja (não é ação principal). Volta deslizando em 180 ms; com movimento reduzido some na hora e o spinner fica mais lento.
- **Requisição em andamento** (`.cn-carregando`, `site.js`): enquanto um POST comum ou uma requisição htmx corre, os botões de envio do formulário ficam desabilitados e o tocado troca o ícone por um spinner na cor do texto, mantendo a cor cheia (`aria-busy`); `data-cn-carregando-texto="Salvando…"` troca o rótulo nos envios longos. Nenhuma página precisa marcar nada; `data-cn-sem-carregando` exclui um formulário.
- **Notificações:** a não lida sobe para superfície 2 com borda forte, título em negrito e um ponto laranja de 8px (com "Não lida" para leitor de tela); a lida recua para o fundo e texto suave. O ícone só ganha cor quando o tipo tem sentido de status (alerta de carga em âmbar; treino registrado e vínculo aceito em verde).
- **Painel do treinador:** ícones de seção em texto suave; o de alertas vira âmbar quando há alerta aberto. Nenhum ícone de seção usa o laranja.
- **Página inicial pública** (`Pages/Index.cshtml`, `css/inicio.css`): logo sozinha, no mesmo tamanho da tela de login (até 240px), título Display, um único botão laranja ("Criar conta"). O app é mostrado por prints reais (WebP em `img/inicio`, cantos de 12px), nunca por depoimentos ou números inventados. O circuito treino → registro → avaliação usa passos numerados em círculos neutros (superfície 2, borda forte, número em Saira) ligados por uma linha de 2px em borda forte. O botão "Instalar" é secundário e só aparece quando há instalação possível (`js/instalar.js`).
- **Voltar** (`.cn-voltar`): chevron e texto Meta em cinza suave, nunca laranja, com 44px de toque sem empurrar o título. Subpáginas do atleta (treinos, zonas, carga, calendário, provas) voltam para a ficha do atleta e se chamam "Seção de Nome".
- **Ícone de ação repetida** (`.cn-icone-toque`): o "+" de cada dia e afins ficam em cinza suave com 44px de toque; repetidos numa lista, não usam o laranja.

### Movimento
Curto e funcional, nunca decorativo: 150–200 ms, `ease-out` na entrada. Conteúdo trocado pelo htmx entra com fade de 180 ms (`.cn-entrando`); o toast sobe 6px ao entrar e desbota ao sair. Com `prefers-reduced-motion: reduce` nada anima (troca seca), exceto o spinner, que só fica mais lento por ser o único sinal de espera.

- **Realce de item novo ou alterado** (`.cn-realce`): o fundo do item acende numa tinta e apaga em ~1 s (seco ao acender, ~0,6 s para sumir; um realce de 200 ms não seria visto). Laranja a baixa opacidade por padrão (some sozinho, então não fere o Laranja Escasso); `.cn-realce-sucesso` usa a tinta verde. Sem sombra nem borda, opaco (misturado à superfície). Usos: comentário enviado, atleta entrando/saindo do grupo, treino adicionado ao plano, solicitação de treinador decidida (verde se aprovada), treino remarcado no calendário. Como marcar: `data-cn-chave="…"` única nos itens de lista (depois de uma troca do htmx, chave que não estava na tela realça; para "alterado", a chave muda junto); `data-cn-realce` (ou `="sucesso"`) num elemento que deve realçar sempre que chega pelo htmx; `window.cnRealce(el)` no JS próprio.
- **Abrir/fechar de `<details>`**: o conteúdo cresce e aparece em 180 ms (`::details-content` + `interpolate-size`). Só onde o navegador suporta: no Safari só desbota; sem suporte, abre seco.
- **Entre páginas** (View Transitions, `@view-transition { navigation: auto }`): fade cruzado de 160 ms; a barra superior e a navegação ficam paradas (grupos próprios, sem animação). Navegador sem suporte troca seco. As trocas do htmx não usam View Transition: já têm o `.cn-entrando`, e a transição travaria o toque durante a troca.

## Do's and Don'ts

### Do:
- **Do** usar os tokens `--cn-*` (ou as variáveis do Bootstrap já mapeadas neles) em todo CSS novo; nunca hex solto fora de `site.css`.
- **Do** manter texto preto (#0A0A0A) sobre o laranja CN e #C2410C para laranja como texto no tema claro.
- **Do** garantir altura mínima de 44px em botões, campos e itens tocáveis (`--cn-touch`).
- **Do** escrever números de treino em `.cn-num`/`.cn-pace` (tabular) e destacá-los com Saira quando forem o dado principal.
- **Do** acompanhar toda cor de zona, tipo ou status com rótulo ou ícone.
- **Do** criar profundidade com os tons de superfície e a borda de 1px; destacar com a barra lateral de 4px.
- **Do** testar cada tela nos dois temas (escuro padrão, claro opcional).

### Don't:
- **Don't** colocar texto branco sobre o laranja CN.
- **Don't** usar laranja em mais de uma ação principal por tela, nem como cor de fundo de seções inteiras.
- **Don't** deixar componentes com a aparência padrão do Bootstrap (azul, cartões brancos genéricos): é o "SaaS genérico" que o sistema rejeita.
- **Don't** empilhar gráficos, tabelas densas e jargão sem tradução: o app não é um clone de TrainingPeaks; cada tela responde a uma pergunta.
- **Don't** adicionar sombras de elevação, gradientes decorativos ou glassmorphism além da barra superior.
- **Don't** usar Saira em parágrafos, rótulos de campo ou texto corrido.
- **Don't** usar o âmbar de Z4 e o laranja CN como se fossem a mesma cor, nem mostrar ícones de uma modalidade (natação, ciclismo) como funcionalidade enquanto ela não estiver habilitada em `Modalidades:Habilitadas`.
