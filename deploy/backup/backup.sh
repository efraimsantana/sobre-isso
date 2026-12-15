#!/usr/bin/env bash
# Backup diário do CN Endurance: pg_dump + espelho do bucket de fotos para um destino S3 externo, com retenção.
# Rode na VPS (cron), a partir da raiz do repositório:
#   0 3 * * * cd /opt/cnendurance && ./deploy/backup/backup.sh >> /var/log/cnendurance-backup.log 2>&1
# Variáveis (em .env.prod): BACKUP_DIR, BACKUP_RETENTION_DAYS, BACKUP_S3_URL, BACKUP_S3_ACCESS_KEY,
# BACKUP_S3_SECRET_KEY, BACKUP_S3_BUCKET. Sem BACKUP_S3_URL o backup fica só local (não recomendado).
set -euo pipefail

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

BACKUP_DIR="${BACKUP_DIR:-/var/backups/cnendurance}"
RETENTION="${BACKUP_RETENTION_DAYS:-14}"
BUCKET="${MINIO_BUCKET:-workout-photos}"
STAMP="$(date -u +%Y%m%dT%H%M%SZ)"
mkdir -p "$BACKUP_DIR/db"

echo "[$(date -u +%FT%TZ)] backup $STAMP"

# 1) Banco: formato custom (compactado; restaura com pg_restore).
DUMP="$BACKUP_DIR/db/cnendurance-$STAMP.dump"
"${PG[@]}" pg_dump -Fc --no-owner > "$DUMP.partial"
mv "$DUMP.partial" "$DUMP"
echo "  banco: $DUMP ($(du -h "$DUMP" | cut -f1))"

# Retenção local.
find "$BACKUP_DIR/db" -name 'cnendurance-*.dump' -mtime +"$RETENTION" -print -delete

# 2) Destino externo (outro provedor S3: Backblaze B2, R2, Wasabi, outro MinIO…).
if [[ -n "${BACKUP_S3_URL:-}" ]]; then
  "${COMPOSE[@]}" run --rm --no-deps -T \
    -v "$BACKUP_DIR:/backup:ro" \
    -e BACKUP_S3_URL -e BACKUP_S3_ACCESS_KEY -e BACKUP_S3_SECRET_KEY -e BACKUP_S3_BUCKET \
    -e RETENTION="$RETENTION" -e BUCKET="$BUCKET" \
    --entrypoint /bin/sh minio-init -c '
      set -eu
      mc alias set local http://minio:9000 "$MINIO_ROOT_USER" "$MINIO_ROOT_PASSWORD" >/dev/null
      mc alias set remoto "$BACKUP_S3_URL" "$BACKUP_S3_ACCESS_KEY" "$BACKUP_S3_SECRET_KEY" >/dev/null
      # Dumps do banco (com retenção no destino).
      mc mirror --overwrite /backup/db "remoto/$BACKUP_S3_BUCKET/db"
      mc rm --recursive --force --older-than "${RETENTION}d" "remoto/$BACKUP_S3_BUCKET/db" || true
      # Fotos: espelho fiel (--remove propaga exclusões de conta — LGPD). Para histórico de versões,
      # ligue versionamento/lifecycle de RETENTION dias no bucket de destino.
      mc mirror --overwrite --remove "local/$BUCKET" "remoto/$BACKUP_S3_BUCKET/fotos"
    '
  echo "  destino externo: ok"
else
  echo "  AVISO: BACKUP_S3_URL vazio — backup só local, fotos NÃO copiadas."
fi

echo "[$(date -u +%FT%TZ)] fim"
