# Plano — Integração com Strava e exportação do treino prescrito

> Status: **proposta** (pesquisa de 15/12/2026). Detalha a Fase 7 do `PLANO.md` ("Integração com Strava" e "Exportar treino para relógio").
> Fontes ao final. Trechos de termos de uso foram lidos nas páginas oficiais em 15/12/2026; os termos mudam, então confira de novo antes de implementar.

## 1. Resumo (o que dá e o que não dá)

| Objetivo | Viável? | Como |
|---|---|---|
| **Baixar treinos (atividades) do Strava** para preencher a execução | **Sim, tecnicamente.** Mas há **restrições contratuais sérias** para mostrar esses dados ao treinador (ver §2). | OAuth 2.0 + webhook de atividades + `GET /activities/{id}`. |
| **Mandar o treino prescrito para o Strava** | **Não.** A API do Strava não tem endpoint de treino planejado/estruturado nem envia nada ao relógio. Só cria atividades **já realizadas** (upload de arquivo ou atividade manual). | — |
| **Levar o treino prescrito para o relógio** (o objetivo real) | **Sim**, por outros caminhos. | (1) baixar arquivo **`.FIT` de treino** gerado pelo app; (2) depois, **Garmin Training API** (envia ao calendário do Garmin Connect e sincroniza com o relógio). |

Recomendação: fazer em três etapas independentes, nesta ordem:
1. **Exportar `.FIT` do treino prescrito** (sem dependência de terceiros, sem risco contratual, valor imediato para quem usa Garmin/COROS/Wahoo etc.).
2. **Importação do Strava** — **só depois** de resolver por escrito com o Strava a questão do §2.1 (treinador ver dados do atleta).
3. **Garmin Training API** (e, em paralelo, avaliar a Garmin Activity API como alternativa ao Strava para importar).

---

## 2. Riscos e bloqueios do Strava (resolver ANTES de codar)

O Strava publicou um novo **API Agreement** e **API Policy** em vigor desde **01/06/2026**. Pontos que afetam diretamente o CN Endurance:

### 2.1 Mostrar dados do atleta ao treinador (bloqueador)
- Policy §2.3: *"Strava Data provided by a specific Strava user may be displayed or disclosed in your Developer Application only to that user. You may not display or disclose Strava Data related to other users, even if such data is publicly viewable."*
- Agreement §5.13: proíbe dar a outra pessoa acesso aos dados de um usuário *"without the prior express consent of that user"* — sugere que **com consentimento expresso** pode ser aceitável, mas a §2.3 não traz essa exceção.
- Policy §6.1 começa com *"Unless your Developer Application has an athlete capacity of 9,999 or less…"*, o que pode indicar regra diferente para apps pequenos — **texto ambíguo**.
- Em 2024 o Strava declarou publicamente que plataformas de treinamento continuavam permitidas, mas isso é anterior aos termos de 2026.

**E se o próprio atleta conectar e puxar?** Não muda o quadro. O OAuth do atleta autoriza o **app a ler** os dados dele, e isso é obrigatório em qualquer cenário. A §2.3 trata de outra coisa: **para quem o app mostra** esses dados. Ela não abre exceção para o caso de o titular ter iniciado a importação, e um número que veio da API continua sendo Strava Data, mesmo que o atleta confirme no formulário. O consentimento do atleta conta a favor (a §5.13 o menciona), mas não está claro se basta. O cenário realmente fora dos termos da API é o atleta **baixar o arquivo da atividade** (no Strava, no Garmin Connect ou no relógio) e **enviar o arquivo** ao app (ver §7), porque aí o app não usa a API do Strava.

O valor da integração para o produto é justamente o **treinador ver a execução**. Portanto:
- **Ação 0:** escrever para `developers@strava.com` (Policy §3.2 trata exceções por esse canal) descrevendo o caso: plataforma de treinamento, vínculo treinador–atleta com consentimento explícito do atleta, dados exibidos só ao treinador vinculado, revogáveis a qualquer momento. Pedir a resposta **por escrito**.
- Sem resposta positiva, a importação só pode alimentar telas **do próprio atleta** — o que tira quase todo o valor. Nesse caso, priorizar a alternativa da §7 (Garmin Activity API / upload de arquivo pelo atleta).

