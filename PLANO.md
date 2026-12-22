# CN Endurance — Plano da PWA de Prescrição de Treinos de Endurance

> App: **CN Endurance** (nome definitivo). Identificadores no código: `CnEndurance`. A pasta/repositório continua `SobreIsso`.
> Escopo: **corrida, natação e ciclismo** — o **MVP entrega somente corrida**; o modelo já nasce preparado para as outras modalidades.
> Stack: **.NET 10 · ASP.NET Core Razor Pages · EF Core 10 + Npgsql · PostgreSQL · MinIO (S3) · Docker · PWA**
>
> **Histórico**
> - v1 — plano inicial.
> - v2 — infraestrutura em Docker (PostgreSQL + MinIO) e incorporação das melhorias aprovadas: zonas por atleta, planos e cópia de semana, grupos de atletas, carga de treino, provas/objetivos, convite por link/QR, LGPD; Strava, relógio e monetização no roadmap futuro.
> - v3 — respostas às perguntas em aberto (vários treinadores por atleta, cadastro livre de treinador, km e milhas, limites de fotos etc.) e identidade visual provisória (seção 11).
> - v4 — novo nome **CN Endurance**; objetivo ampliado para **corrida, natação e ciclismo** (MVP só corrida, modelo multiesporte — §4.0 e Fases 8–10); identidade visual **preto e laranja** baseada no logo enviado, com ícones do PWA gerados (§11).

---

## 1. Objetivo

Plataforma para treinadores de **endurance** prescreverem treinos de **corrida, natação e ciclismo** (e, no futuro, triathlon), entregue como aplicação web instalável no celular (Android e iOS) **sem passar pelas lojas**.

**Estratégia de entrega:** o MVP contempla **somente corrida** (tudo o que está descrito nas seções seguintes). Natação e ciclismo entram depois (Fases 8–10), mas o banco, a estrutura do treino, as zonas e a carga já são modelados por **modalidade**, para que adicioná-las não exija retrabalho.

No MVP (corrida):

- Qualquer pessoa se cadastra como **Atleta**. Para ser **Treinador**, solicita pelo perfil e um **administrador aprova** (ver `docs/PLANO-APROVACAO-TREINADOR.md`).
- O atleta **solicita** ser treinado por um ou **mais treinadores** (ex.: corrida + fortalecimento), por busca ou **link/QR code de convite**; cada treinador aceita ou recusa.
- Somente treinadores **prescrevem** para outros. O atleta pode cadastrar **treinos próprios** no seu calendário e só gerencia os que ele cadastrou; treinos enviados pelo treinador continuam só leitura para ele.
- Distâncias e paces exibidos em **km (min/km) ou milhas (min/mi)**, conforme a preferência de cada usuário.
- O treinador mantém um **catálogo de treinos** e **prescreve** treinos para um ou vários atletas (ou **grupos**) de uma vez.
- Treinos podem ser definidos por **zonas**, e o sistema converte para o pace/FC **de cada atleta** automaticamente.
- Um treino vindo do catálogo pode ser **customizado** para um atleta específico sem alterar o modelo.
- O treinador monta **planos de várias semanas** e pode **copiar semanas** entre atletas e datas.
- Cada usuário vê um **calendário**: o atleta vê só os próprios treinos e provas; o treinador vê os dos seus atletas.
- O atleta registra a execução: **fotos**, **como se sentiu**, esforço (RPE), dor e comentário.
- O treinador **comenta e avalia** o treino executado e acompanha a **carga de treino** com alertas.

---

## 2. Decisões de arquitetura

| Tema | Decisão | Motivo |
|---|---|---|
| UI | **Razor Pages** (server-side) + **htmx** para interações parciais | Pedido do projeto; rápido no celular; quase sem JS |
| CSS | **Bootstrap 5** (vem no template), layout *mobile-first* | Sem pipeline Node; componentes prontos |
| Calendário | **FullCalendar** (licença MIT, plugins standard) — mês/semana no desktop, `listWeek` no celular | Arrastar-e-soltar para o treinador remarcar treinos |
| Autenticação | **ASP.NET Core Identity** com cookies; roles `Athlete` e `Coach` (um usuário pode ter as duas) | Nativo, seguro, confirmação de e-mail e reset de senha |
| Banco | **PostgreSQL 17** em Docker via **Npgsql EF Core**; estrutura do treino em **`jsonb`** (`ToJson()` do EF) | Estrutura de passos é hierárquica; não precisa de N tabelas |
| Fotos | **MinIO** em Docker (API S3) acessado pelo **AWS SDK for .NET** (`AWSSDK.S3`) atrás da interface `IFileStorage` | Não guardar binário no banco; mesma API S3 em dev e produção; troca de provedor sem mudar código |
| Imagens | Compressão **no cliente** (canvas → JPEG ~1600px) + miniatura e remoção de EXIF no servidor (**SkiaSharp**) | Economiza dados móveis; ImageSharp tem licença comercial restrita |
| QR code | **QRCoder** (MIT) gerando SVG do link de convite | Sem dependência externa |
| Unidades | Banco **sempre métrico** (metros, segundos, s/km); conversão para km ou milhas só na exibição e na entrada de dados, pela preferência do usuário | Evita erro de arredondamento e dados misturados |
| Modalidades | Enum `Modalidade` (Corrida, Natacao, Ciclismo) em todas as entidades de treino; modalidades habilitadas por configuração (`Modalidades:Habilitadas = ["Corrida"]` no MVP) | Natação e ciclismo entram ligando a configuração e adicionando telas/regras, sem migração estrutural |
| PWA | `manifest.webmanifest` + **service worker** próprio (cache de assets e da agenda da semana) | Instalação na tela inicial e uso offline básico |
| Notificações | **Web Push (VAPID)** via pacote `WebPush` + e-mail de fallback | No iOS funciona só com o app instalado (iOS 16.4+) |
| Jobs agendados | `BackgroundService` simples (lembretes diários, recálculo de carga) | Evita dependência extra no MVP; Hangfire/Quartz se crescer |
| Código | Um projeto web organizado por **features** (vertical slices) + projeto de testes | Simples para começar; dá para extrair camadas depois |
| Infraestrutura | **Docker Compose** em dev (PostgreSQL + MinIO + Mailpit); produção no **Dokploy** com serviços separados (app, PostgreSQL, MinIO) e HTTPS pelo Traefik | Mesmas imagens em dev e produção; deploy em qualquer VPS com Dokploy |

### Estrutura de pastas proposta

