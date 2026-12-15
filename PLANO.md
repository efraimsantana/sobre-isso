# SobreIsso — Plano da PWA de Prescrição de Treinos de Corrida

> App: **SobreIsso** (nome definitivo).
> Stack: **.NET 10 · ASP.NET Core Razor Pages · EF Core 10 + Npgsql · PostgreSQL · MinIO (S3) · Docker · PWA**
>
> **Histórico**
> - v1 — plano inicial.
> - v2 — infraestrutura em Docker (PostgreSQL + MinIO) e incorporação das melhorias aprovadas: zonas por atleta, planos e cópia de semana, grupos de atletas, carga de treino, provas/objetivos, convite por link/QR, LGPD; Strava, relógio e monetização no roadmap futuro.
> - v3 — respostas às perguntas em aberto (vários treinadores por atleta, cadastro livre de treinador, km e milhas, limites de fotos etc.) e identidade visual provisória (seção 11).

---

## 1. Objetivo

Aplicação web instalável no celular (Android e iOS) **sem passar pelas lojas**, na qual:

- Qualquer pessoa se cadastra e ativa o perfil de **Atleta**, de **Treinador** ou **ambos** — o cadastro de treinador é **livre**, sem aprovação.
- O atleta **solicita** ser treinado por um ou **mais treinadores** (ex.: corrida + fortalecimento), por busca ou **link/QR code de convite**; cada treinador aceita ou recusa.
- Somente treinadores prescrevem: o atleta **não cria treinos próprios**.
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
| PWA | `manifest.webmanifest` + **service worker** próprio (cache de assets e da agenda da semana) | Instalação na tela inicial e uso offline básico |
| Notificações | **Web Push (VAPID)** via pacote `WebPush` + e-mail de fallback | No iOS funciona só com o app instalado (iOS 16.4+) |
| Jobs agendados | `BackgroundService` simples (lembretes diários, recálculo de carga) | Evita dependência extra no MVP; Hangfire/Quartz se crescer |
| Código | Um projeto web organizado por **features** (vertical slices) + projeto de testes | Simples para começar; dá para extrair camadas depois |
| Infraestrutura | **Docker Compose** em dev e produção: app + PostgreSQL + MinIO (+ Mailpit em dev, proxy HTTPS em produção) | Ambiente idêntico em todo lugar; deploy em qualquer VPS |

### Estrutura de pastas proposta

