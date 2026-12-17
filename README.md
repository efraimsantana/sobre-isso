# CN Endurance

PWA de prescrição de treinos de endurance (MVP: corrida). .NET 10 · Razor Pages · EF Core + PostgreSQL · MinIO (S3) · Docker.

- Plano do produto: [PLANO.md](PLANO.md)
- Arquitetura e convenções para desenvolver: [docs/ARQUITETURA.md](docs/ARQUITETURA.md)
- Produção: **https://www.cnendurance.com.br** — deploy em [docs/DEPLOY.md](docs/DEPLOY.md)

| Pasta | Conteúdo |
|---|---|
| `BackEnd/` | solução .NET (`CnEndurance.sln`): `src/CnEndurance.Web` (back e front juntos: Razor Pages + htmx) e `tests/` |
| `design/`, `docs/` | marca/ícones e documentação |
| `scripts/` | utilitários locais (ex.: expor via Tailscale) |
| `docker-compose.yml` | serviços de dev (Postgres, MinIO, Mailpit) e a app opcional (`--profile app`) |

```bash
cp .env.example .env
docker compose up -d
dotnet ef database update --project BackEnd/src/CnEndurance.Web
dotnet watch --project BackEnd/src/CnEndurance.Web
dotnet test BackEnd/CnEndurance.sln
```

## Usuários de teste (desenvolvimento)

Contas para entrar no app sem passar pelo cadastro, com e-mail confirmado e o atleta já vinculado ao treinador. Todo cadastro novo é de atleta; o papel de treinador vem de uma solicitação aprovada por um admin.

| Papel | E-mail | Senha |
|---|---|---|
| Treinador | `treinador@teste.local` | `Teste@12345` |
| Atleta | `atleta@teste.local` | `Teste@12345` |
| Admin (e atleta) | `admin@teste.local` | `Teste@12345` |
| Atleta com solicitação de treinador pendente | `candidato@teste.local` | `Teste@12345` |
| Treinadora de fortalecimento (vinculada ao atleta) | `forca@teste.local` | `Teste@12345` |

O seed de desenvolvimento (`Features/Account/DevSeeder.cs`) cria essas contas quando o app sobe no ambiente `Development`, inclusive num banco recém-criado depois de `docker compose down -v` e `dotnet ef database update`. Ele só cria o que falta: não muda a senha nem os dados de contas que já existem. Em qualquer outro ambiente (`Production`, `Testing`) ele não roda. Para desligar em dev, use `DevSeed__Enabled=false`. O `admin@teste.local` também está em `Admin:Emails` no `appsettings.Development.json`.