```
CnEndurance.sln
docker-compose.yml           # dev: postgres + minio + mailpit (app roda via dotnet watch)
.env.prod.example            # variáveis da app em produção (Dokploy) — ver docs/DEPLOY.md
.env.example                 # toda a configuração por ambiente (o .env real fica fora do git) — ver 3.2
design/brand/                # logo e ícones-fonte (SVG) — ver seção 11
src/
  CnEndurance.Web/
    Dockerfile
    Data/                    # DbContext, configurações EF, migrations, seed
    Domain/                  # entidades, enums, value objects
    Features/
      Account/               # cadastro, login, perfis, consentimento LGPD
      Coaching/              # vínculo atleta ↔ treinador, convites, grupos
      Catalog/               # catálogo de treinos
      Plans/                 # planos de N semanas, copiar semana
      Prescription/          # prescrever / enviar / customizar
      Calendar/              # calendário + endpoints JSON do FullCalendar
      Feedback/              # execução, fotos, comentários, avaliação
      Goals/                 # provas e objetivos
      Load/                  # carga de treino e alertas
      Zones/                 # zonas de pace/FC e conversão
      Notifications/
      Privacy/               # exportar / excluir dados
    Infrastructure/          # storage S3/MinIO, e-mail, web push, jobs
    Pages/
    wwwroot/
      manifest.webmanifest
      sw.js
      icons/
tests/
  CnEndurance.Tests/           # xUnit + Testcontainers (Postgres e MinIO reais)
```

---

## 3. Infraestrutura com Docker

### 3.1 Ambiente de desenvolvimento

`docker-compose.yml` sobe só os serviços; a aplicação roda no host com `dotnet watch` (hot reload e debug no IDE):

```yaml
services:
  postgres:
    image: postgres:17
    environment:
      POSTGRES_DB: cnendurance
      POSTGRES_USER: cnendurance
      POSTGRES_PASSWORD: ${POSTGRES_PASSWORD:-dev_password}
    ports: ["5432:5432"]
    volumes: [pgdata:/var/lib/postgresql/data]
    healthcheck:
      test: ["CMD-SHELL", "pg_isready -U cnendurance"]
      interval: 5s

  minio:
    image: minio/minio:<tag fixa>          # fixar versão, nunca "latest"
    command: server /data --console-address ":9001"
    environment:
      MINIO_ROOT_USER: ${MINIO_ROOT_USER:-minioadmin}
      MINIO_ROOT_PASSWORD: ${MINIO_ROOT_PASSWORD:-minioadmin}
    ports: ["9000:9000", "9001:9001"]       # 9000 = API S3, 9001 = console
    volumes: [miniodata:/data]

  minio-init:                               # cria o bucket privado na primeira subida
    image: minio/mc:<tag fixa>
    depends_on: [minio]
    entrypoint: >
      /bin/sh -c "mc alias set local http://minio:9000 $${MINIO_ROOT_USER:-minioadmin} $${MINIO_ROOT_PASSWORD:-minioadmin} &&
                  mc mb --ignore-existing local/workout-photos &&
                  mc anonymous set none local/workout-photos"

  mailpit:                                  # caixa de e-mail falsa para dev
    image: axllent/mailpit
    ports: ["1025:1025", "8025:8025"]

volumes:
  pgdata:
  miniodata:
```

Comandos do dia a dia:

```bash
docker compose up -d                 # sobe postgres, minio, mailpit
dotnet ef database update            # aplica migrations
dotnet watch --project src/CnEndurance.Web
```

| Serviço | URL em dev |
|---|---|
| App | https://localhost:5001 |
| Console MinIO | http://localhost:9001 |
| Mailpit | http://localhost:8025 |

### 3.2 Configuração da aplicação

Toda configuração que muda por ambiente (conexões, URLs, senhas e chaves) vem de **variáveis de ambiente definidas num arquivo `.env`** na raiz do repositório. **Não há `appsettings.Development.json` / `appsettings.Production.json`**: o `appsettings.json` guarda só padrões sem segredo (logging, `AllowedHosts`).

```dotenv
# .env.example — copiar para .env e ajustar (o .env real fica fora do git)

# Docker Compose (postgres / minio)
POSTGRES_PASSWORD=dev_password
MINIO_ROOT_USER=minioadmin
MINIO_ROOT_PASSWORD=minioadmin

# Aplicação — "__" separa as seções da configuração do .NET
ASPNETCORE_ENVIRONMENT=Development
ConnectionStrings__Default=Host=localhost;Port=5432;Database=cnendurance;Username=cnendurance;Password=${POSTGRES_PASSWORD}
Storage__ServiceUrl=http://localhost:9000
Storage__Bucket=workout-photos
Storage__AccessKey=${MINIO_ROOT_USER}        # produção: usuário próprio do app, não o root
Storage__SecretKey=${MINIO_ROOT_PASSWORD}
Storage__ForcePathStyle=true                 # obrigatório para MinIO
Storage__PresignedUrlMinutes=15
```

Como o `.env` é carregado:

- **Docker Compose** lê o `.env` da raiz automaticamente para interpolar `${...}` no `docker-compose*.yml`; em produção o serviço `app` recebe as variáveis com `env_file: .env` (trocando `localhost` pelos nomes dos serviços: `Host=postgres`, `http://minio:9000`).
- **App rodando no host (`dotnet watch`)**: o pacote **`DotNetEnv`** carrega o `.env` no início do `Program.cs`, antes do builder, e o provider padrão de variáveis de ambiente do .NET faz o resto. Variáveis já definidas no processo têm prioridade sobre o arquivo:

```csharp
DotNetEnv.Env.TraversePath().NoClobber().Load();   // procura o .env subindo as pastas; não sobrescreve o que já existe
var builder = WebApplication.CreateBuilder(args);
```

- As seções são lidas com *Options* tipadas e validadas no start (`AddOptions<StorageOptions>().BindConfiguration("Storage").ValidateDataAnnotations().ValidateOnStart()`): uma variável faltando derruba a aplicação logo na subida, sem erro escondido em tempo de execução.
- `.env` no `.gitignore` e no `.dockerignore`; só o `.env.example` (sem segredos reais) vai para o git.
- Fotos nunca ficam públicas: o app gera **URL pré-assinada** de curta duração **depois** de checar a permissão do usuário.
- Em produção usar um usuário MinIO próprio do app (política só de leitura/escrita no bucket), não o root.

### 3.3 Produção

**Dokploy** numa VPS (ex.: Hetzner, DigitalOcean, Contabo, Oracle Cloud), um serviço por peça (detalhes em `docs/DEPLOY.md`):