```
SobreIsso.sln
docker-compose.yml           # dev: postgres + minio + mailpit (app roda via dotnet watch)
docker-compose.prod.yml      # produção: app + postgres + minio + caddy (HTTPS)
.env.example                 # toda a configuração por ambiente (o .env real fica fora do git) — ver 3.2
design/brand/                # logo e ícones-fonte (SVG) — ver seção 11
src/
  SobreIsso.Web/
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
  SobreIsso.Tests/           # xUnit + Testcontainers (Postgres e MinIO reais)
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
      POSTGRES_DB: sobreisso
      POSTGRES_USER: sobreisso
      POSTGRES_PASSWORD: ${POSTGRES_PASSWORD:-dev_password}
    ports: ["5432:5432"]
    volumes: [pgdata:/var/lib/postgresql/data]
    healthcheck:
      test: ["CMD-SHELL", "pg_isready -U sobreisso"]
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
dotnet watch --project src/SobreIsso.Web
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
ConnectionStrings__Default=Host=localhost;Port=5432;Database=sobreisso;Username=sobreisso;Password=${POSTGRES_PASSWORD}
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

`docker-compose.prod.yml` numa VPS (ex.: Hetzner, DigitalOcean, Contabo, Oracle Cloud):

- **app**: imagem construída pelo `Dockerfile` multi-stage (`sdk:10.0` → `aspnet:10.0`), usuário não-root, migrations aplicadas no start ou em job separado.
- **postgres** e **minio** com volumes persistentes, **sem portas expostas** para a internet (só rede interna do compose).
- **caddy** como proxy reverso com **HTTPS automático** (Let's Encrypt) — obrigatório para PWA. Opcional: subdomínio separado para o MinIO se as URLs pré-assinadas forem servidas direto dele.
- **Backups**: `pg_dump` diário + `mc mirror` do bucket para um destino externo (outro bucket/provedor), retenção de 7–30 dias. Testar restauração.
- Deploy: GitHub Actions → build da imagem → push para registry → `docker compose pull && up -d` na VPS.

> ⚠️ **Atenção ao MinIO:** a edição comunitária mudou de modelo de distribuição em 2025 (menos recursos no console e imagens oficiais sem atualização regular). Recomendações: **fixar a tag da imagem**, acompanhar atualizações de segurança, e — como o código fala apenas S3 via `IFileStorage` — manter a porta aberta para trocar por **Cloudflare R2, AWS S3, Garage ou SeaweedFS** só mudando configuração.

---

## 4. Modelo de domínio

### 4.1 Usuários, perfis e vínculo

**ApplicationUser** (Identity)
`Id, Nome, Email, Telefone?, FotoPerfilKey?, DataNascimento?, UnidadeDistancia (Km | Milha, padrão Km), Tema (Sistema | Claro | Escuro), ConsentimentoDadosSaudeEm?, TermosAceitosVersao, CriadoEm`

**AthleteProfile** (1:1 opcional)
`UserId, Objetivo (texto), NivelExperiencia, Sexo?, PesoKg?, ObservacoesSaude?`

**AthleteZones** — referências para conversão de zonas (1:1 com atleta, editável pelo atleta **e** pelo treinador)
`AthleteId, PaceLimiarSegKm?, FcLimiar?, FcMax?, FcRepouso?, MetodoFc (PercentualMax | Karvonen | Limiar), Zonas (jsonb, opcional para sobrescrever limites), AtualizadoEm, AtualizadoPorId`

**CoachProfile** (1:1 opcional)
`UserId, Bio, Cref? (informativo, sem validação), Especialidades, CodigoConvite (único, regenerável), AceitandoAlunos (bool), ModeloZonasPadrao (jsonb), CorNoCalendario`
- Cadastro de treinador **livre**: qualquer usuário ativa o papel sem aprovação. Mitigação de abuso: e-mail confirmado obrigatório para receber solicitações e opção "denunciar perfil".

**CoachingRelationship** — vínculo / solicitação
`Id, AthleteId, CoachId, Status (Pending | Active | Rejected | Cancelled | Ended), Origem (Busca | Convite), Foco? (ex.: "Corrida", "Fortalecimento"), MensagemSolicitacao?, SolicitadoEm, RespondidoEm?, EncerradoEm?`
- Índice único parcial: um vínculo `Pending`/`Active` por par atleta–treinador.
- **Um atleta pode ter vários treinadores ativos ao mesmo tempo.** Um treinador não pode se vincular a si mesmo.

**AthleteGroup** / **AthleteGroupMember**
`Group: Id, CoachId, Nome, Cor, Descricao` · `Member: GroupId, AthleteId, AdicionadoEm`
- Só atletas com vínculo ativo; ao encerrar vínculo o atleta sai dos grupos.

### 4.2 Catálogo, planos e prescrição

**WorkoutTemplate** — item do catálogo
`Id, CoachId, Nome, Tipo, Descricao, Estrutura (jsonb), DistanciaEstimadaM?, DuracaoEstimadaSeg?, Tags[], Arquivado, CriadoEm, AtualizadoEm`

**TrainingPlan** — plano de N semanas (modelo reutilizável)
`Id, CoachId, Nome, Descricao, NumeroSemanas, Objetivo (ex.: "21k sub 2h"), Tags[], Arquivado`

**TrainingPlanItem**
`Id, PlanId, Semana (1..N), DiaSemana (seg..dom), Ordem, TemplateId?, Nome, Tipo, Descricao, Estrutura (jsonb)`
- Itens também são **snapshot**: editar um modelo do catálogo não altera o plano.

**ScheduledWorkout** — treino prescrito (o que aparece no calendário)
`Id, AthleteId, CoachId, Data (DateOnly), Ordem, TemplateId?, PlanAssignmentId?, AssignmentBatchId?, Nome, Tipo, Descricao, Estrutura (jsonb), Customizado (bool), NotaDoTreinador?, Status (Planned | Completed | Partial | Skipped), CriadoEm, AtualizadoEm`

**AssignmentBatch** — registro de um envio em massa (treino avulso ou cópia de semana)
`Id, CoachId, Origem (Template | CopiaSemana), TemplateId?, Destinatarios (atletas/grupos), CriadoEm`
- Permite ver para quem foi enviado e **desfazer** o envio (remove os treinos ainda `Planned`).

**PlanAssignment** — aplicação de um plano a um atleta
`Id, PlanId, AthleteId, CoachId, DataInicio, CriadoEm`

### 4.3 Execução, feedback e carga

**WorkoutExecution** (1:1 com ScheduledWorkout)
`ScheduledWorkoutId, ConcluidoEm, DistanciaRealM?, DuracaoRealSeg?, PaceMedioSegKm?, FcMedia?, Rpe (0–10), Sensacao (1–5: 😫 a 😄), TeveDor (bool), DorLocal?, DorIntensidade (0–10)?, Comentario, CargaSrpe (calculada = RPE × minutos), LinkAtividadeExterna?, FonteDados (Manual | Strava)`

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
`Id, AthleteId, Tipo (Prova | Objetivo), Nome, Data?, DistanciaM?, TempoAlvoSeg?, Local?, Prioridade (A | B | C), Resultado (TempoSeg?, Comentario?), CriadoPorId`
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
- `alvo.tipo`: `zona` | `pace` (s/km, min/max) | `fc` (bpm) | `rpe` | `livre`
- Paces armazenados em **segundos por km** (inteiro); `mm:ss/km` só na tela.
- Tipos de treino: Rodagem, Regenerativo, Longão, Intervalado, Tempo Run, Fartlek, Subida, Prova, Fortalecimento, Descanso.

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
- **sRPE** por treino = RPE × duração (min). **Carga semanal** = soma do sRPE; **volume semanal** = km realizados.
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
| Criar treinos | **Somente treinadores** com vínculo ativo — o atleta não cria treinos |
| Editar / excluir / remarcar treino prescrito | Somente o treinador que o criou |
| Editar zonas do atleta | O atleta e qualquer treinador vinculado (registra quem alterou) |
| Cadastrar provas/objetivos | O atleta e qualquer treinador vinculado |
| Registrar execução, enviar fotos | Somente o atleta dono do treino |
| Comentar no treino | Atleta dono e treinador que prescreveu |
| Avaliar (nota) | Treinador que prescreveu, após execução registrada |
| Catálogo, planos, grupos | Somente o treinador dono |
| Ver fotos | URL pré-assinada de curta duração gerada após checar permissão — **bucket sempre privado** |

Ao encerrar um vínculo, o treinador **perde todo o acesso** aos dados do atleta, inclusive aos treinos antigos que ele mesmo prescreveu; o atleta mantém o histórico completo. Se o vínculo for refeito depois, o acesso volta.

---

## 6. Telas (Razor Pages)

### Comum
- Landing page + "Instalar app" (instruções Android e iOS)
- Cadastro (Atleta / Treinador / Ambos) com aceite de termos e **consentimento para dados de saúde**; login; esqueci a senha; confirmação de e-mail
- Meu perfil (ativar o outro papel, dados de atleta, zonas, dados de treinador, **unidade km/milhas**, tema claro/escuro)
- Seletor de modo para quem tem os dois papéis ("Modo Atleta" / "Modo Treinador")
- Central de notificações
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
- HTTPS obrigatório (dev: `dotnet dev-certs https --trust`; produção: Caddy).

---

## 8. Roadmap

### Fase 0 — Fundação e Docker (≈1 semana)
- [ ] Solution, projeto Razor Pages .NET 10, projeto de testes
- [ ] `docker-compose.yml` (PostgreSQL 17, MinIO + criação do bucket, Mailpit) e `.env.example`
- [ ] Configuração via `.env` (`DotNetEnv` no `Program.cs`, `env_file` no compose de produção) e *Options* validadas no start — sem `appsettings.{Ambiente}.json`
- [ ] EF Core + Npgsql, convenção *snake_case* (`EFCore.NamingConventions`), primeira migration
- [ ] `IFileStorage` com implementação S3/MinIO (`AWSSDK.S3`, path-style) + URL pré-assinada
- [ ] Identity com cookies, roles Athlete/Coach, confirmação de e-mail via Mailpit
- [ ] Identidade visual (seção 11): tokens CSS (cores, tema claro/escuro), fontes Outfit + Inter hospedadas localmente, Bootstrap Icons
- [ ] Layout mobile-first com navegação inferior estilo app
- [ ] Manifest + service worker mínimo + ícones gerados a partir de `design/brand/` → app instalável
- [ ] Serilog, health checks (banco e MinIO), `Dockerfile` da aplicação

### Fase 1 — Perfis, vínculo, convites e grupos (≈1,5 semana)
- [ ] Cadastro com papel(éis), termos e consentimento de dados de saúde (treinador sem aprovação)
- [ ] Perfil de atleta/treinador, ativar segundo papel, preferência **km/milhas** e tema
- [ ] `UnitFormatter` (km ⇄ milhas, pace) com testes
- [ ] Busca de treinador + **link e QR code de convite**
- [ ] Solicitação → aceitar/recusar/cancelar/encerrar vínculo, **vários treinadores ativos por atleta**
- [ ] **Grupos de atletas**
- [ ] Handlers de autorização + testes de acesso indevido

### Fase 2 — Zonas, catálogo e prescrição (≈2,5 semanas)
- [ ] **Zonas do atleta** + modelo padrão do treinador + `ZoneResolver` (com testes unitários)
- [ ] CRUD do catálogo com editor de passos (htmx) e alvos por zona/pace/FC/RPE
- [ ] Estimativa automática de distância/duração
- [ ] Treino avulso no calendário do atleta
- [ ] Envio para vários atletas **e grupos** (snapshot + AssignmentBatch + desfazer)
- [ ] Customização por atleta, duplicar, remarcar, excluir

### Fase 3 — Calendário, provas e planos (≈2 semanas)
- [ ] Endpoint JSON de eventos por período (filtrado por permissão; treinos de outros treinadores resumidos)
- [ ] FullCalendar: mês/semana/lista; arrastar para remarcar; cor por treinador/tipo; aviso de conflito no mesmo dia
- [ ] Tela "Hoje" do atleta
- [ ] **Provas e objetivos** no calendário
- [ ] **Copiar semana** (mesma pessoa, outro atleta, grupo)
- [ ] **Planos de N semanas**: editor em grade e aplicação a atletas/grupos

### Fase 4 — Execução, feedback e carga (≈2 semanas)
- [ ] Registro de execução (RPE, sensação, dor, métricas, comentário)
- [ ] Upload de fotos para o MinIO: compressão no cliente, conversão HEIC, miniatura, remoção de EXIF, **máx. 5 fotos × 10 MB**
- [ ] Conversa atleta ↔ treinador e avaliação do treinador
- [ ] **Carga de treino**: sRPE, volume/carga semanal, gráficos
- [ ] **Alertas** (aumento brusco, dor, treinos não realizados) no painel do treinador

### Fase 5 — Notificações e polimento (≈1 semana)
- [ ] Notificações in-app
- [ ] Web Push (VAPID): novo treino, lembrete do treino de amanhã, treino registrado, avaliação/comentário, alertas
- [ ] E-mail para solicitações de vínculo
- [ ] Cache offline da semana, tela offline
- [ ] Acessibilidade e testes em aparelhos reais (Android Chrome, iPhone Safari)

### Fase 6 — LGPD e produção (≈1,5 semana)
- [ ] Exportar dados (JSON + ZIP de fotos) e excluir conta (inclui apagar objetos no MinIO)
- [ ] Política de privacidade e termos; registro de consentimento
- [ ] `docker-compose.prod.yml` com Caddy (HTTPS), usuário MinIO restrito, portas internas fechadas
- [ ] Backups automáticos (`pg_dump` + `mc mirror`) e teste de restauração
- [ ] CI/CD (GitHub Actions → registry → VPS), rate limiting, monitoramento (OpenTelemetry / Sentry)

**Estimativa do MVP (fases 0–6): 11–13 semanas** para uma pessoa em tempo parcial-alto.

### Fase 7 — Pós-MVP (futuro)
- [ ] **Integração com Strava**: OAuth, importar atividade e preencher distância/tempo/pace/FC (`FonteDados = Strava`); atleta só adiciona sensação e fotos
- [ ] **Exportar treino para relógio**: arquivo `.FIT` de treino estruturado; depois integrações Garmin Connect / Coros
- [ ] **Monetização**: assinatura do treinador por nº de atletas e/ou cobrança da mensalidade do aluno (Pix recorrente / Asaas / Stripe)

---

## 9. Testes

- **Unitários**: `ZoneResolver`, `UnitFormatter` (km ⇄ milhas), cálculo de pace/estimativas, sRPE e regras de alerta, regras de vínculo, snapshot/customização, cópia de semana e aplicação de plano (datas, semanas parciais).
- **Integração** (xUnit + `WebApplicationFactory` + **Testcontainers** com PostgreSQL e MinIO reais): fluxos completos e **testes de autorização** (atleta A não vê dados do atleta B; treinador sem vínculo recebe 403/404; treinador B não vê fotos/execução/conversa do treino do treinador A; treinador com vínculo encerrado perde acesso ao histórico; atleta não consegue criar treino; 6ª foto e arquivo > 10 MB são rejeitados; URL de foto não é gerada sem permissão).
- **E2E** (Playwright, opcional): convite → vínculo → prescrição por zona → execução com foto → avaliação, em viewport de celular.

---

## 10. Decisões de produto (respostas às perguntas em aberto)

| # | Pergunta | Decisão | Onde impacta |
|---|---|---|---|
| 1 | Atleta com mais de um treinador ativo? | **Sim** | §4.1, §4.7 d, §5, calendário |
| 2 | Cadastro de treinador precisa de aprovação? | **Não, é livre** (CREF opcional e informativo) | §4.1 |
| 3 | Atleta cria treinos próprios? | **Não**, só treinadores prescrevem | §1, §5 |
| 4 | Treinador vê treinos antigos após o fim do vínculo? | **Não** | §5 |
| 5 | Limites de fotos | **5 fotos por treino, 10 MB por arquivo** | §4.3, Fase 4 |
| 6 | Unidades | **Km e milhas**, preferência por usuário | §2, §4.7 e |
| 7 | Hospedagem de produção | Fora do escopo por enquanto; o plano mantém Docker Compose portátil (§3.3) | — |
| 8 | Nome e identidade | **SobreIsso**, identidade provisória na §11 | §11 |

Sem perguntas em aberto no momento.

---

## 11. Identidade visual (provisória)

Arquivos-fonte em `design/brand/`:
- `icon.svg` — ícone do app, fundo inteiro (seguro para ícone *maskable* do Android)
- `icon-rounded.svg` — ícone com cantos arredondados (favicon, telas internas)
- `logo.svg` — logo horizontal (ícone + nome)

O texto do `logo.svg` ainda depende da fonte instalada; ao adotar a Outfit, converter o texto em contornos (paths) para ficar idêntico em qualquer lugar. Na Fase 0 esses SVGs geram os PNGs do PWA (192, 512, maskable 512, `apple-touch-icon` 180) e o `favicon`.

### 11.1 Conceito

- **Nome:** SobreIsso — escrito junto, com "Sobre" em azul-noite e "Isso" em laranja.
- **Símbolo:** um **"S" desenhado como uma pista/estrada**, com a faixa central tracejada: corrida, caminho, plano a seguir.
- **Tom de voz:** português do Brasil, direto, próximo e motivador sem exagero. Ex.: *"Treino de hoje: 8 km leves. Bora?"*, *"Treino registrado! Seu treinador vai ver em breve."*
- **Slogan (provisório):** *"Seu treino, do plano à linha de chegada."*

### 11.2 Cores

| Token | Claro | Escuro | Uso |
|---|---|---|---|
| `--si-brand` | `#FF5A1F` | `#FF6A33` | Laranja Pista: ícone, destaques, gráficos, ícones ativos |
| `--si-brand-strong` | `#C2410C` | `#FF8A5C` | Botões e links com texto (contraste AA ≥ 4,5:1 sobre o fundo) |
| `--si-ink` | `#14213D` | `#E8ECF4` | Azul Noite: títulos e texto principal |
| `--si-text-muted` | `#5B6475` | `#9AA3B5` | Texto secundário |
| `--si-bg` | `#F7F7F5` | `#0E1525` | Fundo da página |
| `--si-surface` | `#FFFFFF` | `#17203A` | Cartões |
| `--si-border` | `#E3E5E8` | `#2A3552` | Bordas e divisores |
| `--si-success` | `#16A34A` | `#34D27B` | Treino concluído |
| `--si-warning` | `#D97706` | `#F5B544` | Treino parcial, alertas de carga |
| `--si-danger` | `#DC2626` | `#F26B6B` | Não realizado, dor, erros |