### 2.2 Armazenamento
- Policy §6.2: não reter Strava Data em cache por **mais de 7 dias**; §5.5 proíbe "Persistent Index".
- Policy §6.3: exclusões feitas no Strava devem ser refletidas em **48 h**.
- Policy §7.4: apagar os dados em **30 dias** após revogação, exclusão da conta ou pedido do usuário; §2.5 pede confirmação escrita da exclusão quando solicitada.

Gravar distância/tempo/FC em `WorkoutExecution` indefinidamente pode conflitar com a §6.2. **Incluir na pergunta ao Strava** se valores resumidos (distância, duração, FC média) **confirmados pelo atleta** e gravados na execução dele podem ser mantidos. Desenho proposto para reduzir o risco: guardar só o mínimo (resumo + id da atividade), nunca streams/GPS, e apagar/anonimizar quando houver revogação ou exclusão.

### 2.3 Acesso, custo e capacidade
- Criar o app exige **assinatura Strava** do desenvolvedor; no Standard Tier o Strava pode exigir assinatura também de "specified end users" (Policy §3.3) — confirmar se isso atinge os atletas.
- Capacidade: app novo nasce com **1 atleta** ("Single Player Mode"); upgrade self-service para **10**; acima disso, **revisão** do Strava (a critério deles, sem prazo garantido). Planejar o piloto com até 10 atletas.
- Rate limit padrão: **200 req/15 min e 2.000/dia** no total; **100 req/15 min e 1.000/dia** de leitura (com capacidade 10: leitura 200/2.000, total 400/4.000). Janelas reiniciam em :00/:15/:30/:45 e o diário à meia-noite UTC; estouro → HTTP 429. Headers `X-RateLimit-*` e `X-ReadRateLimit-*`.

### 2.4 Outras regras
- **Cobrança (§5.8):** não se pode cobrar do usuário pelo acesso à API do Strava. A monetização (Fase 7) deve cobrar pelo serviço de treinamento, nunca por "sincronizar com Strava".
- **IA (§5.3):** proibido usar dados do Strava em qualquer aplicação de IA (inclusive RAG, embeddings, contexto de LLM). Se um dia houver recurso de IA no app, os dados com `FonteDados = Strava` ficam de fora.
- **Marca:** botão oficial "Connect with Strava" e link "View on Strava" conforme as Brand Guidelines; não usar a marca no nome/logo do app.
- **URL base muda:** de `https://www.strava.com/api/v3` para `https://api-v3.strava.com` a partir de **04/01/2027** → deixar configurável.
- **Revogação:** usar `POST https://www.strava.com/oauth/revoke` (o antigo `/oauth/deauthorize` deixa de valer em 01/06/2027).

---

## 3. Parte A — Exportar o treino prescrito como `.FIT` (fazer primeiro)

### 3.1 Funcionalidade
- No detalhe do treino (atleta) e em `/hoje`: botão **"Baixar para o relógio (.FIT)"**.
- Rota: `GET /treinos/{id}/fit` → arquivo `cn-<data>-<nome>.fit`.
- Autorização: só o **atleta dono** e o **treinador que prescreveu** (`WorkoutOperations`); caso contrário **404**.
- Página de ajuda curta: como copiar para o Garmin (USB → pasta `GARMIN/NewFiles`) e outros relógios. Validar em aparelhos reais quais marcas importam o arquivo por qual caminho (Garmin, COROS, Wahoo, Suunto) antes de prometer na UI.

### 3.2 Mapeamento `EstruturaTreino` → FIT (mensagens `file_id`, `workout`, `workout_step`)
Usar o **Garmin FIT SDK para C#** (NuGet oficial `Garmin.FIT.Sdk`), receita "Workout Encode".

