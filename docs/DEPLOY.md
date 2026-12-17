# CN Endurance — Deploy em produção (Dokploy)

**Domínio de produção: `https://www.cnendurance.com.br`** (fotos em `https://arquivos.cnendurance.com.br`).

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
| `BackEnd/src/CnEndurance.Web/Dockerfile` | imagem da app (contexto `BackEnd/`, publicada no GHCR pelo CI) |
| `.github/workflows/ci.yml` | build + testes → imagem no GHCR |

## 1. Serviços no Dokploy (uma vez)

Crie um projeto (ex.: `cnendurance`) e, dentro dele:

1. **Postgres** (Create Service → Database → PostgreSQL, imagem `postgres:17`): banco `cnendurance`, usuário
   `cnendurance`, senha forte (`openssl rand -hex 32` — `;` quebra a connection string). Sem porta externa.
   Anote o **App Name** (é o host interno). Banco gerenciado fora do Dokploy também serve: PostgreSQL 17,
   `SSL Mode=Require`, liberado para o IP do servidor, usuário com permissão de criar tabelas.
2. **MinIO** (Template MinIO, ou Application com imagem de tag fixa, ex. `pgsty/minio`, e volume em `/data`):
   defina `MINIO_ROOT_USER`/`MINIO_ROOT_PASSWORD`. Domínio público para a API S3 (porta 9000), ex.
   `arquivos.cnendurance.com.br` → é o `Storage__PublicUrl`. Console web: deixe sem domínio ou desligue
   (`MINIO_BROWSER=off`). Depois, no terminal do serviço MinIO, crie o bucket privado e um usuário só para a app
   (a app **nunca** usa o root):
   ```sh
   mc alias set cn http://localhost:9000 "$MINIO_ROOT_USER" "$MINIO_ROOT_PASSWORD"
   mc mb --ignore-existing cn/workout-photos && mc anonymous set none cn/workout-photos
   mc admin user add cn cnendurance-app <segredo-da-app>
   mc admin policy attach cn readwrite --user cnendurance-app   # ou uma política restrita ao bucket
   ```
3. **App** (Create Service → Application → Provider **Docker**): imagem `ghcr.io/<owner>/cnendurance-web:latest`
   (imagem privada: cadastre o GHCR em Settings → Registry com um PAT `read:packages`).
   - **Environment**: copie `.env.prod.example` e preencha (hosts = App Names do Postgres e do MinIO).
   - **Domains**: `www.cnendurance.com.br`, porta do container **8080**, HTTPS com Let's Encrypt. Adicione também
     `cnendurance.com.br` (apex) com redirecionamento para `https://www.cnendurance.com.br` (Dokploy → Domains →
     Redirect, ou middleware `redirectregex` do Traefik). Os dois vão em `AllowedHosts`.
   - **Uma réplica só** (as migrations rodam no start, `Database__MigrateOnStartup=true`).

DNS (registro.br ou o provedor do domínio) apontando para o servidor do Dokploy antes de emitir os certificados:
`www`, `arquivos` e o apex `cnendurance.com.br` (registros A/AAAA para o IP do servidor).

Chaves VAPID (Web Push): `BackEnd/src/CnEndurance.Web/Features/Notifications/README.md` (`npx web-push generate-vapid-keys`).
Sem elas a app funciona, só sem push.

Notas:
- **Migrations**: aplicadas pela própria app ao subir. Alternativa: gerar no CI um script idempotente
  (`dotnet ef migrations script --idempotent -p BackEnd/src/CnEndurance.Web -o migrate.sql`), aplicar com `psql` no
  terminal do serviço Postgres e desligar o `MigrateOnStartup`.
- **Fotos**: as URLs pré-assinadas usam `Storage__PublicUrl`; o Traefik repassa o Host sem alterar (ele faz parte da
  assinatura). O bucket continua privado: sem assinatura válida → 403.
- **Saúde**: `GET /health` responde só `Healthy` (200) ou `Unhealthy` (503), sem detalhes; internamente verifica
  Postgres e storage. Configure o health check da app no Dokploy
  com ele, se quiser.

## 2. Atualizar (deploy)

O CI (`.github/workflows/ci.yml`) não roda mais sozinho: dispare-o manualmente em *Actions → ci → Run workflow*
(na branch desejada). Ele roda build + testes e publica `ghcr.io/<owner>/cnendurance-web:sha-<commit>` (+ `latest`
quando disparado no master).

**Versão:** a versão do sistema fica em `<Version>` do `CnEndurance.Web.csproj` e aparece no rodapé do perfil e na
tela de login. Para lançar, siga `CHANGELOG.md`; a tag `vX.Y.Z` publica também a imagem `:X.Y.Z`.

**Deploy:** no painel do Dokploy, app → *Deploy* (baixa a imagem `latest` de novo e reinicia). Rollback: troque a tag
da imagem para um `sha-<commit>` anterior e faça deploy (cuidado se a versão nova aplicou migration incompatível).

## 3. Segurança e operação

- **Rate limiting** (ASP.NET Core RateLimiter, `Infrastructure/ProductionExtensions.cs`): POST de login, cadastro,
  recuperação de senha, reenvio de confirmação, redefinição de senha e exclusão de conta → `RateLimiting:AuthPorMinuto`
  (padrão 10/min por IP). Upload de fotos → política `upload` (`RateLimiting:UploadPorMinuto`, padrão 30/min por
  usuário). Resposta 429 com `Retry-After`. O IP real vem do `X-Forwarded-For` do Traefik (`UseForwardedHeaders`).
- **OpenTelemetry**: defina `OTEL_EXPORTER_OTLP_ENDPOINT` (coletor OTLP — Grafana Cloud, Honeycomb, SigNoz, Uptrace…)
  e, se o provedor pedir, `OTEL_EXPORTER_OTLP_HEADERS`. Exporta traces (requisições, HttpClient, Npgsql) e métricas
  (ASP.NET Core, HttpClient, runtime .NET, Npgsql). Sem a variável, nada é coletado. Logs: Serilog no console (aba
  *Logs* do Dokploy).
- **Monitoramento externo**: uptime check (UptimeRobot, Better Stack…) em `https://www.cnendurance.com.br/` e alerta de
  expiração de certificado; espaço em disco do servidor e do volume do MinIO.
- **Data Protection**: as chaves ficam no Postgres (cookies sobrevivem a deploy/restart).
- **MinIO**: imagem com tag fixa; acompanhe atualizações de segurança. Como a app só fala S3, dá para trocar por
  R2/S3/Garage alterando `Storage__*`.
- **LGPD**: exportação e exclusão de conta em `/privacidade`; a exclusão apaga os objetos no MinIO.
