#!/bin/sh
# Backup das fotos: espelha o bucket do MinIO de produção para um destino S3 externo (Backblaze B2, R2, Wasabi…).
# O banco é copiado pelos backups nativos do Dokploy (serviço Postgres → Backups); este script cobre só as fotos.
# Precisa só do cliente `mc`; rode por cron (Dokploy → Schedules, ou crontab do host), ex. diário às 03:30:
#   docker run --rm -v "$PWD/deploy/backup:/b:ro" -e MINIO_URL -e MINIO_ROOT_USER -e MINIO_ROOT_PASSWORD -e MINIO_BUCKET \
#     -e BACKUP_S3_URL -e BACKUP_S3_ACCESS_KEY -e BACKUP_S3_SECRET_KEY -e BACKUP_S3_BUCKET --entrypoint sh minio/mc /b/espelhar-fotos.sh
# --remove propaga exclusões de conta (LGPD). Para histórico, ligue versionamento + ciclo de vida no bucket de destino.
# Restaurar: troque origem e destino (mc mirror --overwrite "remoto/$BACKUP_S3_BUCKET/fotos" "cn/$MINIO_BUCKET").
set -eu
: "${MINIO_URL:?}" "${MINIO_ROOT_USER:?}" "${MINIO_ROOT_PASSWORD:?}"
: "${BACKUP_S3_URL:?}" "${BACKUP_S3_ACCESS_KEY:?}" "${BACKUP_S3_SECRET_KEY:?}" "${BACKUP_S3_BUCKET:?}"
MINIO_BUCKET="${MINIO_BUCKET:-workout-photos}"

mc alias set cn "$MINIO_URL" "$MINIO_ROOT_USER" "$MINIO_ROOT_PASSWORD" >/dev/null
mc alias set remoto "$BACKUP_S3_URL" "$BACKUP_S3_ACCESS_KEY" "$BACKUP_S3_SECRET_KEY" >/dev/null
mc mirror --overwrite --remove "cn/$MINIO_BUCKET" "remoto/$BACKUP_S3_BUCKET/fotos"
echo "[$(date -u +%FT%TZ)] fotos espelhadas em remoto/$BACKUP_S3_BUCKET/fotos"