- **app**: imagem construída pelo `Dockerfile` multi-stage (`sdk:10.0` → `aspnet:10.0`), usuário não-root, migrations aplicadas no start ou em job separado.
- **postgres** e **minio** como serviços próprios com volumes persistentes, **sem portas expostas** para a internet (só rede interna do Dokploy; o MinIO publica só a API S3 no domínio das fotos).
- **Traefik** do Dokploy como proxy reverso com **HTTPS automático** (Let's Encrypt) — obrigatório para PWA. Subdomínio separado para o MinIO, que serve as URLs pré-assinadas.
- Deploy: GitHub Actions → build da imagem → push para registry → deploy pela API do Dokploy.

> ⚠️ **Atenção ao MinIO:** a edição comunitária mudou de modelo de distribuição em 2025 (menos recursos no console e imagens oficiais sem atualização regular). Recomendações: **fixar a tag da imagem**, acompanhar atualizações de segurança, e — como o código fala apenas S3 via `IFileStorage` — manter a porta aberta para trocar por **Cloudflare R2, AWS S3, Garage ou SeaweedFS** só mudando configuração.

---

## 4. Modelo de domínio

### 4.0 Preparação multiesporte

Regras para o MVP de corrida não travar a chegada de natação e ciclismo:

- **`Modalidade`** (`Corrida | Natacao | Ciclismo`) existe em `WorkoutTemplate`, `TrainingPlanItem`, `ScheduledWorkout`, `AthleteZones`, `AthleteGoal` e no `Foco` do vínculo. No MVP só `Corrida` é aceita pelas telas e validações.
- **Tipos de treino por modalidade** em tabela/enum próprio (ex.: corrida: Rodagem, Intervalado…; ciclismo: Endurance, Sweet Spot…; natação: Técnica, Séries…). O `Tipo` do treino é validado contra a modalidade.
- **Estrutura do treino (jsonb) genérica**: passos, repetições, duração e alvo servem para os três esportes; cada modalidade só acrescenta tipos de alvo (ver §4.6).
- **Zonas por atleta e por modalidade**: uma linha de `AthleteZones` por modalidade, com a referência própria de cada esporte (corrida: pace de limiar/FC; ciclismo: FTP/FC; natação: CSS).
- **Execução** com campos comuns (distância, duração, FC, RPE, sensação, dor) + `MetricasEspecificas (jsonb)` por modalidade (ex.: potência e cadência no ciclismo, braçadas no natação).
- **Carga (sRPE)** já é comum aos três esportes; volume semanal é mostrado separado por modalidade.
- **Formatação por modalidade** no `UnitFormatter`: pace min/km ou min/mi (corrida), velocidade km/h ou mph (ciclismo), pace por 100 m ou 100 jd (natação).
- Treinadores declaram as **modalidades que atendem** no perfil; a busca de treinador filtra por modalidade.
- **Fortalecimento** (musculação/força) é uma quarta modalidade, fora do endurance: sem zonas, pace nem distância; passos
  de exercício com séries, repetições/tempo, carga (sempre em kg) e descanso. Ver `docs/PLANO-FORTALECIMENTO.md`.

### 4.1 Usuários, perfis e vínculo

**ApplicationUser** (Identity)
`Id, Nome, Email, Telefone?, FotoPerfilKey?, DataNascimento?, UnidadeDistancia (Km | Milha, padrão Km), Tema (Sistema | Claro | Escuro), ConsentimentoDadosSaudeEm?, TermosAceitosVersao, CriadoEm`

**AthleteProfile** (1:1 opcional)
`UserId, Objetivo (texto), NivelExperiencia, Sexo?, PesoKg?, ObservacoesSaude?`

**AthleteZones** — referências para conversão de zonas (**1 por atleta por modalidade**, editável pelo atleta **e** pelo treinador)
`AthleteId, Modalidade, PaceLimiarSegKm? (corrida), FtpWatts? (ciclismo, futuro), CssSeg100m? (natação, futuro), FcLimiar?, FcMax?, FcRepouso?, MetodoFc (PercentualMax | Karvonen | Limiar), Zonas (jsonb, opcional para sobrescrever limites), AtualizadoEm, AtualizadoPorId`

**CoachProfile** (1:1 opcional)
`UserId, Bio, Cref? (informativo, sem validação), Modalidades[] (no MVP: Corrida), Especialidades, CodigoConvite (único, regenerável), AceitandoAlunos (bool), ModeloZonasPadrao (jsonb), CorNoCalendario`
- Papel de treinador **com aprovação**: o usuário envia uma **SolicitacaoTreinador** (bio, CREF opcional, modalidades, especialidades, mensagem) e um usuário com papel **Admin** aprova ou recusa (com motivo). A aprovação cria o `CoachProfile` com os dados da solicitação. Pré-requisito: e-mail confirmado. Treinadores anteriores a essa regra continuam ativos.

**SolicitacaoTreinador**
`Id, UserId, Bio?, Cref?, Modalidades[], Especialidades?, Mensagem?, Status (Pendente | Aprovada | Recusada | Cancelada), CriadoEm, DecididoEm?, DecididoPorId?, MotivoRecusa?`
- Índice único parcial: uma `Pendente` por usuário. Pendente não expira; recusa não impede um novo pedido.
- Admin vem da configuração `Admin:Emails` (concedido a contas com e-mail confirmado, no startup, na confirmação de e-mail e no login).

**CoachingRelationship** — vínculo / solicitação
`Id, AthleteId, CoachId, Status (Pending | Active | Rejected | Cancelled | Ended), Origem (Busca | Convite), Modalidades[] (no MVP: Corrida), Foco? (texto livre, ex.: "Fortalecimento", "Maratona"), MensagemSolicitacao?, SolicitadoEm, RespondidoEm?, EncerradoEm?`
- Índice único parcial: um vínculo `Pending`/`Active` por par atleta–treinador.
- **Um atleta pode ter vários treinadores ativos ao mesmo tempo.** Um treinador não pode se vincular a si mesmo.

**AthleteGroup** / **AthleteGroupMember**
`Group: Id, CoachId, Nome, Cor, Descricao` · `Member: GroupId, AthleteId, AdicionadoEm`
- Só atletas com vínculo ativo; ao encerrar vínculo o atleta sai dos grupos.

### 4.2 Catálogo, planos e prescrição

**WorkoutTemplate** — item do catálogo
`Id, CoachId, Modalidade, Nome, Tipo, Descricao, Estrutura (jsonb), DistanciaEstimadaM?, DuracaoEstimadaSeg?, Tags[], Arquivado, CriadoEm, AtualizadoEm`

**TrainingPlan** — plano de N semanas (modelo reutilizável)
`Id, CoachId, Nome, Descricao, NumeroSemanas, Objetivo (ex.: "21k sub 2h"), Tags[], Arquivado`

**TrainingPlanItem**
`Id, PlanId, Semana (1..N), DiaSemana (seg..dom), Ordem, TemplateId?, Modalidade, Nome, Tipo, Descricao, Estrutura (jsonb)`
- Itens também são **snapshot**: editar um modelo do catálogo não altera o plano.

**ScheduledWorkout** — treino prescrito (o que aparece no calendário)
`Id, AthleteId, CoachId, Data (DateOnly), Ordem, TemplateId?, PlanAssignmentId?, AssignmentBatchId?, Modalidade, Nome, Tipo, Descricao, Estrutura (jsonb), Customizado (bool), NotaDoTreinador?, Status (Planned | Completed | Partial | Skipped), CriadoEm, AtualizadoEm`

**AssignmentBatch** — registro de um envio em massa (treino avulso ou cópia de semana)
`Id, CoachId, Origem (Template | CopiaSemana), TemplateId?, Destinatarios (atletas/grupos), CriadoEm`
- Permite ver para quem foi enviado e **desfazer** o envio (remove os treinos ainda `Planned`).

**PlanAssignment** — aplicação de um plano a um atleta
`Id, PlanId, AthleteId, CoachId, DataInicio, CriadoEm`

### 4.3 Execução, feedback e carga

**WorkoutExecution** (1:1 com ScheduledWorkout)
`ScheduledWorkoutId, ConcluidoEm, DistanciaRealM?, DuracaoRealSeg?, PaceMedioSegKm?, FcMedia?, Rpe (0–10), Sensacao (1–5: 😫 a 😄), TeveDor (bool), DorLocal?, DorIntensidade (0–10)?, Comentario, CargaSrpe (calculada = RPE × minutos), MetricasEspecificas (jsonb, por modalidade — vazio na corrida do MVP), LinkAtividadeExterna?, FonteDados (Manual | Strava)`

**WorkoutPhoto**
`Id, ScheduledWorkoutId, UploadedById, ChaveArquivo, ChaveMiniatura, Largura, Altura, TamanhoBytes, CriadoEm`
- Limites: **até 5 fotos por treino** e **até 10 MB por arquivo** enviado (validado no navegador e no servidor). Formatos aceitos: JPEG, PNG, WebP e HEIC/HEIF (iPhone; convertido para JPEG). Após a compressão a foto fica em ~300–800 KB.
- Retenção: as fotos ficam enquanto a conta existir; são apagadas na exclusão da conta.

**WorkoutComment** — conversa no treino
`Id, ScheduledWorkoutId, AutorId, Texto, CriadoEm, EditadoEm?`

**CoachReview** (1:1 com ScheduledWorkout)
`ScheduledWorkoutId, CoachId, Nota (1–5), ComentarioAvaliacao, CriadoEm`

**LoadAlert** — alertas de carga e saúde
`Id, AthleteId, CoachId, Tipo (AumentoBruscoVolume | AumentoBruscoCarga | DorRelatada | SequenciaNaoRealizados), Detalhe, CriadoEm, ResolvidoEm?`

### 4.4 Provas e objetivos

**AthleteGoal**
`Id, AthleteId, Tipo (Prova | Objetivo), Modalidade (Corrida | Natacao | Ciclismo | Triathlon | Duathlon), Nome, Data?, DistanciaM?, TempoAlvoSeg?, Local?, Prioridade (A | B | C), Resultado (TempoSeg?, Comentario?), CriadoPorId`
- Provas aparecem no calendário do atleta e do treinador com destaque.

### 4.5 Notificações

**Notification** `Id, UserId, Tipo, Titulo, Mensagem, Url, LidaEm?, CriadoEm`
**PushSubscription** `Id, UserId, Endpoint, P256dh, Auth, UserAgent, CriadoEm`

### 4.6 Estrutura do treino (jsonb)

Formato único para catálogo, itens de plano e treino prescrito:

```json
{
  "passos": [
    { "tipo": "aquecimento", "duracao": { "tipo": "tempo", "valor": 900 }, "alvo": { "tipo": "zona", "valor": "Z1-Z2" } },
    { "tipo": "repeticao", "vezes": 6, "passos": [
        { "tipo": "tiro",        "duracao": { "tipo": "distancia", "valor": 800 }, "alvo": { "tipo": "zona", "valor": "Z5" } },
        { "tipo": "recuperacao", "duracao": { "tipo": "tempo", "valor": 120 },   "alvo": { "tipo": "livre" } }
    ]},
    { "tipo": "desaquecimento", "duracao": { "tipo": "tempo", "valor": 600 }, "alvo": { "tipo": "zona", "valor": "Z1" } }
  ],
  "observacoes": "Manter cadência alta nos tiros."
}
```

- `duracao.tipo`: `tempo` (s) | `distancia` (m) | `livre`
- `alvo.tipo` (MVP): `zona` | `pace` (s/km, min/max) | `fc` (bpm) | `rpe` | `livre`
- `alvo.tipo` previstos para depois: `potencia` (W ou %FTP) e `cadencia` (rpm) no ciclismo; `pace100m` (s/100 m) no natação; passos de natação também ganham `estilo` (crawl, costas…) e `equipamento` (palmar, pull buoy…).
- Paces armazenados em **segundos por km** (inteiro); `mm:ss/km` só na tela.
- Tipos de treino de corrida (MVP): Rodagem, Regenerativo, Longão, Intervalado, Tempo Run, Fartlek, Subida, Prova, Fortalecimento, Descanso.

### 4.7 Decisões-chave

**a) Cópia na atribuição (snapshot).** Ao enviar um treino do catálogo (ou aplicar um plano, ou copiar uma semana), o conteúdo é **copiado** para cada `ScheduledWorkout`, guardando a origem só como referência.
- Customizar = editar a cópia do atleta → `Customizado = true`; modelo e outros atletas não mudam.
- Editar o modelo **não altera** treinos já prescritos. Opcional: "aplicar alterações aos treinos futuros não customizados".

