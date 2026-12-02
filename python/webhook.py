"""Recebe o webhook da Nota Gateway e confere a nota pela API antes de usar.

Requer Python 3.8 ou mais novo, só a biblioteca padrão.
Uso: NG_API_KEY=... NG_EMPRESA_ID=... python3 webhook.py
Cadastre no painel a URL pública que aponta para http://localhost:3000/webhook/notagateway
"""
import json
import os
import sys
import urllib.request
from http.server import BaseHTTPRequestHandler, HTTPServer

API_URL = os.environ.get("NG_API_URL", "https://api.notagateway.com.br")
API_KEY = os.environ.get("NG_API_KEY")
EMPRESA_ID = os.environ.get("NG_EMPRESA_ID")
PORTA = int(os.environ.get("PORT", "3000"))
if not API_KEY or not EMPRESA_ID:
    sys.exit("Defina NG_API_KEY e NG_EMPRESA_ID.")

# O mesmo aviso pode chegar mais de uma vez. Guarde o que já foi tratado
# (aqui em memória; na sua aplicação, no banco de dados).
ja_tratados = set()


def consultar_nota(nfe_id):
    pedido = urllib.request.Request(
        "{}/v1/empresas/{}/nfes/{}".format(API_URL, EMPRESA_ID, nfe_id)
    )
    pedido.add_header("Authorization", "Basic " + API_KEY)
    # Sem um User-Agent próprio, o padrão do urllib é bloqueado (erro 1010).
    pedido.add_header("User-Agent", "notagateway-exemplos-api/1.0 (python)")
    with urllib.request.urlopen(pedido, timeout=30) as resposta:
        return json.loads(resposta.read().decode("utf-8"), strict=False)


class Webhook(BaseHTTPRequestHandler):
    def responder(self, codigo):
        self.send_response(codigo)
        self.end_headers()

    def do_POST(self):
        if self.path != "/webhook/notagateway":
            return self.responder(404)
        tamanho = int(self.headers.get("Content-Length", 0))
        try:
            aviso = json.loads(self.rfile.read(tamanho).decode("utf-8"), strict=False)
        except ValueError:
            return self.responder(400)

        # O aviso não vem assinado. Confira a empresa e depois a própria nota na API.
        if aviso.get("empresaId") != EMPRESA_ID:
            return self.responder(403)

        chave = "{}:{}".format(aviso.get("nfeId"), aviso.get("nfeStatus"))
        if chave in ja_tratados:
            print("Aviso repetido, ignorado:", chave, flush=True)
            return self.responder(200)

        try:
            nota = consultar_nota(aviso["nfeId"])
        except Exception as erro:  # responder erro faz a Nota Gateway tentar de novo
            print(erro, file=sys.stderr, flush=True)
            return self.responder(500)

        if nota["status"] != aviso.get("nfeStatus"):
            print("Status diferente na API ({}); aviso ignorado.".format(nota["status"]), flush=True)
            return self.responder(200)

        ja_tratados.add(chave)
        print("Nota {} {}. Número: {}".format(
            aviso.get("nfeIdExterno"), nota["status"], nota.get("numero") or "-"), flush=True)
        if nota["status"] == "Negada":
            print("Motivo:", nota.get("motivoStatus"), flush=True)
        # Aqui entra a sua regra: atualizar o pedido, guardar o PDF e o XML etc.
        return self.responder(200)

    def log_message(self, *args):
        pass  # silencia o log padrão de cada requisição


print("Aguardando webhooks em http://localhost:{}/webhook/notagateway".format(PORTA), flush=True)
HTTPServer(("", PORTA), Webhook).serve_forever()
