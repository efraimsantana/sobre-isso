# CN Endurance — Deploy em produção (Dokploy)

Cada peça é um serviço separado no Dokploy, no mesmo projeto, na rede interna `dokploy-network`. O Traefik do
Dokploy termina o HTTPS (Let's Encrypt) e roteia os domínios.

```
internet ──443──► Traefik ──► app (imagem GHCR, porta 8080, não-root)
                     │          ├──► postgres:5432  (serviço Database do Dokploy, sem porta externa)
                     └──────────┴──► minio:9000     (fotos via FILES_DOMAIN, URLs pré-assinadas)
```

| Arquivo | Para quê |
|---|---|
| `.env.prod.example` | variáveis da app (cole em Dokploy → app → Environment) |
| `src/CnEndurance.Web/Dockerfile` | imagem da app (publicada no GHCR pelo CI) |
| `deploy/minio/init.sh` | bucket privado + usuário da app com política **só do bucket** (idempotente, só precisa de `mc`) |
| `deploy/backup/espelhar-fotos.sh` | espelho do bucket de fotos para um destino S3 externo |
| `.github/workflows/ci.yml` | build + testes → imagem no GHCR → deploy opcional pela API do Dokploy |

## 1. Serviços no Dokploy (uma vez)

Crie um projeto (ex.: `cnendurance`) e, dentro dele:

1. **Postgres** (Create Service → Database → PostgreSQL, imagem `postgres:17`): banco `cnendurance`, usuário
   `cnendurance`, senha forte (`openssl rand -hex 32` — `;` quebra a connection string). Sem porta externa.
   Anote o **App Name** (é o host interno). Banco gerenciado fora do Dokploy também serve: PostgreSQL 17,
   `SSL Mode=Require`, liberado para o IP do servidor, usuário com permissão de criar tabelas.
2. **MinIO** (Template MinIO, ou Application com imagem de tag fixa, ex. `pgsty/minio`, e volume em `/data`):
   defina `MINIO_ROOT_USER`/`MINIO_ROOT_PASSWORD`. Domínio público para a API S3 (porta 9000), ex.
   `arquivos.exemplo.com.br` → é o `Storage__PublicUrl`. Console web: deixe sem domínio ou desligue
   (`MINIO_BROWSER=off`). Depois rode `deploy/minio/init.sh` (veja o cabeçalho do script) para criar o bucket e o
   usuário da app — a app **nunca** usa o root.
3. **App** (Create Service → Application → Provider **Docker**): imagem `ghcr.io/<owner>/cnendurance-web:latest`
   (imagem privada: cadastre o GHCR em Settings → Registry com um PAT `read:packages`).
   - **Environment**: copie `.env.prod.example` e preencha (hosts = App Names do Postgres e do MinIO).
   - **Domains**: `app.exemplo.com.br`, porta do container **8080**, HTTPS com Let's Encrypt. O mesmo domínio vai em
     `AllowedHosts`.
   - **Uma réplica só** (as migrations rodam no start, `Database__MigrateOnStartup=true`).

DNS dos dois domínios apontando para o servidor do Dokploy antes de emitir os certificados.

Chaves VAPID (Web Push): `src/CnEndurance.Web/Features/Notifications/README.md` (`npx web-push generate-vapid-keys`).
Sem elas a app funciona, só sem push.

Notas:
- **Migrations**: aplicadas pela própria app ao subir. Alternativa: gerar no CI um script idempotente
  (`dotnet ef migrations script --idempotent -p src/CnEndurance.Web -o migrate.sql`), aplicar com `psql` no
  terminal do serviço Postgres e desligar o `MigrateOnStartup`. **Faça backup antes de versões com migration.**
- **Fotos**: as URLs pré-assinadas usam `Storage__PublicUrl`; o Traefik repassa o Host sem alterar (ele faz parte da
  assinatura). O bucket continua privado: sem assinatura válida → 403.
- **Saúde**: `GET /health` (JSON com o estado do Postgres e do storage). Configure o health check da app no Dokploy
  com ele, se quiser.

## 2. Atualizar (deploy)

Todo push em `master`/`mvp` roda build + testes e publica `ghcr.io/<owner>/cnendurance-web:sha-<commit>`
(+ `latest` no master).

**Pelo GitHub:** Actions → *ci* → *Run workflow* no `master` → marque **deploy**. O job chama
`POST /api/application.deploy` do Dokploy, que baixa a imagem `latest` de novo e reinicia a app.

Secrets do repositório (environment `production`, com aprovação obrigatória recomendada):

| Secret | Valor |
|---|---|
| `DOKPLOY_URL` | URL do painel do Dokploy, ex. `https://dokploy.exemplo.com.br` |
| `DOKPLOY_API_KEY` | Dokploy → Settings → Profile → API/CLI Keys → *Generate New Key* |
| `DOKPLOY_APPLICATION_ID` | id da app (`GET /api/project.all` com o header `x-api-key`) |

**Pelo painel:** app → *Deploy*. Rollback: troque a tag da imagem para um `sha-<commit>` anterior e faça deploy
(cuidado se a versão nova aplicou migration incompatível — restaure o backup).

## 3. Backups

- **Banco**: serviço Postgres → *Backups* → destino S3 (Settings → Destinations: Backblaze B2, Cloudflare R2,
  Wasabi…), agendamento diário e retenção de 7–30 cópias. Use credenciais **separadas**, com permissão só no bucket
  de destino.
- **Fotos**: `deploy/backup/espelhar-fotos.sh` por cron (Dokploy → Schedules ou crontab do host — veja o cabeçalho
  do script). `--remove` propaga exclusões de conta (LGPD); para histórico, ligue versionamento + ciclo de vida de
  N dias no bucket de destino.

## 4. Restauração (e teste mensal de restauração)

- **Banco**: restaure pelo próprio Dokploy (serviço Postgres → Backups), ou baixe o dump do destino e rode
  `pg_restore -d cnendurance --clean --if-exists --no-owner --single-transaction <arquivo>` no terminal do
  serviço Postgres. Pare a app antes.
- **Fotos**: `mc mirror --overwrite remoto/<bucket>/fotos cn/workout-photos` (o inverso do script de espelho).

**Teste de restauração** (mensal, num projeto separado do Dokploy — nunca na produção):
1. crie Postgres + MinIO + app de teste com outros domínios (ex. `restore.exemplo.com`);
2. restaure o dump mais recente e espelhe as fotos de volta;
3. confira: `/health` OK, login com uma conta de teste, um treino com foto abre a imagem, contagem de linhas
   (`select count(*) from users; from scheduled_workouts;`) bate com a produção do dia do dump;
4. anote data e resultado; apague o projeto de teste.

## 5. Segurança e operação

- **Rate limiting** (ASP.NET Core RateLimiter, `Infrastructure/ProductionExtensions.cs`): POST de login, cadastro,
  recuperação de senha, reenvio de confirmação, redefinição de senha e exclusão de conta → `RateLimiting:AuthPorMinuto`
  (padrão 10/min por IP). Upload de fotos → política `upload` (`RateLimiting:UploadPorMinuto`, padrão 30/min por
  usuário). Resposta 429 com `Retry-After`. O IP real vem do `X-Forwarded-For` do Traefik (`UseForwardedHeaders`).
- **OpenTelemetry**: defina `OTEL_EXPORTER_OTLP_ENDPOINT` (coletor OTLP — Grafana Cloud, Honeycomb, SigNoz, Uptrace…)
  e, se o provedor pedir, `OTEL_EXPORTER_OTLP_HEADERS`. Exporta traces (requisições, HttpClient, Npgsql) e métricas
  (ASP.NET Core, HttpClient, runtime .NET, Npgsql). Sem a variável, nada é coletado. Logs: Serilog no console (aba
  *Logs* do Dokploy).
- **Monitoramento externo**: uptime check (UptimeRobot, Better Stack…) em `https://APP_DOMAIN/` e alerta de
  expiração de certificado; espaço em disco do servidor e do volume do MinIO.
- **Data Protection**: as chaves ficam no Postgres (cookies sobrevivem a deploy/restart).
- **MinIO**: imagem com tag fixa; acompanhe atualizações de segurança. Como a app só fala S3, dá para trocar por
  R2/S3/Garage alterando `Storage__*`.
- **LGPD**: exportação e exclusão de conta em `/privacidade`; a exclusão apaga objetos no MinIO e o próximo
  espelho propaga para o backup das fotos. Dumps antigos do banco expiram pela retenção do backup do Dokploy.