**b) Zonas resolvidas na exibição, não na gravação.** O treino guarda `"alvo": {"tipo": "zona", "valor": "Z4"}`; ao exibir, o `ZoneResolver` usa o `AthleteZones` **atual** do atleta e mostra, por exemplo, *"Z4 · 4:35–4:50/km · 162–171 bpm"*.
- Atualizou o teste de limiar → todos os treinos futuros já refletem o novo pace, sem reenviar nada.
- Atleta sem zonas cadastradas → mostra só a zona e um aviso para o treinador preencher.
- O treinador ainda pode usar pace/FC fixos quando quiser.
- Modelo de zonas padrão (configurável por treinador), por % do pace de limiar:

| Zona | Nome | Pace (% do limiar)* | FC (% FC limiar) |
|---|---|---|---|
| Z1 | Regenerativo | > 129% | < 81% |
| Z2 | Aeróbico | 114–129% | 81–89% |
| Z3 | Moderado | 106–113% | 90–93% |
| Z4 | Limiar | 99–105% | 94–99% |
| Z5 | VO2 / Anaeróbico | < 99% | ≥ 100% |

\* % sobre o tempo por km (maior % = mais lento). Valores iniciais; ajustáveis.

**c) Carga de treino.**
- **sRPE** por treino = RPE × duração (min). **Carga semanal** = soma do sRPE (soma todas as modalidades); **volume semanal** = km realizados, **separado por modalidade** (1 km nadando ≠ 1 km correndo).
- Alertas (geram `LoadAlert` e notificação ao treinador):
  - volume ou carga da semana > **+15%** em relação à média das 3 semanas anteriores;
  - **dor relatada** em qualquer treino (imediato);
  - **3 treinos seguidos** não realizados.