| CN Endurance | FIT |
|---|---|
| `Modalidade.Corrida` | `workout.sport = running` |
| `Nome` | `workout.wkt_name` (truncar) |
| `Aquecimento` / `Desaquecimento` | `intensity = warmup` / `cooldown` |
| `Corrida`, `Tiro` | `intensity = active` |
| `Recuperacao`, `Descanso` | `intensity = recovery` / `rest` |
| `Repeticao` (`Vezes`, sub-passos) | sub-passos achatados + passo `duration_type = repeat_until_steps_cmplt`, `duration_value` = índice do 1º passo repetido, `target_value` = vezes |
| `Duracao.Tempo` (s) | `duration_type = time`, `duration_value` em **ms** |
| `Duracao.Distancia` (m) | `duration_type = distance`, `duration_value` em **cm** |
| `Duracao.Livre` | `duration_type = open` (avança com o botão *lap*) |
| `Alvo.Zona` ("Z4", "Z1-Z2") | resolver com `ZoneResolver` para a faixa **de pace do atleta** → `target_type = speed`, `custom_target_speed_low/high` (m/s × 1000); se o atleta só tiver FC, usar faixa de FC |
| `Alvo.Pace` (s/km min/max) | converter para velocidade (m/s); lembrar que pace maior = velocidade menor (inverter min/max) |
| `Alvo.Fc` (bpm) | `target_type = heart_rate`, `custom_target_heart_rate_low/high` com o deslocamento de bpm do perfil FIT (valores ≤ 100 = %; bpm = valor + 100 — **conferir no Profile.xlsx do SDK**) |
| `Alvo.Rpe` / `Livre` | `target_type = open`; RPE vai no `notes`/nome do passo |
| `Observacao` / `Observacoes` | `workout_step.notes` / nome do passo (limites de tamanho do FIT) |

Repetição aninhada: o FIT suporta, mas nem todo relógio; preferir achatar um nível e validar o resto com `EstruturaValidator`.

### 3.3 Onde fica
- `Features/Prescription/Export/FitWorkoutEncoder.cs` — **regra pura** (recebe estrutura + zonas resolvidas, devolve `byte[]`), testável como unitário.
- `Pages/Prescription/...` handler de download (ou página dedicada `Pages/Prescription/Fit.cshtml.cs`).

### 3.4 Testes
- Unitários: codificar e **decodificar** com o próprio SDK, conferindo passos, repetição, unidades (ms, cm, m/s) e alvos.
- Integração: download pelo atleta dono (200 + `application/vnd.ant.fit`/`application/octet-stream`), por treinador que prescreveu (200), por outro atleta/treinador (404).
- Manual: carregar em pelo menos um Garmin e um COROS reais.

Estimativa: **3–5 dias**.

---

## 4. Parte B — Importar atividades do Strava

> Só iniciar depois da resposta do Strava sobre o §2.1 (e §2.2).

### 4.1 Fluxo do usuário (atleta)
1. Em `/perfil` → **Integrações** → botão oficial "Connect with Strava".
2. Tela de consentimento **do nosso app** explicando: quais dados serão importados (data, tipo, distância, tempo em movimento, FC média, link), que **o treinador vinculado verá esses dados** e como revogar. Grava o consentimento com data/hora (LGPD + §5.13 do Agreement).
3. OAuth no Strava → volta para `/integracoes/strava/retorno`.
4. Importa as atividades dos **últimos 14 dias** (casando com treinos pendentes, igual à janela de `/registrar`).
5. A partir daí, cada atividade nova chega por **webhook**:
   - casa com o `ScheduledWorkout` do mesmo dia → abre `/registrar/{id}` **pré-preenchido** (distância, tempo, pace, FC, link "View on Strava") e notifica o atleta: "Sua corrida chegou do Strava — complete RPE e sensação".
   - A execução **só é gravada quando o atleta confirma** (RPE é obrigatório para a `CargaSrpe` e o alerta de dor depende dele). Assim o fluxo de `ExecutionService`, alertas de carga e `IFeedbackNotifier` continua igual.
   - Sem treino no dia → fica em "Atividades não vinculadas" para o atleta vincular a um treino ou ignorar.
6. Desconectar: botão em Integrações → revoga no Strava e apaga tokens e dados importados ainda não confirmados.

