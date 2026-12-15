#!/bin/sh
# Inicializa o MinIO de produção (idempotente): bucket privado + usuário da app com política só do bucket.
# Roda no container pgsty/mc (sem sed/jq: a política é gerada aqui mesmo).
set -eu
: "${MINIO_ROOT_USER:?}" "${MINIO_ROOT_PASSWORD:?}" "${MINIO_BUCKET:?}" "${MINIO_APP_ACCESS_KEY:?}" "${MINIO_APP_SECRET_KEY:?}"

mc alias set local http://minio:9000 "$MINIO_ROOT_USER" "$MINIO_ROOT_PASSWORD" >/dev/null
mc mb --ignore-existing "local/$MINIO_BUCKET"
mc anonymous set none "local/$MINIO_BUCKET"

# Política mínima: listar o bucket (health check) e ler/gravar/apagar objetos dele. Nada de admin nem outros buckets.
cat > /tmp/cnendurance-app.json <<JSON
{
  "Version": "2012-10-17",
  "Statement": [
    { "Effect": "Allow", "Action": ["s3:ListBucket", "s3:GetBucketLocation"], "Resource": ["arn:aws:s3:::$MINIO_BUCKET"] },
    { "Effect": "Allow", "Action": ["s3:GetObject", "s3:PutObject", "s3:DeleteObject"], "Resource": ["arn:aws:s3:::$MINIO_BUCKET/*"] }
  ]
}
JSON
mc admin policy create local cnendurance-app /tmp/cnendurance-app.json
mc admin user add local "$MINIO_APP_ACCESS_KEY" "$MINIO_APP_SECRET_KEY"
mc admin policy attach local cnendurance-app --user "$MINIO_APP_ACCESS_KEY" 2>/dev/null || true # já anexada
echo "MinIO pronto: bucket $MINIO_BUCKET privado, usuário da app com política cnendurance-app."