- Limiares configuráveis por treinador. É um apoio à decisão, não diagnóstico.
- A carga é calculada sobre **todos** os treinos do atleta (de todos os treinadores), e os alertas vão para **todos os treinadores ativos**.

**d) Vários treinadores por atleta.**
- O calendário do atleta mostra os treinos de todos os treinadores, com a **cor e o nome do treinador** em cada um.
- Cada treinador vê **o calendário completo** do atleta (para não sobrecarregar a semana), mas os treinos de outros treinadores aparecem **somente leitura e resumidos** (tipo, duração/distância, status). Execução, fotos, conversa e avaliação de um treino ficam visíveis só para o treinador que o prescreveu.
- Ao criar um treino num dia que já tem treino de outro treinador, mostrar aviso ("Já existe Fortalecimento de Fulano neste dia").
- Zonas e provas do atleta são **compartilhadas** entre os treinadores; cada alteração registra quem fez.
- Encerrar o vínculo com um treinador não afeta os demais.

**e) Unidades (km e milhas).**
- Tudo é gravado em metros, segundos e s/km. Cada usuário escolhe `Km` ou `Milha` no perfil.
- O treinador prescreve na unidade dele (ex.: "6 × 800 m" ou "6 × 0,5 mi") e o atleta vê na unidade dele (pace convertido: `4:00/km` ⇄ `6:26/mi`).
- Distâncias de tiros em metros (400 m, 800 m) continuam em metros nas duas unidades — é a convenção das pistas.
- Formatação centralizada num único `UnitFormatter` (com testes), usado em todas as telas, nos gráficos e no `ZoneResolver`.

---

## 5. Regras de acesso (autorização)

Autorização **baseada em recurso** (`IAuthorizationHandler`) e consultas sempre filtradas pelo usuário logado — nunca confiar só no ID da URL.

| Ação | Quem pode |
|---|---|
| Ver calendário, provas, zonas e carga de um atleta | O próprio atleta; qualquer treinador com vínculo **Active** |
| Ver detalhes de um treino (execução, fotos, conversa, avaliação) | O atleta dono e **o treinador que prescreveu** |
| Criar treinos para um atleta | **Somente treinadores** com vínculo ativo |
| Cadastrar treino próprio (no próprio calendário) | O atleta (papel Atleta), só para si — `CoachId == AthleteId`, sem modelo/plano/lote |
| Editar / excluir / remarcar / duplicar treino | Quem criou: o treinador que prescreveu (com vínculo ativo) ou, no treino próprio, só o atleta. O atleta **nunca** altera treino enviado pelo treinador |
| Editar zonas do atleta | O atleta e qualquer treinador vinculado (registra quem alterou) |
| Cadastrar provas/objetivos | O atleta e qualquer treinador vinculado |
| Registrar execução, enviar fotos | Somente o atleta dono do treino |
| Comentar no treino | Atleta dono e treinador que prescreveu |
| Avaliar (nota) | Treinador que prescreveu, após execução registrada. Treino próprio do atleta não tem avaliação |
| Catálogo, planos, grupos | Somente o treinador dono |
| Ver fotos | URL pré-assinada de curta duração gerada após checar permissão — **bucket sempre privado** |

Treino próprio do atleta: os treinadores ativos veem só o **resumo** no calendário do aluno (como treinos de outros treinadores) e ele entra na carga do atleta; detalhes, conversa e avaliação ficam só com o atleta, e criar/alterar/excluir/registrar não notifica ninguém.

Ao encerrar um vínculo, o treinador **perde todo o acesso** aos dados do atleta, inclusive aos treinos antigos que ele mesmo prescreveu; o atleta mantém o histórico completo. Se o vínculo for refeito depois, o acesso volta.

---

## 6. Telas (Razor Pages)

### Comum
- Landing page + "Instalar app" (instruções Android e iOS)
- Cadastro (sempre como Atleta) com aceite de termos e **consentimento para dados de saúde**; login; esqueci a senha; confirmação de e-mail
- Meu perfil (solicitar o perfil de treinador / ativar o de atleta, dados de atleta, zonas, dados de treinador, **unidade km/milhas**, tema claro/escuro)
- Seletor de modo para quem tem os dois papéis ("Modo Atleta" / "Modo Treinador")
- Central de notificações
- Administração (`/admin/treinadores`, só Admin): fila de solicitações de treinador, histórico e lista de todos os treinadores
- **Privacidade**: exportar meus dados (JSON + fotos em ZIP), excluir minha conta

### Atleta
- **Hoje**: treino do dia com alvos já convertidos para o seu pace/FC + próximos treinos + contagem para a próxima prova
- **Calendário**: treinos e provas; cores por tipo e status
- **Detalhe do treino**: passos com zona → pace/FC, nota do treinador → "Registrar treino"
- **Registrar treino**: concluído/parcial/não fiz, distância, tempo, RPE, sensação, dor (local e intensidade), comentário, fotos
- **Minhas provas e objetivos**
- **Minhas zonas**: limiar/FC e tabela de zonas calculada
- **Meu progresso**: volume e carga semanais (planejado × realizado)
- **Meus treinadores**: lista de treinadores ativos (com foco e cor), buscar treinador, abrir link de convite, status das solicitações, encerrar vínculo com cada um

