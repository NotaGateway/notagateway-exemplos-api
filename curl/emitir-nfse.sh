#!/usr/bin/env bash
# Emite uma NFS-e em homologação e consulta até o status final.
# Requer: curl e jq. Variáveis: NG_API_KEY, NG_EMPRESA_ID e, opcionalmente, NG_API_URL.
set -euo pipefail

API_URL="${NG_API_URL:-https://api.notagateway.com.br}"
: "${NG_API_KEY:?defina NG_API_KEY}"
: "${NG_EMPRESA_ID:?defina NG_EMPRESA_ID}"

# A chave da API já vem codificada: vai como está, depois de "Basic".
AUTH="Authorization: Basic ${NG_API_KEY}"
ID_EXTERNO="exemplo-curl-$(date +%Y%m%d%H%M%S)"

# 1. Emitir. A resposta traz o nfeId; a emissão segue de forma assíncrona.
RESPOSTA=$(curl -sS --fail-with-body -X POST \
  "${API_URL}/v1/empresas/${NG_EMPRESA_ID}/nfes" \
  -H "${AUTH}" \
  -H "Content-Type: application/json" \
  -d @- <<JSON
{
  "idExterno": "${ID_EXTERNO}",
  "ambienteEmissao": "Homologacao",
  "enviarPorEmail": false,
  "cliente": {
    "tipoPessoa": "J",
    "nome": "Cliente de Exemplo Ltda",
    "cpfCnpj": "00000000000191",
    "endereco": {
      "pais": "Brasil",
      "uf": "DF",
      "cidade": "Brasília",
      "logradouro": "SAUN Quadra 5 Lote B",
      "numero": "S/N",
      "bairro": "Asa Norte",
      "cep": "70040912"
    }
  },
  "servico": {
    "descricao": "Serviço de exemplo emitido em homologação"
  },
  "valorTotal": 1.00
}
JSON
)
NFE_ID=$(echo "${RESPOSTA}" | jq -r '.nfeId')
echo "Nota enviada. idExterno=${ID_EXTERNO} nfeId=${NFE_ID}"

# 2. Consultar até um status final (Autorizada ou Negada).
#    Em produção, prefira o webhook; a consulta serve para testes e conferência.
for _ in $(seq 1 36); do
  # tr: o motivo da negativa pode vir com quebras de linha cruas dentro do texto.
  NOTA=$(curl -sS --fail-with-body -H "${AUTH}" \
    "${API_URL}/v1/empresas/${NG_EMPRESA_ID}/nfes/${NFE_ID}" | tr '\r\n' '  ')
  STATUS=$(echo "${NOTA}" | jq -r '.status')
  echo "status: ${STATUS}"
  case "${STATUS}" in
    Autorizada)
      echo "${NOTA}" | jq '{numero, codigoVerificacao, linkDownloadPDF, linkDownloadXML}'
      exit 0 ;;
    Negada)
      echo "${NOTA}" | jq -r '.motivoStatus'
      exit 1 ;;
  esac
  sleep 5
done

echo "A nota ainda não chegou a um status final. Consulte de novo mais tarde pelo nfeId ${NFE_ID}."
exit 2
