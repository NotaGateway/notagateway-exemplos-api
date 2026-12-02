"""Emite uma NFS-e em homologação e consulta até o status final.

Requer Python 3.8 ou mais novo, só a biblioteca padrão.
Uso: NG_API_KEY=... NG_EMPRESA_ID=... python3 emitir_nfse.py
"""
import json
import os
import sys
import time
import urllib.error
import urllib.request

API_URL = os.environ.get("NG_API_URL", "https://api.notagateway.com.br")
API_KEY = os.environ.get("NG_API_KEY")
EMPRESA_ID = os.environ.get("NG_EMPRESA_ID")
if not API_KEY or not EMPRESA_ID:
    sys.exit("Defina NG_API_KEY e NG_EMPRESA_ID.")


def chamar(metodo, caminho, corpo=None):
    dados = json.dumps(corpo).encode("utf-8") if corpo is not None else None
    pedido = urllib.request.Request(API_URL + caminho, data=dados, method=metodo)
    # A chave da API já vem codificada: vai como está, depois de "Basic".
    pedido.add_header("Authorization", "Basic " + API_KEY)
    # Sem um User-Agent próprio, o padrão do urllib é bloqueado (erro 1010).
    pedido.add_header("User-Agent", "notagateway-exemplos-api/1.0 (python)")
    pedido.add_header("Content-Type", "application/json")
    try:
        with urllib.request.urlopen(pedido, timeout=30) as resposta:
            texto = resposta.read().decode("utf-8")
    except urllib.error.HTTPError as erro:
        sys.exit("HTTP {}: {}".format(erro.code, erro.read().decode("utf-8")))
    # strict=False: o motivo da negativa pode vir com quebras de linha cruas.
    return json.loads(texto, strict=False) if texto else {}


id_externo = "exemplo-python-" + time.strftime("%Y%m%d%H%M%S")

nota = {
    "idExterno": id_externo,
    "ambienteEmissao": "Homologacao",
    "enviarPorEmail": False,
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
            "cep": "70040912",
        },
    },
    "servico": {
        "descricao": "Serviço de exemplo emitido em homologação",
    },
    "valorTotal": 1.00,
}

# 1. Emitir. A resposta traz o nfeId; a emissão segue de forma assíncrona.
nfe_id = chamar("POST", "/v1/empresas/{}/nfes".format(EMPRESA_ID), nota)["nfeId"]
print("Nota enviada. idExterno={} nfeId={}".format(id_externo, nfe_id))

# 2. Consultar até um status final (Autorizada ou Negada).
#    Em produção, prefira o webhook; a consulta serve para testes e conferência.
for _ in range(36):
    atual = chamar("GET", "/v1/empresas/{}/nfes/{}".format(EMPRESA_ID, nfe_id))
    print("status:", atual["status"])
    if atual["status"] == "Autorizada":
        print("número:", atual["numero"])
        print("código de verificação:", atual["codigoVerificacao"])
        print("PDF:", atual["linkDownloadPDF"])
        print("XML:", atual["linkDownloadXML"])
        sys.exit(0)
    if atual["status"] == "Negada":
        print(atual["motivoStatus"])
        sys.exit(1)
    time.sleep(5)

print("A nota ainda não chegou a um status final. Consulte de novo pelo nfeId", nfe_id)
sys.exit(2)