### Treinador
- **Painel**: solicitações pendentes, **alertas de carga/dor**, treinos aguardando avaliação, atletas sem treino na próxima semana, provas próximas dos atletas
- **Meus atletas**: lista com filtros por grupo; ficha do atleta (zonas, provas, carga, calendário)
- **Convite**: link `/convite/{codigo}` + **QR code** para compartilhar (WhatsApp, Instagram, impresso); regenerar código
- **Grupos**: criar grupos, adicionar/remover atletas
- **Calendário do atleta**: criar treino, arrastar para remarcar, duplicar, excluir, **copiar semana** (para outra semana, para outro atleta ou grupo); treinos de outros treinadores aparecem resumidos e somente leitura
- **Catálogo**: CRUD de modelos com editor de passos e alvos por zona/pace/FC/RPE
- **Planos**: montar plano de N semanas em grade (semana × dia), aplicar a atletas/grupos a partir de uma data
- **Enviar treino**: modelo → atletas e/ou grupos → data(s) → pré-visualização por atleta (com paces convertidos) → enviar / desfazer
- **Avaliar treino**: execução, fotos, nota 1–5, comentário, conversa
- **Carga do atleta**: gráfico semanal de volume e sRPE, histórico de alertas

---

## 7. PWA — detalhes e cuidados

- `manifest.webmanifest`: `name`, `short_name`, `start_url: "/"`, `display: "standalone"`, `theme_color`, ícones 192/512 + *maskable*; `apple-touch-icon` e metas `apple-mobile-web-app-*`.
- **Service worker**: *cache-first* para assets versionados; *network-first* com fallback para "Hoje" e "Calendário" (treinos da semana sem sinal); página offline amigável.
- **Upload de fotos**: `<input type="file" accept="image/*" multiple>`; compressão no navegador; envio para o servidor, que remove EXIF/GPS, gera miniatura e grava no MinIO.
- **Link de convite** abre direto no app instalado (dentro do `scope` do manifest); se não estiver logado, leva ao cadastro e conclui a solicitação depois.
- **iOS — limitações**: instalação só pelo Safari ("Adicionar à Tela de Início"); push só com app instalado e iOS ≥ 16.4, pedido a partir de um toque; sem *background sync*; cache pode ser limpo após semanas sem uso.
- Android: `beforeinstallprompt` para botão "Instalar".
- HTTPS obrigatório (dev: `dotnet dev-certs https --trust`; produção: Traefik do Dokploy).

---

## 8. Roadmap

### Fase 0 — Fundação e Docker (≈1 semana)
- [x] Solution, projeto Razor Pages .NET 10, projeto de testes
- [x] `docker-compose.yml` (PostgreSQL 17, MinIO + criação do bucket, Mailpit) e `.env.example`
- [x] EF Core + Npgsql, convenção *snake_case* (`EFCore.NamingConventions`), primeira migration
- [x] `IFileStorage` com implementação S3/MinIO (`AWSSDK.S3`, path-style) + URL pré-assinada
- [x] Identity com cookies, roles Athlete/Coach, confirmação de e-mail via Mailpit
- [x] Identidade visual (seção 11): tokens CSS preto/laranja (tema escuro padrão + claro), fontes Saira + Inter hospedadas localmente, Bootstrap Icons
- [x] Enum `Modalidade` e configuração `Modalidades:Habilitadas = ["Corrida"]` desde a primeira migration
- [x] Layout mobile-first com navegação inferior estilo app
- [x] Manifest + service worker mínimo + ícones de `design/brand/icons/` → app instalável
- [x] Serilog, health checks (banco e MinIO), `Dockerfile` da aplicação
- [ ] Configuração via `.env` (`DotNetEnv` no `Program.cs`, `env_file` no compose de produção) e *Options* validadas no start — sem `appsettings.{Ambiente}.json`

### Fase 1 — Perfis, vínculo, convites e grupos (≈1,5 semana)
- [x] Cadastro com papel(éis), termos e consentimento de dados de saúde (treinador sem aprovação)
- [x] Perfil de atleta/treinador, ativar segundo papel, preferência **km/milhas** e tema
- [x] `UnitFormatter` (km ⇄ milhas, pace) com testes
- [x] Busca de treinador + **link e QR code de convite**
- [x] Solicitação → aceitar/recusar/cancelar/encerrar vínculo, **vários treinadores ativos por atleta**
- [x] **Grupos de atletas**
- [x] Handlers de autorização + testes de acesso indevido

### Fase 2 — Zonas, catálogo e prescrição (≈2,5 semanas)
- [x] **Zonas do atleta** + modelo padrão do treinador + `ZoneResolver` (com testes unitários)
- [x] CRUD do catálogo com editor de passos (htmx) e alvos por zona/pace/FC/RPE
- [x] Estimativa automática de distância/duração
- [x] Treino avulso no calendário do atleta
- [x] Envio para vários atletas **e grupos** (snapshot + AssignmentBatch + desfazer)
- [x] Customização por atleta, duplicar, remarcar, excluir

### Fase 3 — Calendário, provas e planos (≈2 semanas)
- [x] Endpoint JSON de eventos por período (filtrado por permissão; treinos de outros treinadores resumidos)
- [x] FullCalendar: mês/semana/lista; arrastar para remarcar; cor por treinador/tipo; aviso de conflito no mesmo dia
- [x] Tela "Hoje" do atleta
- [x] **Provas e objetivos** no calendário
- [x] **Copiar semana** (mesma pessoa, outro atleta, grupo)
- [x] **Planos de N semanas**: editor em grade e aplicação a atletas/grupos

### Fase 4 — Execução, feedback e carga (≈2 semanas)
- [x] Registro de execução (RPE, sensação, dor, métricas, comentário)
- [x] Upload de fotos para o MinIO: compressão no cliente, conversão HEIC (no navegador), miniatura, remoção de EXIF, **máx. 5 fotos × 10 MB**
- [x] Conversa atleta ↔ treinador e avaliação do treinador
- [x] **Carga de treino**: sRPE, volume/carga semanal, gráficos
- [x] **Alertas** (aumento brusco, dor, treinos não realizados) no painel do treinador

### Fase 5 — Notificações e polimento (≈1 semana)
- [x] Notificações in-app
- [x] Web Push (VAPID): novo treino, lembrete do treino de amanhã, treino registrado, avaliação/comentário, alertas
- [x] E-mail para solicitações de vínculo
- [x] Cache offline da semana, tela offline
- [ ] Acessibilidade e testes em aparelhos reais (Android Chrome, iPhone Safari) — E2E em viewport de celular (Playwright) feito; falta rodada em aparelhos reais e auditoria de acessibilidade