### 4.2 OAuth
- Autorizar: `https://www.strava.com/oauth/authorize?client_id=…&redirect_uri=…&response_type=code&approval_prompt=auto&scope=activity:read_all&state=<anti-CSRF>`.
  - `activity:read_all` inclui atividades "Só eu" (muitos atletas registram assim). Se preferir o mínimo, `activity:read` — mas aí atividade que vira "Só eu" chega como `delete` no webhook.
  - `activity:write` **só** se adotarmos o opcional da §4.7.
- Trocar o code: `POST https://www.strava.com/oauth/token` → `access_token` (6 h), `refresh_token`, `expires_at`, `athlete.id`, **`scope`** (o usuário pode desmarcar escopos — validar).
- Refresh: `grant_type=refresh_token`; **o refresh token pode mudar a cada renovação** e o antigo é invalidado na hora → gravar o novo na mesma transação; serializar refresh por usuário para não haver corrida.
- Tokens criptografados com **ASP.NET Data Protection** (já configurado, chaves no Postgres) — `IDataProtector` com propósito `Strava.Tokens`.

### 4.3 Webhook
- Uma assinatura por aplicação: `POST /push_subscriptions` (client_id, client_secret, callback_url ≤ 255 caracteres, verify_token). Criar via comando/admin, não no startup.
- Validação: `GET` com `hub.mode`, `hub.challenge`, `hub.verify_token` → responder **200 em até 2 s** com `{"hub.challenge":"…"}`.
- Eventos: `POST` com `object_type` (`activity`|`athlete`), `aspect_type` (`create`|`update`|`delete`), `object_id`, `owner_id`, `updates`, `event_time`. **Responder 200 em até 2 s** (o Strava tenta até 3 vezes) → só enfileirar e processar em background.
- Tratamento:
  - `activity/create` → buscar `GET /activities/{id}` e casar.
  - `activity/update` (título, tipo, privacidade) → reprocessar se ainda não confirmado.
  - `activity/delete` → apagar a atividade importada e limpar os dados vindos dela em **≤ 48 h**.
  - `athlete/update` com `updates.authorized = "false"` → marcar conexão como revogada e agendar exclusão dos dados (≤ 30 dias; fazer na hora).
- Endpoint anônimo (fora do login) e sem antiforgery; protegido por `verify_token`, conferência de `subscription_id` e rate limiting. Precisa entrar na lista de rotas públicas (`PublicPages.All` em `Program.cs`, a única edição esperada lá).

### 4.4 Casamento atividade ↔ treino (regra pura, `StravaMatcher`)
- Mesmo atleta (`owner_id` → `StravaConnection.UserId`).
- Data local da atividade (`start_date_local`) = `ScheduledWorkout.Data`.
- `sport_type` compatível com a modalidade: `Run`, `TrailRun`, `VirtualRun` → `Corrida` (ciclismo/natação nas Fases 8–9). Mapa em configuração, junto de `IModalidades`.
- Status `Planned` e sem execução.
- Mais de um candidato no dia → escolher pela menor diferença entre distância/duração prevista e realizada; empate → deixar o atleta escolher.
- Treino tipo `Descanso` nunca casa.

### 4.5 Mapeamento para `WorkoutExecution`
| Strava (`DetailedActivity`) | CN Endurance |
|---|---|
| `distance` (m) | `DistanciaRealM` |
| `moving_time` (s) | `DuracaoRealSeg` (usar `elapsed_time` se `moving_time` = 0) |
| calculado | `PaceMedioSegKm` (mesma conta do `ExecutionService`) |
| `average_heartrate` | `FcMedia` (arredondado; só se `has_heartrate`) |
| `start_date` | `ConcluidoEm` |
| `https://www.strava.com/activities/{id}` | `LinkAtividadeExterna` |
| — | `FonteDados = Strava` (o enum já existe) |
| `perceived_exertion`, se vier | sugestão inicial de RPE (o atleta confirma) |

Nada de streams, polyline/GPS ou fotos do Strava — fora do escopo e aumenta o risco do §2.2.

