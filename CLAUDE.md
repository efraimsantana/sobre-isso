# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

CN Endurance: PWA de prescrição de treinos de endurance (MVP: só corrida) para treinador e atleta. .NET 10 · Razor Pages + htmx · EF Core + PostgreSQL 17 · MinIO (S3) · Docker. Código, rotas, textos de UI e commits em **pt-BR**.

Documentos de referência (leia o relevante antes de mexer):
- `docs/ARQUITETURA.md` — estrutura, regras das features, autorização, migrations, testes, pendências. **Fonte principal de convenções.**
- `PLANO.md` — plano do produto; o código cita seções dele (ex.: "§4.7", "§5", "Fase 4").
- `Features/<X>/README.md` — regras de negócio, páginas e pontos de integração de cada feature.
- `PRODUCT.md` e `DESIGN.md` — produto e sistema visual ("A Planilha de Pista"); tokens também em `.impeccable/design.json`.
- `docs/DEPLOY.md` — produção no Dokploy em **https://www.cnendurance.com.br** (serviços separados: app, Postgres, MinIO; variáveis em `.env.prod.example`); CI (build + testes + imagem no GHCR) em `.github/workflows/ci.yml`.

## Comandos

```bash
cp .env.example .env
docker compose up -d                                    # postgres, minio (+ bucket workout-photos), mailpit
dotnet ef database update --project BackEnd/src/CnEndurance.Web
dotnet watch --project BackEnd/src/CnEndurance.Web              # https://localhost:5001 · /health
dotnet build BackEnd/CnEndurance.sln
dotnet test BackEnd/CnEndurance.sln                     # unitários + integração (exige Docker: Testcontainers)
dotnet test BackEnd/tests/CnEndurance.Tests --filter "FullyQualifiedName~LoadCalculatorTests"   # uma classe
dotnet test BackEnd/tests/CnEndurance.Tests --filter "FullyQualifiedName~Unit"                  # só unitários (sem Docker)
dotnet ef migrations add <Feature>_<Descricao> --project BackEnd/src/CnEndurance.Web -o Data/Migrations
```

- E2E (Playwright, `BackEnd/tests/CnEndurance.E2E`) fica pulado por padrão (`[E2EFact]`); roda com `CN_E2E=1` — ver o README do projeto para instalar o Chromium.
- Mailpit (e-mails de dev): http://localhost:8025 · console MinIO: http://localhost:9001.
- Em `Development`, `DevSeeder` cria `treinador@teste.local` / `atleta@teste.local` (senha `Teste@12345`), já vinculados, além de `admin@teste.local` (Admin + Atleta) `candidato@teste.local` (atleta com solicitação de treinador pendente) e `forca@teste.local` (treinadora de fortalecimento vinculada ao atleta). Desliga com `DevSeed__Enabled=false`.
- Não há linter/formatter configurado além do build.

## Arquitetura

Um único projeto web (`BackEnd/src/CnEndurance.Web`, back e front juntos: Razor Pages + htmx), organizado por feature:

- `Domain/` — entidades, enums, tipos jsonb. `Units/UnitFormatter` concentra **toda** formatação/leitura de distância, pace, duração e velocidade; `Zones/ZoneResolver` traduz zona ("Z4") em faixa de pace/FC do atleta.
- `Data/` — `AppDbContext`, uma configuração por entidade em `Configurations/`, migrations. snake_case (EFCore.NamingConventions), enums como texto, jsonb via `HasJsonb()` com `DomainJson.Options`.
- `Infrastructure/` — `Auth/` (`ICurrentUser`, `ICoachingAccess`, handlers de autorização por recurso), `Storage/` (`IFileStorage` S3 com URL pré-assinada), `Email/` (`IEmailSender` SMTP), `AppRoutes` (navegação inferior), `ModalidadesOptions` (`IModalidades`).
- `Features/<X>/` — serviços e regras da feature + `<X>Feature.cs` com `Add<X>Feature(services, config)`, já chamado em `Program.cs`. Regras puras (ex.: `LoadCalculator`, `LoadAlertRules`, `VinculoRegras`, `EstruturaValidator`) ficam separadas dos serviços com EF para serem testadas como unitários.
- `Pages/<X>/` — Razor Pages da feature; parciais `_*.cshtml` atendem requisições htmx. Rotas em português e minúsculas (`/hoje`, `/calendario`, `/atletas/{id}/carga`); helpers de rota por feature (ex.: `LoadRoutes`).
- Integração entre features via interfaces de notifier (`IPrescriptionNotifier`, `ILoadAlertNotifier`, `CoachingNotifier`…) que chamam `NotificationService` (in-app + Web Push) depois do `SaveChanges`.
- Background services (alerta de carga, lembrete diário) e rate limiting ficam desligados no ambiente `Testing`.