### Fase 6 — LGPD e produção (≈1,5 semana)
- [x] Exportar dados (JSON + ZIP de fotos) e excluir conta (inclui apagar objetos no MinIO)
- [x] Política de privacidade e termos; registro de consentimento
- [x] Produção no Dokploy (HTTPS pelo Traefik), usuário MinIO restrito, portas internas fechadas
- [x] CI/CD (GitHub Actions → registry → Dokploy), rate limiting, monitoramento (OpenTelemetry; Sentry fora do MVP)

**Estimativa do MVP (fases 0–6): 11–13 semanas** para uma pessoa em tempo parcial-alto.

### Fase 7 — Pós-MVP: integrações e negócio
- [ ] **Integração com Strava**: OAuth, importar atividade e preencher distância/tempo/pace/FC (`FonteDados = Strava`); atleta só adiciona sensação e fotos. Já importar a modalidade da atividade.
- [ ] **Exportar treino para relógio**: arquivo `.FIT` de treino estruturado; depois integrações Garmin Connect / Coros
- [ ] **Monetização**: assinatura do treinador por nº de atletas e/ou cobrança da mensalidade do aluno (Pix recorrente / Asaas / Stripe)

### Fase 8 — Ciclismo (≈3 semanas)

> Plano detalhado em `docs/PLANO-CICLISMO.md` (zonas Coggan por FTP, potência em % do FTP, volume em tempo, marcação Indoor no lugar do tipo Rolo).

- [x] Habilitar `Ciclismo` (flag em dev e testes; produção liga por `Modalidades:Habilitadas`); tipos de treino (Recuperação, Endurance, Longo, Tempo, Sweet Spot, Limiar, VO2máx, Sprint, Prova) e marcação Indoor/rolo
- [x] Zonas por **FTP** (potência, 7 zonas Coggan) e FC; teste de 20 min como ajuda de cálculo do FTP
- [x] Prescrição **por potência** (zona de potência ou % do FTP, com watts pelo FTP atual) **ou por zona de FC**; cadência por passo; velocidade em km/h ou mph
- [x] Execução: potência média/normalizada, cadência, elevação (`MetricasEspecificas`)
- [x] Carga e alerta de volume do ciclismo em horas; resumo da semana por modalidade
- [ ] C2: modelo de zonas de ciclismo do treinador, IF/TSS; C3: exportar `.zwo`/`.fit` e Strava (ver `docs/PLANO-CICLISMO.md`)

### Fase 9 — Natação (≈3 semanas)
- [ ] Habilitar `Natacao`; tipos (Técnica, Aeróbico, Limiar/CSS, Velocidade, Recuperação, Águas abertas)
- [ ] Zonas por **CSS** (Critical Swim Speed) e pace por 100 m / 100 jd; piscina de 25 m / 50 m / jardas
- [ ] Editor de séries de natação: estilo, equipamento, intervalo de saída ("10 × 100 m saindo a cada 1:50")
- [ ] Execução: distância, tempo, pace/100 m, braçadas (opcional)

### Fase 10 — Triathlon e multiesporte (≈2 semanas)
- [ ] Treinos combinados (**brick**: bike + corrida em sequência)
- [ ] Calendário e carga semanal consolidados por modalidade (horas e volume de cada esporte)
- [ ] Provas de triathlon/duathlon com metas por segmento
- [ ] Planos multiesporte e filtro de treinadores por modalidade

---

## 9. Testes

- **Unitários**: `ZoneResolver`, `UnitFormatter` (km ⇄ milhas), cálculo de pace/estimativas, sRPE e regras de alerta, regras de vínculo, snapshot/customização, cópia de semana e aplicação de plano (datas, semanas parciais).
- **Integração** (xUnit + `WebApplicationFactory` + **Testcontainers** com PostgreSQL e MinIO reais): fluxos completos e **testes de autorização** (atleta A não vê dados do atleta B; treinador sem vínculo recebe 403/404; treinador B não vê fotos/execução/conversa do treino do treinador A; treinador com vínculo encerrado perde acesso ao histórico; atleta não consegue criar treino; 6ª foto e arquivo > 10 MB são rejeitados; URL de foto não é gerada sem permissão).
- **Preparação multiesporte**: validação de `Tipo` × `Modalidade`; com `Modalidades:Habilitadas = ["Corrida"]`, criar treino de outra modalidade é rejeitado.
- **E2E** (Playwright, opcional): convite → vínculo → prescrição por zona → execução com foto → avaliação, em viewport de celular.

---

## 10. Decisões de produto (respostas às perguntas em aberto)

| # | Pergunta | Decisão | Onde impacta |
|---|---|---|---|
| 1 | Atleta com mais de um treinador ativo? | **Sim** | §4.1, §4.7 d, §5, calendário |
| 2 | Cadastro de treinador precisa de aprovação? | **Sim** (revisto em 2026-12-15): solicitação pelo perfil, aprovada por um Admin; CREF opcional e informativo | §4.1, `docs/PLANO-APROVACAO-TREINADOR.md` |
| 3 | Atleta cria treinos próprios? | **Não**, só treinadores prescrevem | §1, §5 |
| 4 | Treinador vê treinos antigos após o fim do vínculo? | **Não** | §5 |
| 5 | Limites de fotos | **5 fotos por treino, 10 MB por arquivo** | §4.3, Fase 4 |
| 6 | Unidades | **Km e milhas**, preferência por usuário | §2, §4.7 e |
| 7 | Hospedagem de produção | Fora do escopo por enquanto; o plano mantém Docker Compose portátil (§3.3) | — |
| 8 | Nome e identidade | **CN Endurance**, preto e laranja, a partir do logo enviado | §11 |
| 9 | Modalidades | **Corrida, natação e ciclismo**; MVP só corrida, modelo preparado para as demais | §1, §4.0, Fases 8–10 |

Sem perguntas em aberto no momento.

---

## 11. Identidade visual — preto e laranja

### 11.1 Logo e arquivos

Base: logo enviado `design/logo1.jpg` (monograma "CN" com traços de velocidade + "CN ENDURANCE" e os ícones de natação, ciclismo e corrida). O `design/logo.jpg` (variante "CANAR ENDURANCE") fica como referência e **não é usado**.

Gerados a partir do `logo1.jpg` (fundo removido, versões para fundo claro e escuro):