### 4.6 Modelo de dados (migration `Integrations_Strava`)
**StravaConnection** (1:1 com usuário)
`UserId (PK), StravaAthleteId (único), AccessTokenProtegido, RefreshTokenProtegido, ExpiraEm, Escopos, ConsentimentoEm, ConectadoEm, RevogadoEm?`

**ExternalActivity** (atividade importada ainda não confirmada ou vinculada)
`Id, UserId, Fonte (Strava), ExternalId (único por fonte), InicioLocal, SportType, Nome, DistanciaM?, DuracaoSeg?, FcMedia?, RpeSugerido?, ScheduledWorkoutId?, Situacao (Pendente | Confirmada | Ignorada), RecebidaEm, ExpiraEm`
- Linhas `Pendente`/`Ignorada` são apagadas por job após 7 dias (casa com a Policy §6.2).
- `WorkoutExecution` ganha `ExternalActivityId?`/`ExternalId?` para tratar `delete` e evitar importação dupla.

### 4.7 Opcional: escrever no Strava
Com `activity:write`, `PUT /activities/{id}` pode acrescentar à descrição da atividade algo como "Treino prescrito: 6×800 m Z5 — CN Endurance". É o único "envio" possível ao Strava. Só se o atleta ligar a opção; baixa prioridade.

### 4.8 Organização no código
- `Features/Integrations/` (nova feature, com `IntegrationsFeature.cs` e `README.md`):
  - `Strava/StravaOptions` (`ClientId`, `ClientSecret`, `BaseUrl`, `WebhookVerifyToken`, `Habilitado`) — variáveis `Strava__*` no `.env.example` e `.env.prod.example`.
  - `Strava/IStravaClient` + `StravaClient` (`HttpClient` tipado, lê os headers de rate limit, trata 401 → refresh, 429 → reagendar para a próxima janela de 15 min).
  - `Strava/StravaTokenService` (refresh com lock por usuário + Data Protection).
  - `Strava/StravaWebhookQueue` (`Channel<T>`) + `StravaSyncBackgroundService` (desligado em `Testing`, como os outros background services).
  - `Strava/StravaMatcher`, `Strava/StravaActivityMapper` — regras puras.
  - `StravaImportService` — EF: grava `ExternalActivity`, notifica via `NotificationService`.
- `Pages/Integrations/` — `/integracoes` (status, conectar/desconectar, atividades não vinculadas), `/integracoes/strava/retorno`, webhook `/integracoes/strava/webhook`.
- `Features/Feedback`: `/registrar/{id}` aceita `?externa={id}` para pré-preencher (o `ExecutionService` continua a única porta de gravação; só recebe `FonteDados` e o link).
- `Features/Privacy`: exclusão de conta → revogar no Strava + apagar `StravaConnection` e `ExternalActivity`. Atualizar a política de privacidade (dados recebidos do Strava, finalidade, quem vê, prazo).
- `Features/Coaching`: na visão do treinador, exibir o selo "via Strava" e o link **somente** se o §2.1 for liberado; caso contrário o treinador vê apenas o que o atleta confirmou manualmente (ver decisão em aberto).

### 4.9 Testes
- Unitários: `StravaMatcher` (dia, tipo, vários candidatos, descanso), `StravaActivityMapper` (moving/elapsed, sem FC, pace), parsing do webhook.
- Integração (com `IStravaClient` falso via DI):
  - callback OAuth com `state` inválido → erro; escopo insuficiente → mensagem e não conecta.
  - webhook: validação do challenge; `verify_token` errado → 403; evento de atleta não conectado → ignorado.
  - `create` → `ExternalActivity` pendente + notificação; confirmação → `WorkoutExecution` com `FonteDados = Strava`.
  - `delete` → remove dados importados; `authorized=false` → conexão revogada e dados apagados.
  - **acesso indevido**: atleta B não vê/confirma atividade importada do atleta A; treinador não vinculado → 404 (modelo `CoachingAccessTests`).
  - refresh de token grava o novo refresh token.
- Manual: app real no Strava em Single Player Mode com a conta do dev, usando um túnel (ex.: cloudflared) para o webhook em desenvolvimento.

Estimativa: **1,5–2,5 semanas** (sem contar a espera pela resposta/revisão do Strava).

