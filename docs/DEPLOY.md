# CN Endurance — Deploy em produção

Arquitetura (PLANO §3.3): uma VPS com Docker Compose.

```
internet ──443/80──► caddy ──► app:8080 (ASP.NET Core, não-root)
                       │         ├──► postgres:5432   (sem porta publicada)
                       └─────────┴──► minio:9000      (sem porta publicada; fotos via FILES_DOMAIN)
```

| Arquivo | Para quê |
|---|---|
| `docker-compose.prod.yml` | app + postgres (opcional, perfil `postgres-local`) + minio + minio-init + caddy |
| `.env.prod.example` | variáveis/segredos (copie para `.env.prod`, fora do git) |
| `deploy/Caddyfile` | HTTPS automático (Let's Encrypt), headers de segurança, proxy das fotos |
| `deploy/minio/init.sh` | bucket privado + usuário da app com política **só do bucket** (idempotente) |
| `deploy/backup/backup.sh` | `pg_dump` + `mc mirror` para destino externo, com retenção |
| `deploy/backup/restore.sh` | restauração do banco (e das fotos) |
| `.github/workflows/ci.yml` | build + testes → imagem no GHCR → deploy opcional por SSH |

## 1. Preparar a VPS (uma vez)

Requisitos: Ubuntu 24.04 (ou similar), 2 vCPU / 4 GB, Docker Engine + plugin compose, DNS dos dois domínios
(`APP_DOMAIN`, `FILES_DOMAIN`) apontando para o IP da VPS.

```bash
# Firewall: só SSH e HTTP(S)
sudo ufw default deny incoming && sudo ufw allow 22/tcp && sudo ufw allow 80/tcp && sudo ufw allow 443 && sudo ufw enable
# Obs.: portas publicadas pelo Docker passam por fora do ufw — por isso só o Caddy tem `ports:` no compose.

sudo mkdir -p /opt/cnendurance && sudo chown "$USER" /opt/cnendurance
git clone <repo> /opt/cnendurance && cd /opt/cnendurance
cp .env.prod.example .env.prod && chmod 600 .env.prod
# edite .env.prod: domínios, banco, senhas (openssl rand -hex 32), SMTP, VAPID, backup
```

**Banco de dados** (`POSTGRES_*` no `.env.prod`):

- **Local (padrão)**: `COMPOSE_PROFILES=postgres-local` e `POSTGRES_HOST=postgres` sobem o Postgres 17 do compose,
  sem porta publicada, com dados no volume `pgdata`. Defina só `POSTGRES_PASSWORD` (e, se quiser, `POSTGRES_DB`/`POSTGRES_USER`
  — valem apenas na criação do volume; depois de criado, mudar exige alterar no próprio Postgres).
- **Externo/gerenciado**: preencha `POSTGRES_HOST`, `POSTGRES_PORT`, `POSTGRES_DB`, `POSTGRES_USER`, `POSTGRES_PASSWORD`,
  use `POSTGRES_SSL_MODE=Require` e deixe `COMPOSE_PROFILES=` vazio (o serviço `postgres` não sobe). O banco precisa
  ser PostgreSQL 17 (o `pg_dump` dos scripts é o 17), aceitar conexões do IP da VPS e o usuário precisa poder criar
  tabelas (migrations no start). Backup e restauração usam um container descartável da imagem `postgres` como cliente.
- Senhas: prefira `openssl rand -hex 32`; `;` quebra a connection string.

Chaves VAPID (Web Push): veja `src/CnEndurance.Web/Features/Notifications/README.md`
(`npx web-push generate-vapid-keys`). Sem elas a app funciona, só sem push.

Imagem privada no GHCR? `echo <PAT com read:packages> | docker login ghcr.io -u <usuario> --password-stdin`.

## 2. Subir

```bash
docker compose -f docker-compose.prod.yml --env-file .env.prod pull
docker compose -f docker-compose.prod.yml --env-file .env.prod up -d
docker compose -f docker-compose.prod.yml --env-file .env.prod logs -f app caddy
```

- **Migrations**: aplicadas pela própria app no start (`Database__MigrateOnStartup=true`, uma instância só).
  Alternativa como job separado: gerar no CI um script idempotente
  (`dotnet ef migrations script --idempotent -p src/CnEndurance.Web -o migrate.sql`) e aplicar antes do deploy com
  `PGPASSWORD="$POSTGRES_PASSWORD" docker compose ... run --rm --no-deps -T -e PGPASSWORD postgres psql -h "$POSTGRES_HOST" -p "$POSTGRES_PORT" -U "$POSTGRES_USER" -d "$POSTGRES_DB" < migrate.sql`
  (com as variáveis do `.env.prod` exportadas), desligando o
  `MigrateOnStartup`. **Faça backup antes de versões com migration.**
- **MinIO**: `minio-init` cria o bucket privado e o usuário `MINIO_APP_ACCESS_KEY` com a política
  `cnendurance-app` (ListBucket/GetObject/PutObject/DeleteObject apenas no bucket). A app **nunca** usa o root.
  Console web desligado (`MINIO_BROWSER=off`); administração com `mc` via `docker compose run --entrypoint sh minio-init`.
- **Fotos**: as URLs pré-assinadas usam `https://FILES_DOMAIN` (o Caddy repassa para o MinIO mantendo o Host, que
  faz parte da assinatura). O bucket continua privado: sem assinatura válida → 403.
- **Saúde**: `/health` é bloqueado no Caddy para fora; de dentro:
  `docker compose -f docker-compose.prod.yml exec caddy wget -qO- http://app:8080/health`.

## 3. Atualizar (deploy)

**Automático (GitHub Actions):** todo push em `master`/`mvp` roda build + testes e publica
`ghcr.io/<owner>/cnendurance-web:sha-<commit>` (+ `latest` no master). O deploy é **manual**:
Actions → *ci* → *Run workflow* → marque **deploy**. Ele entra por SSH, faz `git pull`, ajusta `APP_TAG` no
`.env.prod`, `docker compose pull app` e `up -d`.

Secrets do repositório (environment `production`, com aprovação obrigatória recomendada):

| Secret | Valor |
|---|---|
| `DEPLOY_SSH_HOST` | IP/host da VPS |
| `DEPLOY_SSH_USER` | usuário com acesso ao Docker |
| `DEPLOY_SSH_KEY` | chave privada (ed25519) só para deploy |
| `DEPLOY_SSH_KNOWN_HOSTS` | saída de `ssh-keyscan <host>` |
| `DEPLOY_PATH` | `/opt/cnendurance` |

**Manual:** na VPS, `APP_TAG=sha-abc1234` no `.env.prod` e
`docker compose -f docker-compose.prod.yml --env-file .env.prod pull app && ... up -d`.
Rollback = voltar o `APP_TAG` anterior (cuidado se a versão nova aplicou migration incompatível — restaure o backup).

## 4. Backups

`deploy/backup/backup.sh` (lê `.env.prod`):
1. `pg_dump -Fc` do banco para `BACKUP_DIR/db/cnendurance-<data>.dump`, retenção local de `BACKUP_RETENTION_DAYS`;
2. se `BACKUP_S3_URL` estiver definido (Backblaze B2, Cloudflare R2, Wasabi, outro MinIO…): `mc mirror` dos dumps
   (com `mc rm --older-than` para retenção) e espelho das fotos (`--remove`, então exclusões de conta também
   chegam ao backup — LGPD). Para ter histórico das fotos, ligue versionamento + regra de ciclo de vida de N dias
   no bucket de destino.

```bash
crontab -e
0 3 * * * cd /opt/cnendurance && ./deploy/backup/backup.sh >> /var/log/cnendurance-backup.log 2>&1
```

Use credenciais de backup **separadas**, com permissão só no bucket de destino.

## 5. Restauração (e teste mensal de restauração)

```bash
./deploy/backup/restore.sh /var/backups/cnendurance/db/cnendurance-20270101T030000Z.dump          # só banco
./deploy/backup/restore.sh /var/backups/cnendurance/db/cnendurance-20270101T030000Z.dump --fotos  # + fotos do destino externo
```

O script pede confirmação (`RESTAURAR`), para a app, roda `pg_restore --clean --if-exists --single-transaction`,
opcionalmente espelha as fotos de volta e sobe a app.

**Teste de restauração** (faça mensalmente, numa máquina/VM separada — nunca na produção):
1. clone o repo, copie um `.env.prod` de teste (outros domínios, ex. `restore.exemplo.com`, e mesmas credenciais de backup);
2. `docker compose -f docker-compose.prod.yml --env-file .env.prod up -d postgres minio minio-init` (banco local; com banco
   externo, aponte `POSTGRES_*` para um banco de teste vazio e omita `postgres`);
3. baixe o dump mais recente do destino externo (`mc cp remoto/<bucket>/db/<arquivo> .`) e rode `restore.sh <arquivo> --fotos`;
4. confira: `/health` OK, login com uma conta de teste, um treino com foto abre a imagem, contagem de linhas
   (`select count(*) from users; from scheduled_workouts;`) bate com a produção do dia do dump;
5. anote data e resultado; destrua o ambiente.

## 6. Segurança e operação

- **Rate limiting** (ASP.NET Core RateLimiter, `Infrastructure/ProductionExtensions.cs`): POST de login, cadastro,
  recuperação de senha, reenvio de confirmação, redefinição de senha e exclusão de conta → `RateLimiting:AuthPorMinuto`
  (padrão 10/min por IP). Upload de fotos → política `upload` (`RateLimiting:UploadPorMinuto`, padrão 30/min por
  usuário) — a página de upload aplica `[EnableRateLimiting(RateLimitPolicies.Upload)]`. Resposta 429 com `Retry-After`.
  O IP real vem do `X-Forwarded-For` do Caddy (`UseForwardedHeaders`).
- **OpenTelemetry**: defina `OTEL_EXPORTER_OTLP_ENDPOINT` (coletor OTLP gRPC/HTTP — Grafana Cloud, Honeycomb, SigNoz,
  Uptrace, um `otel/opentelemetry-collector` próprio…) e, se o provedor pedir, `OTEL_EXPORTER_OTLP_HEADERS`.
  Exporta traces (requisições, HttpClient, Npgsql) e métricas (ASP.NET Core, HttpClient, runtime .NET, Npgsql).
  Sem a variável, nada é coletado. Logs: Serilog no console (`docker compose logs`). Sentry é opcional (fora do MVP).
- **Monitoramento externo**: um uptime check (UptimeRobot, Better Stack…) em `https://APP_DOMAIN/` e alerta de
  expiração de certificado; espaço em disco da VPS e do volume `miniodata`.
- **Data Protection**: as chaves ficam no Postgres (cookies sobrevivem a deploy/restart).
- **MinIO**: imagem com tag fixa (`pgsty/minio`); acompanhe atualizações de segurança. Como a app só fala S3, dá
  para trocar por R2/S3/Garage alterando `Storage__*` e removendo os serviços `minio`/`minio-init`.
- **LGPD**: exportação e exclusão de conta em `/privacidade`; a exclusão apaga objetos no MinIO e o próximo
  `backup.sh` propaga para o espelho das fotos. Dumps antigos do banco expiram em `BACKUP_RETENTION_DAYS`.
