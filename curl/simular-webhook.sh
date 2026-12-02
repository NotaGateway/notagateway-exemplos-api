#!/usr/bin/env bash
# Envia ao seu receptor local um aviso no mesmo formato que a Nota Gateway envia.
# Útil para testar o receptor sem esperar uma nota nova.
# Uso: ./simular-webhook.sh <nfeId> [status] [url]
#   nfeId:  o id de uma nota que você já emitiu (o receptor confere na API)
#   status: Autorizada (padrão), Negada, Cancelada ou CancelamentoNegado
#   url:    padrão http://localhost:3000/webhook/notagateway
set -euo pipefail

: "${NG_EMPRESA_ID:?defina NG_EMPRESA_ID}"
NFE_ID="${1:?informe o nfeId de uma nota já emitida}"
STATUS="${2:-Autorizada}"
URL="${3:-http://localhost:3000/webhook/notagateway}"

curl -sS -o /dev/null -w "HTTP %{http_code}\n" -X POST "${URL}" \
  -H "Content-Type: application/json; charset=utf-8" \
  -d @- <<JSON
{
  "tipo": "NFS-e",
  "empresaId": "${NG_EMPRESA_ID}",
  "nfeId": "${NFE_ID}",
  "nfeIdExterno": "simulado",
  "nfeStatus": "${STATUS}",
  "nfeMotivoStatus": null
}
JSON