---

## 5. Parte C — Garmin Training API (depois)
- Envia treinos e planos ao **calendário do Garmin Connect**; o relógio sincroniza sozinho. Resolve "baixar o treino prescrito" sem cabo.
- Exige aprovação no **Garmin Connect Developer Program** (gratuito para empresas aprovadas; revisão da integração; rate limits).
- Relatos em fórum de passos/alvos que não aparecem no Garmin Connect → testar com aparelhos reais.
- Reaproveita o mapeamento da Parte A (a Training API usa JSON próprio, mas os conceitos — passos, repetição, alvos de pace/FC — são os mesmos). Abstrair como `IWorkoutExporter` com implementações `Fit` e `GarminTraining`.
- Mesmo programa oferece a **Activity API** (atividades do relógio direto da Garmin), alternativa ao Strava sem a restrição do §2.1 do Strava — avaliar os termos da Garmin para exibição ao treinador.
- COROS, Suunto, Polar: investigar programas de parceria depois; o `.FIT` da Parte A já atende boa parte.

## 6. Ordem de execução sugerida
1. **Agora:** enviar e-mail ao Strava (§2.1, §2.2, §2.3) e criar o app em Single Player Mode para explorar a API.
2. **Parte A** (`.FIT`) — independente; entregar.
3. Com a resposta do Strava:
   - liberado → **Parte B** em piloto com até 10 atletas; pedir revisão para aumentar a capacidade.
   - negado → pular B; avaliar Garmin Activity API e/ou upload de arquivo `.fit/.gpx` da atividade pelo próprio atleta (dado dele, sem termos de terceiros).
4. **Parte C** quando houver CNPJ/estrutura para o programa da Garmin.

## 7. Plano B para importar sem o Strava
- **Upload do arquivo da atividade** (`.fit`, `.gpx`, `.tcx`) em `/registrar/{id}`: o FIT SDK decodifica a sessão (distância, tempo, FC média) e pré-preenche. Sem restrição de terceiros (o dado é do atleta), funciona com qualquer relógio.
  - **Atrito no celular:** o app do Strava **não exporta** arquivo; o "Exportar original"/"Exportar GPX" só existe no **site** (no celular, abrir a atividade no navegador em "versão para computador"). Exportar pelo site ou app da fabricante do relógio também varia de marca para marca. Tende a ser uma opção para atletas mais engajados, não o caminho principal; fazer um tutorial curto e testar a experiência antes de investir.
- **Garmin Activity API** (ver Parte C).

## 8. Decisões em aberto
1. Se o Strava não liberar exibição ao treinador: vale manter a integração só para pré-preencher o formulário do atleta (o atleta confirma e o dado vira "registro manual")? **Precisa de leitura jurídica** — a origem continua sendo o Strava.
2. Escopo `activity:read_all` (pega atividades "Só eu") ou `activity:read` (mínimo)?
3. Importar automaticamente sem confirmação quando o casamento é único (perde RPE/sensação) ou sempre pedir confirmação (proposta deste plano)?
4. Quais relógios validar na Parte A (quais os alunos mais usam)?

## Fontes
- Strava API Policy (01/06/2026): https://www.strava.com/legal/api_policy
- Strava API Agreement (01/06/2026): https://www.strava.com/legal/api
- Changelog (URL base nova, eventos 2026): https://developers.strava.com/docs/changelog/
- Rate limits e capacidade: https://developers.strava.com/docs/rate-limits/
- Getting started (assinatura, Single Player Mode): https://developers.strava.com/docs/getting-started/
- Autenticação e escopos: https://developers.strava.com/docs/authentication/
- Webhooks: https://developers.strava.com/docs/webhooks/
- Uploads (só atividades realizadas): https://developers.strava.com/docs/uploads/
- Brand guidelines: https://developers.strava.com/guidelines
- FIT — arquivo de treino: https://developer.garmin.com/fit/articles/file-types/workout.html
- Garmin Training API: https://developer.garmin.com/gc-developer-program/training-api
- Garmin Connect Developer Program: https://developer.garmin.com/gc-developer-program/overview
