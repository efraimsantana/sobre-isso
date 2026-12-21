# CN Endurance — Arquitetura e convenções (leia antes de implementar uma feature)

Plano completo: [`PLANO.md`](../PLANO.md). Este documento diz **onde fica cada coisa** e **como trabalhar sem conflitar** com as outras features.

## Rodando

```bash
cp .env.example .env                       # ajuste portas se precisar (ex.: MAILPIT_SMTP_PORT)
docker compose up -d                       # postgres 17, minio (+ bucket privado workout-photos), mailpit
dotnet ef database update --project BackEnd/src/CnEndurance.Web
dotnet watch --project BackEnd/src/CnEndurance.Web # https://localhost:5001 (perfil "http": http://localhost:5000)
dotnet test                                # unitários + integração (Testcontainers: precisa do Docker)
```

| Serviço | URL |
|---|---|
| App | https://localhost:5001 · `/health` (JSON: postgres + storage) |
| Mailpit (e-mails de dev) | http://localhost:8025 |
| Console MinIO | http://localhost:9001 (minioadmin/minioadmin) |
| App em container (opcional) | `docker compose --profile app up -d --build` → http://localhost:8088 |

Se a porta SMTP 1025 já estiver ocupada na sua máquina: `MAILPIT_SMTP_PORT=1026` no `.env` **e**
`dotnet user-secrets set Email:Smtp:Port 1026 --project BackEnd/src/CnEndurance.Web`.

> Imagens Docker com tag fixa. `minio/minio`/`minio/mc` saíram do Docker Hub; usamos o fork `pgsty/minio` e `pgsty/mc` (mesma API S3).

## Estrutura

```
BackEnd/src/CnEndurance.Web/
  Domain/            entidades (§4), enums, tipos jsonb (Json.cs), TiposTreino, CodigoConvite
    Units/           UnitFormatter — TODA formatação/leitura de distância, pace, duração, velocidade
    Zones/           ZoneResolver — "Z4" → "Z4 · 4:35–4:50/km · 162–171 bpm"
  Data/              AppDbContext, JsonbConversion, Configurations/ (1 arquivo por entidade), Migrations/
  Infrastructure/
    Auth/            ICurrentUser, ICoachingAccess (regras da §5), handlers de autorização por recurso
    Storage/         IFileStorage (S3/MinIO, URL pré-assinada), health check
    Email/           IEmailSender (SMTP/MailKit), templates
    AppRoutes.cs     rotas da navegação inferior
    ModalidadesOptions.cs  IModalidades (Modalidades:Habilitadas = ["Corrida"])
  Features/<X>/      serviços/regras da feature + <X>Feature.cs (registro de DI) + README
  Pages/             Razor Pages (raiz). Páginas de uma feature em Pages/<X>/
    Shared/          _Layout, _BottomNav, _ModeSwitcher, _EmConstrucao, _StatusMessage
  wwwroot/           css/site.css (tokens --cn-*), css/fonts.css, css/pwa.css + js/pwa.js (aviso de offline, puxar para atualizar), fonts/, icons/, img/, lib/ (bootstrap, bootstrap-icons, htmx, jquery-validation), manifest.webmanifest, sw.js
BackEnd/tests/CnEndurance.Tests/
  Unit/              testes puros
  Integration/       testes com AppFixture (WebApplicationFactory + Postgres + MinIO reais)
  Infrastructure/    AppFixture, FakeEmailSender, TestData (criar usuário, vincular, login com antiforgery)
```

## Regras para as features (evitar conflitos de merge)

1. **Trabalhe só em `Features/<X>/`, `Pages/<X>/` e `tests/.../<X>*`.** Program.cs, `_Layout` e `AppDbContext` são compartilhados — evite mexer.
2. **Registro de serviços:** preencha `Features/<X>/<X>Feature.cs → Add<X>Feature(services, configuration)`. A chamada já existe em `Program.cs` para Account, Coaching, Catalog, Plans, Prescription, Calendar, Feedback, Goals, Load, Zones, Notifications e Privacy.
3. **Rotas da navegação inferior** (`Infrastructure/AppRoutes.cs`) já têm páginas placeholder — substitua o conteúdo do arquivo, mantendo o `@page "<rota>"`:
   | Rota | Arquivo | Feature |
   |---|---|---|
   | `/hoje` | `Pages/Calendar/Today.cshtml` | Calendar |
   | `/calendario` | `Pages/Calendar/Index.cshtml` | Calendar |
   | `/registrar` (modo atleta) | `Pages/Feedback/Register.cshtml` | Feedback |
   | `/atletas` (modo treinador) | `Pages/Coaching/Athletes.cshtml` | Coaching |
   | `/notificacoes` | `Pages/Notifications/Index.cshtml` | Notifications |
   | `/perfil` | `Pages/Account/Profile.cshtml` | Account |
   Demais páginas: rotas em português e minúsculas (`/catalogo`, `/planos`, `/convite/{codigo}`, `/provas`, `/zonas`…).