| Arquivo | Uso |
|---|---|
| `design/brand/logo-light.png` | Logo completo, fundo transparente, para fundos claros (C preto) |
| `design/brand/logo-dark.png` | Logo completo, fundo transparente, para fundos escuros (C branco) |
| `design/brand/monogram-light.png` / `monogram-dark.png` | Só o "CN", para cabeçalho, splash e avatar padrão |
| `design/brand/icons/icon-192.png`, `icon-512.png` | Ícones do manifest (`purpose: any`) — fundo preto, C branco, N laranja |
| `design/brand/icons/icon-maskable-192.png`, `icon-maskable-512.png` | Ícones *maskable* do Android (arte dentro da zona segura de 80%) |
| `design/brand/icons/apple-touch-icon.png` (180×180) | Ícone do iPhone (sem transparência) |
| `design/brand/icons/favicon.ico` (16/32/48), `favicon-32.png` | Navegador |
| `design/brand/icons/icon-light-512.png` | Variante em fundo branco (materiais impressos, alternativa) |

> Para regenerar: `python design/brand/generate_icons.py design/logo1.jpg design/brand` (requer Pillow e NumPy).
>
> Os arquivos são **raster derivados de um JPG de 1600 px**: servem para o app e para o MVP. Para impressão grande ou ajustes finos, pedir ao designer o logo **vetorial (SVG/AI/PDF)** e regenerar os ícones.

### 11.2 Conceito

- **Nome:** CN Endurance. Na interface: "CN Endurance"; em logotipo e títulos de impacto: "CN ENDURANCE" em itálico.
- **Símbolo:** monograma **CN** inclinado, com traços de velocidade — movimento e intensidade. Os três ícones (natação, ciclismo, corrida) resumem o escopo endurance; enquanto só corrida estiver ativa, aparecem só no logo completo, nunca como funcionalidade.
- **Tom de voz:** português do Brasil, direto, próximo e motivador sem exagero. Ex.: *"Treino de hoje: 8 km leves. Bora?"*, *"Treino registrado! Seu treinador vai ver em breve."*
- **Slogan (provisório):** *"Seu treino, do plano à linha de chegada."*

### 11.3 Cores

Laranja amostrado do logo: **`#FD5602`**. Preto da marca: **`#0A0A0A`**. **O tema padrão é o escuro** (preto com laranja); o tema claro fica como opção no perfil.

| Token | Escuro (padrão) | Claro | Uso |
|---|---|---|---|
| `--cn-brand` | `#FD5602` | `#FD5602` | Laranja CN: botões principais, destaques, gráficos, ícone ativo |
| `--cn-on-brand` | `#0A0A0A` | `#0A0A0A` | Texto **sobre** o laranja (preto: contraste 6,1:1) |
| `--cn-brand-text` | `#FD5602` | `#C2410C` | Laranja usado **como texto/link** (6,1:1 no preto; 5,2:1 no branco) |
| `--cn-bg` | `#0A0A0A` | `#F5F5F5` | Fundo da página |
| `--cn-surface` | `#161616` | `#FFFFFF` | Cartões |
| `--cn-surface-2` | `#1F1F1F` | `#F0F0F0` | Campos, cartões aninhados |
| `--cn-border` | `#2A2A2A` | `#E5E5E5` | Bordas e divisores |
| `--cn-text` | `#F5F5F5` | `#0A0A0A` | Texto principal |
| `--cn-text-muted` | `#A3A3A3` | `#525252` | Texto secundário |
| `--cn-success` | `#34D27B` | `#16A34A` | Treino concluído |
| `--cn-warning` | `#F5B544` | `#B45309` | Treino parcial, alertas de carga |
| `--cn-danger` | `#F26B6B` | `#DC2626` | Não realizado, dor, erros |

> Regra de contraste: **texto branco sobre o laranja não passa** no WCAG AA (≈3,2:1). Botões laranja usam **texto preto**; no tema claro, laranja como texto usa `#C2410C`.

**Zonas** (sempre com o rótulo "Z1…Z5", nunca só a cor):

| Z1 | Z2 | Z3 | Z4 | Z5 |
|---|---|---|---|---|
| `#94A3B8` cinza-azulado | `#3B82F6` azul | `#22C55E` verde | `#F59E0B` âmbar | `#EF4444` vermelho |

(Z4 em âmbar para não se confundir com o laranja da marca.)

**Tipos de treino de corrida** (etiqueta no calendário): Regenerativo `#94A3B8` · Rodagem `#3B82F6` · Longão `#8B5CF6` · Tempo Run `#F59E0B` · Intervalado `#EF4444` · Fartlek `#EAB308` · Subida `#A16207` · Prova `#FD5602` · Fortalecimento `#14B8A6` · Descanso `#525252`.

**Modalidades** (quando natação e ciclismo entrarem): ícone próprio de cada esporte (como no logo) + cor de apoio — Corrida `#FD5602`, Ciclismo `#D946EF` (ver `DESIGN.md`), Natação `#06B6D4`.

**Status:** Planejado = contorno neutro · Concluído = ✓ verde · Parcial = ◐ âmbar · Não realizado = ✕ vermelho (ícone + cor, por acessibilidade).

Com vários treinadores, cada treinador tem uma `CorNoCalendario` própria, exibida como ponto/avatar no cartão do treino, separada da cor do tipo.

### 11.4 Tipografia

- **Saira** (normal, 700–800; era itálico até a v0.5): títulos, botões de destaque e números grandes ("8,0 km", "4:35/km") — conversa com o letreiro itálico e quadrado do logo.
- **Inter** (400–600): textos e interface; números com `font-variant-numeric: tabular-nums` para paces e tempos alinhados.
- Ambas com licença SIL OFL, **hospedadas localmente** (`wwwroot/fonts`, woff2) para funcionar offline no PWA.

### 11.5 Componentes e estilo

- Bootstrap 5 customizado via variáveis CSS (`--bs-primary` → `--cn-brand`, `--bs-body-bg` → `--cn-bg`, `--bs-border-radius` → `12px`), `data-bs-theme="dark"` por padrão.
- Visual esportivo: cartões escuros com borda sutil, detalhes em laranja (barra lateral do treino do dia, aba ativa, progresso), cantos de 12 px; botões principais largos e com altura mínima de 44 px.
- Detalhe gráfico opcional: **faixas diagonais laranja** (inspiradas nos traços de velocidade do logo) em cabeçalhos e na tela de login — com moderação.
- **Navegação inferior** com 4–5 itens: Hoje · Calendário · (Registrar / Atletas) · Notificações · Perfil; item ativo em laranja.
- Ícones: **Bootstrap Icons** (MIT).
- Manifest: `name: "CN Endurance"`, `short_name: "CN Endurance"`, `background_color` e `theme_color` `#0A0A0A`.