### Regras que não são óbvias pelo código

- **Escopo de edição:** trabalhe em `Features/<X>/`, `Pages/<X>/` e nos testes da feature. `Program.cs`, `_Layout` e `AppDbContext` são compartilhados; em `Program.cs` a única edição esperada é acrescentar páginas públicas em `PublicPages.All` (tudo exige login por padrão).
- **Autorização:** nunca confie no id da URL. Use `ICoachingAccess` / `IAuthorizationService` (`WorkoutOperations`, `AthleteOperations`, `CoachResourceOperations`) e filtre por `ICurrentUser.Id` ou `ActiveAthleteIds(coachId)`. Sem permissão → **404**, inclusive em handlers htmx/JSON. Treino de outro treinador: só resumo (`CanViewWorkoutSummaryAsync`); URL pré-assinada de foto só depois de `CanViewWorkoutDetailsAsync`.
- **Treino próprio do atleta** = `ScheduledWorkout` com `CoachId == AthleteId` (sem migration): o atleta cria/gerencia só os seus pelo `IPrescriptionService` com o próprio id como `coachId` (`AthleteOperations.CreateOwnWorkout`); nunca altera treino do treinador; treinadores veem só resumo, sem avaliação nem notificações (ver `Features/Prescription/README.md`).
- **Unidades:** banco sempre métrico (m, s, s/km); exiba/leia só via `UnitFormatter` com `ICurrentUser.Unidade`.
- **Modalidade:** criação/edição de treino, plano e zona valida `IModalidades.TipoValido(modalidade, tipo)`.
- **Modo de uso** (`Atleta`/`Treinador`) vem de `ICurrentUser.Modo` (cookie `cn_modo`). Ao mudar nome/unidade/tema do perfil, chame `SignInManager.RefreshSignInAsync` para atualizar as claims.
- **Migrations:** a `Initial` já cria todas as entidades; nova migration leva o prefixo da feature. Se outra branch gerou migration antes, remova a sua e gere de novo sobre a mais recente para manter o snapshot consistente.
- **UI:** tokens `--cn-*` e classes de `wwwroot/css/site.css`, Bootstrap Icons, tema escuro padrão. Siga `DESIGN.md` para qualquer mudança visual.

## Testes

- Integração: `[Collection(AppCollection.Name)]` + `AppFixture` no construtor (WebApplicationFactory + Postgres e MinIO reais, uma vez por execução). Helpers em `Infrastructure/TestData.cs`: `CriarUsuarioAsync`, `VincularAsync`, `LoginAsync`, `client.PostFormAsync` (resolve antiforgery), `WithDbAsync`; e-mails em `app.Emails`.
- O banco **não é limpo** entre testes: use dados únicos (`TestData.Email()`) e não dependa de contagens globais.
- Toda feature com dados de atleta precisa de teste de acesso indevido (modelo: `Integration/CoachingAccessTests.cs`).

## Commits

Pequenos, em pt-BR, no formato `feat(<feature>): ...`, `fix(...)`, `test(...)`, `docs: ...`.

## Versão (obrigatório a cada mudança no sistema)

Toda entrega que muda o sistema (código, telas, configuração) termina com uma subida de versão, seguindo o
`CHANGELOG.md` ("Como lançar uma versão"):

1. **SemVer em `0.x`:** funcionalidade nova → **MINOR** (`0.5.11` → `0.6.0`); correção ou ajuste → **PATCH**
   (`0.5.11` → `0.5.12`). Mudança só de docs ou testes não sobe versão.
2. Atualize `<Version>` em `BackEnd/src/CnEndurance.Web/CnEndurance.Web.csproj` (fonte única, exibida no perfil e no login).
3. No `CHANGELOG.md`, mova o que estiver em `## [Não lançado]` (e acrescente o que faltar) para uma seção nova
   `## [x.y.z] - AAAA-MM-DD`, em linguagem de usuário, uma linha por mudança.
4. Commit separado, depois dos commits da mudança: `chore: versão x.y.z`.
5. Várias mudanças na mesma entrega (ex.: uma branch mesclada) viram **uma** versão só, com a maior subida entre elas.
6. Tag e push ficam com o usuário.
