# CN Endurance

PWA de prescrição de treinos de endurance (MVP: corrida). .NET 10 · Razor Pages · EF Core + PostgreSQL · MinIO (S3) · Docker.

- Plano do produto: [PLANO.md](PLANO.md)
- Arquitetura e convenções para desenvolver: [docs/ARQUITETURA.md](docs/ARQUITETURA.md)

```bash
cp .env.example .env
docker compose up -d
dotnet ef database update --project src/CnEndurance.Web
dotnet watch --project src/CnEndurance.Web
dotnet test
```