4. **Autorização:** todas as páginas exigem login por padrão (`AuthorizeFolder("/")`). Página pública → acrescente em `PublicPages.All` (Program.cs) — é a única edição permitida lá. Papéis: `[Authorize(Policy = Policies.Coach)]` / `Policies.Athlete` / `Policies.Admin`.
   - `Admin` é um papel de gestão (aprova treinadores), sem modo de uso; vem só da configuração `Admin:Emails` (`AdminBootstrapper`). Páginas de admin ficam em `Pages/Admin/` e checam `ICurrentUser.IsAdmin`, respondendo 404 para os demais.
   - Ninguém vira `Coach` sozinho: o papel só é dado pela aprovação de uma `SolicitacaoTreinador` (`SolicitacaoTreinadorService`).
   - **Nunca confie no id da URL.** Use `ICoachingAccess` (ou `IAuthorizationService` com `WorkoutOperations`, `AthleteOperations`, `CoachResourceOperations`) e filtre consultas pelo usuário (`ICurrentUser.Id`, `ICoachingAccess.ActiveAthleteIds(coachId)`).
   - Sem permissão → responda **404** (não revela existência).
   - Treinos de outros treinadores: só resumo (`CanViewWorkoutSummaryAsync`); detalhes só para o treinador que prescreveu (`CanViewWorkoutDetailsAsync`).
   - **Treino próprio do atleta** = `ScheduledWorkout` com `CoachId == AthleteId` (`CriadoPeloAtleta`, não mapeado; em LINQ use `w.CoachId == w.AthleteId`). Criar: `AthleteOperations.CreateOwnWorkout` (papel Atleta, só para si) / `ICoachingAccess.CanCreateOwnWorkout`; o atleta usa o `IPrescriptionService` passando o próprio id como `coachId`. Editar/remarcar/duplicar/excluir (`CanEditWorkoutAsync`): treino próprio → só o atleta; treino do treinador → só o treinador que prescreveu — o atleta nunca altera treino do treinador. Treinadores ativos veem só o resumo; `CanReviewAsync` é sempre falso; nenhum notifier avisa ninguém. Onde a UI mostra "treinador" de um treino, trate o treino próprio (ex.: `FeedbackUi.TreinoProprio`) em vez de exibir o nome do próprio atleta.
   - Foto: gere URL pré-assinada **só depois** de checar `CanViewWorkoutDetailsAsync`.
5. **Unidades:** banco sempre métrico (m, s, s/km). Exiba/leia com `UnitFormatter` usando `ICurrentUser.Unidade`. Nada de `ToString("0.0")` de distância espalhado.
6. **Modalidade:** toda criação/edição de treino, plano, zona valida `IModalidades.TipoValido(modalidade, tipo)`. MVP só Corrida.
7. **Modo de uso:** `ICurrentUser.Modo` (`Atleta`/`Treinador`) — cookie `cn_modo`, trocado pelo seletor do topo.
8. **Perfil alterado** (nome, unidade, tema): chame `SignInManager.RefreshSignInAsync(user)` para atualizar as claims (`AppClaimsPrincipalFactory`).
9. **E-mail:** injete `Infrastructure.Email.IEmailSender` (genérico) — nos testes ele é substituído por `FakeEmailSender` (`app.Emails`).
10. **htmx:** já carregado no layout; o token antiforgery vai no header `RequestVerificationToken` automaticamente.
    O `site.js` trava os botões de envio com spinner durante qualquer requisição (htmx ou POST comum), mostra toast
    de erro quando a requisição htmx falha e anima o conteúdo trocado — não marque `hx-indicator`/`hx-disabled-elt`
    à mão. Realce de item novo/alterado depois de uma troca: `data-cn-chave` única nos itens da lista (ou
    `data-cn-realce` no elemento trocado); em JS próprio, `window.cnRealce(el)` (ver `DESIGN.md` › Movimento). Confirmação: depois de redirect, `[TempData] StatusMessage` de sucesso + `<partial name="_StatusMessage">`
    vira toast; em resposta htmx, `Response.Toast("…")` (`Infrastructure/Toasts.cs`).
    **Offline:** o `sw.js` guarda as páginas `/hoje` e `/calendario` e os GETs feitos de dentro delas (eventos do
    FullCalendar, parciais htmx); o que sai do cache por falta de rede vem marcado (`X-CN-Do-Cache`, e
    `data-cn-do-cache` no `<html>`) e o `pwa.js` liga a faixa "Você está offline". Mudou a lista de `PRECACHE` ou a
    lógica do `sw.js`? Troque `VERSION`.