> O laranja `#FF5A1F` com texto branco por cima não atinge contraste AA; por isso botões usam `--si-brand-strong`.

**Zonas** (sempre acompanhadas do rótulo "Z1…Z5", nunca só a cor):

| Z1 | Z2 | Z3 | Z4 | Z5 |
|---|---|---|---|---|
| `#94A3B8` cinza-azulado | `#3B82F6` azul | `#22C55E` verde | `#F97316` laranja | `#EF4444` vermelho |

**Tipos de treino** (borda/etiqueta no calendário): Regenerativo `#94A3B8` · Rodagem `#3B82F6` · Longão `#6366F1` · Tempo Run `#F97316` · Intervalado `#EF4444` · Fartlek `#F59E0B` · Subida `#A16207` · Prova `#FF5A1F` · Fortalecimento `#14B8A6` · Descanso `#CBD5E1`.

**Status:** Planejado = contorno neutro · Concluído = ✓ verde · Parcial = ◐ âmbar · Não realizado = ✕ vermelho (ícone + cor, por acessibilidade).

Com vários treinadores, cada treinador tem uma `CorNoCalendario` própria, exibida como um ponto/avatar no cartão do treino, separada da cor do tipo.

### 11.3 Tipografia

- **Outfit** (700–800): logotipo, títulos, números de destaque (ex.: "8,0 km", "4:35/km").
- **Inter** (400–600): textos e interface; números com `font-variant-numeric: tabular-nums` para paces e tempos alinhados.
- Ambas com licença SIL OFL, **hospedadas localmente** (`wwwroot/fonts`, woff2) para funcionar offline no PWA.

### 11.4 Componentes e estilo

- Bootstrap 5 customizado via variáveis CSS (`--bs-primary` → `--si-brand-strong`, `--bs-border-radius` → `14px`).
- Cartões com cantos de 14–16 px e sombra suave; botões principais largos (fácil de tocar com o polegar), altura mínima de 44 px.
- **Navegação inferior** com 4–5 itens: Hoje · Calendário · (Registrar / Atletas) · Notificações · Perfil.
- Ícones: **Bootstrap Icons** (MIT).
- Tema claro/escuro seguindo o sistema, com opção manual no perfil; `theme-color` do manifest `#14213D`.
