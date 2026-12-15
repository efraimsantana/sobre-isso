#!/bin/sh
# Inicializa o MinIO de produção (idempotente): bucket privado + usuário da app com política só do bucket.
# Precisa só do cliente `mc`. Exemplos (ver docs/DEPLOY.md):
#   - no terminal do serviço MinIO no Dokploy: MINIO_URL=http://localhost:9000 sh init.sh
#   - de qualquer máquina com Docker:
#       docker run --rm -v "$PWD/deploy/minio:/deploy:ro" -e MINIO_URL=https://s3.exemplo.com.br -e MINIO_ROOT_USER \
#         -e MINIO_ROOT_PASSWORD -e MINIO_BUCKET -e MINIO_APP_ACCESS_KEY -e MINIO_APP_SECRET_KEY \
#         --entrypoint sh minio/mc /deploy/init.sh
set -eu
: "${MINIO_URL:?}" "${MINIO_ROOT_USER:?}" "${MINIO_ROOT_PASSWORD:?}" "${MINIO_APP_ACCESS_KEY:?}" "${MINIO_APP_SECRET_KEY:?}"
MINIO_BUCKET="${MINIO_BUCKET:-workout-photos}"

mc alias set cn "$MINIO_URL" "$MINIO_ROOT_USER" "$MINIO_ROOT_PASSWORD" >/dev/null
mc mb --ignore-existing "cn/$MINIO_BUCKET"
mc anonymous set none "cn/$MINIO_BUCKET"

# Política mínima: listar o bucket (health check) e ler/gravar/apagar objetos dele. Nada de admin nem outros buckets.
POLICY="$(mktemp)"
cat > "$POLICY" <<JSON
{
  "Version": "2012-10-17",
  "Statement": [
    { "Effect": "Allow", "Action": ["s3:ListBucket", "s3:GetBucketLocation"], "Resource": ["arn:aws:s3:::$MINIO_BUCKET"] },
    { "Effect": "Allow", "Action": ["s3:GetObject", "s3:PutObject", "s3:DeleteObject"], "Resource": ["arn:aws:s3:::$MINIO_BUCKET/*"] }
  ]
}
JSON
mc admin policy create cn cnendurance-app "$POLICY"
rm -f "$POLICY"
mc admin user add cn "$MINIO_APP_ACCESS_KEY" "$MINIO_APP_SECRET_KEY"
mc admin policy attach cn cnendurance-app --user "$MINIO_APP_ACCESS_KEY" 2>/dev/null || true # já anexada
echo "MinIO pronto: bucket $MINIO_BUCKET privado, usuário da app com política cnendurance-app."