11. **UI:** use os tokens `--cn-*` e classes de `site.css` (`.cn-card-accent`, `.cn-zone .cn-zone-z4`, `.cn-num`, `.btn-primary` = laranja com texto preto). Tema escuro é o padrão. Ícones: Bootstrap Icons (`<i class="bi bi-...">`). Textos em pt-BR, tom direto ("Treino registrado! Seu treinador vai ver em breve.").

## Banco e migrations

- Nomes em **snake_case** (EFCore.NamingConventions); enums gravados como **texto**; jsonb via `HasJsonb()` (`Data/JsonbConversion.cs`) com `DomainJson.Options` (camelCase).
- A migration `Initial` já cria **todas** as entidades da §4 — a maioria das features não precisa de migration.
- Precisa alterar o modelo? Edite a entidade + sua configuração e gere a migration com **prefixo da feature**:
  `dotnet ef migrations add Coaching_AddMotivoRecusa --project BackEnd/src/CnEndurance.Web -o Data/Migrations`
  Se duas branches gerarem migrations, quem mergear depois regenera a sua sobre a mais recente (`migrations remove` + `add`) para o snapshot ficar consistente.
- Papéis `Athlete`/`Coach`/`Admin` são semeados pelas migrations (`ApplicationRoleConfiguration`).
- `Database:MigrateOnStartup=true` aplica migrations ao subir (usado nos testes e no container).

## Testes

- `dotnet test` roda tudo. Integração precisa do Docker (sobe `postgres:17.12` e `pgsty/minio` uma vez por execução).
- Teste de integração: `[Collection(AppCollection.Name)]` + `AppFixture app` no construtor. Helpers em `TestData`: `app.CriarUsuarioAsync(Roles.Coach)`, `app.VincularAsync(coachId, athleteId)`, `await app.LoginAsync(email)` (cliente com cookie), `client.PostFormAsync(url, campos)` (pega o antiforgery), `app.WithDbAsync(db => …)`.
- Os dados não são limpos entre testes: use e-mails/ids únicos (`TestData.Email()`), nunca dependa de contagens globais.
- Toda feature com dados de atleta deve ter teste de **acesso indevido** (ver `Integration/CoachingAccessTests.cs` como modelo).

## Commits

Pequenos e frequentes, mensagem em pt-BR no formato `feat(<feature>): ...`, `fix(...)`, `test(...)`.

## Estado atual e pendências

**Estado (fechamento do MVP, dez/2026):** Fases 0–6 do roadmap (PLANO.md §8) implementadas na branch `mvp`.
`dotnet test` cobre unitários + integração (Testcontainers) com testes de acesso indevido por feature (§9). O fluxo
completo no navegador (convite → vínculo → prescrição por zona → execução com foto → avaliação, viewport de celular)
está em `BackEnd/tests/CnEndurance.E2E` (Playwright; roda só com `CN_E2E=1` — ver o README do projeto).

Revisão de segurança do fechamento (todo o `src/`): autorização por recurso com 404 em páginas, handlers htmx e
JSON; URLs pré-assinadas só depois de `CanViewWorkoutDetailsAsync`; exportação só do próprio usuário; exclusão apaga
treinos, provas, zonas, planos, catálogo, grupos e objetos no MinIO (anonimiza quem tem histórico de terceiros);
antiforgery em todos os POSTs (inclusive JSON/htmx); sem `Html.Raw` com dado do usuário (só o SVG do QR gerado no
servidor); `returnUrl` validado com `Url.IsLocalUrl`. Corrigidos: endpoint de Web Push restrito a serviços conhecidos
(`Notifications:DominiosPush`, evita SSRF) e `/perfil` com rate limit e limite de corpo.

**Pendências conhecidas (pós-MVP):**
- Testes em aparelhos reais (Android Chrome, iPhone Safari) e auditoria de acessibilidade.
- Limiares de alerta de carga por treinador (hoje globais em `Load:Alertas`; exige campo + migration).
- "Aplicar alterações do modelo aos treinos futuros não customizados" (§4.7 a, opcional) — não implementado.
- HEIC: o servidor não decodifica HEIC cru (o navegador converte para JPEG antes do envio).
- Sentry (opcional); hoje há OpenTelemetry via OTLP e logs Serilog.
- Rate limiting por IP depende do `X-Forwarded-For` repassado pelo proxy (Traefik do Dokploy); a app não deve ficar exposta sem ele.
