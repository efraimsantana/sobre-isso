#!/usr/bin/env bash
# Restauração do CN Endurance (banco + fotos). ATENÇÃO: sobrescreve os dados atuais.
#   ./deploy/backup/restore.sh /var/backups/cnendurance/db/cnendurance-20270101T030000Z.dump [--fotos]
# --fotos: copia as fotos do destino externo (BACKUP_S3_*) de volta para o MinIO local.
# Teste a restauração periodicamente num ambiente separado (ver docs/DEPLOY.md).
set -euo pipefail

DUMP="${1:?uso: restore.sh <arquivo.dump> [--fotos]}"
FOTOS="${2:-}"
cd "$(dirname "$0")/../.."
ENV_FILE="${ENV_FILE:-.env.prod}"
set -a; . "./$ENV_FILE"; set +a
COMPOSE=(docker compose -f docker-compose.prod.yml --env-file "$ENV_FILE")

# Cliente Postgres: um container descartável da imagem postgres na rede do compose, conectando em POSTGRES_HOST
# (o "postgres" local ou um banco externo). Credenciais pelo ambiente (PG*), não pela linha de comando.
export PGHOST="${POSTGRES_HOST:-postgres}" PGPORT="${POSTGRES_PORT:-5432}" PGDATABASE="${POSTGRES_DB:-cnendurance}" \
  PGUSER="${POSTGRES_USER:-cnendurance}" PGPASSWORD="${POSTGRES_PASSWORD:?defina POSTGRES_PASSWORD}" \
  PGSSLMODE="$(tr '[:upper:]' '[:lower:]' <<< "${POSTGRES_SSL_MODE:-Prefer}")"
PG=("${COMPOSE[@]}" run --rm --no-deps -T -e PGHOST -e PGPORT -e PGDATABASE -e PGUSER -e PGPASSWORD -e PGSSLMODE \
  --entrypoint "" postgres)

BUCKET="${MINIO_BUCKET:-workout-photos}"

[[ -f "$DUMP" ]] || { echo "arquivo não encontrado: $DUMP"; exit 1; }
read -r -p "Isto vai SOBRESCREVER o banco de produção com $DUMP. Digite RESTAURAR para continuar: " ok
[[ "$ok" == "RESTAURAR" ]] || { echo "cancelado"; exit 1; }

echo "Parando a app…"
"${COMPOSE[@]}" stop app

echo "Restaurando banco…"
"${PG[@]}" pg_restore -d "$PGDATABASE" --clean --if-exists --no-owner --single-transaction < "$DUMP"

if [[ "$FOTOS" == "--fotos" ]]; then
  echo "Restaurando fotos do destino externo…"
  "${COMPOSE[@]}" run --rm --no-deps -T \
    -e BACKUP_S3_URL -e BACKUP_S3_ACCESS_KEY -e BACKUP_S3_SECRET_KEY -e BACKUP_S3_BUCKET -e BUCKET="$BUCKET" \
    --entrypoint /bin/sh minio-init -c '
      set -eu
      mc alias set local http://minio:9000 "$MINIO_ROOT_USER" "$MINIO_ROOT_PASSWORD" >/dev/null
      mc alias set remoto "$BACKUP_S3_URL" "$BACKUP_S3_ACCESS_KEY" "$BACKUP_S3_SECRET_KEY" >/dev/null
      mc mirror --overwrite "remoto/$BACKUP_S3_BUCKET/fotos" "local/$BUCKET"
    '
fi

echo "Subindo a app…"
"${COMPOSE[@]}" up -d app
echo "Restauração concluída. Confira /health (de dentro: docker compose exec caddy wget -qO- http://app:8080/health)."
