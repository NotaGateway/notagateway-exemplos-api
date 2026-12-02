# Nota Gateway API examples

Short examples that authenticate, issue an NFS-e (Brazilian service invoice) and receive the webhook from the Nota Gateway API, in curl, Node.js, Python, PHP and .NET. None of them use external libraries. Nota Gateway was formerly eNotas Gateway.

[Leia em português](README.md)

## What each example does

1. Authenticates with the API key: `Authorization: Basic <your key>`.
2. Issues an NFS-e in the test environment (homologação): `POST /v1/empresas/{empresaId}/nfes`.
3. Polls the invoice until it reaches a final status: `GET /v1/empresas/{empresaId}/nfes/{nfeId}`.
4. Receives the webhook, checks the invoice against the API and ignores repeated notices.

| Language | Issue and poll | Receive the webhook |
|---|---|---|
| curl | [`curl/emitir-nfse.sh`](curl/emitir-nfse.sh) | [`curl/simular-webhook.sh`](curl/simular-webhook.sh) (tests the receivers) |
| Node.js 18+ | [`node/emitir-nfse.mjs`](node/emitir-nfse.mjs) | [`node/webhook.mjs`](node/webhook.mjs) |
| Python 3.8+ | [`python/emitir_nfse.py`](python/emitir_nfse.py) | [`python/webhook.py`](python/webhook.py) |
| PHP 7.4+ | [`php/emitir-nfse.php`](php/emitir-nfse.php) | [`php/webhook.php`](php/webhook.php) |
| .NET 10 | [`dotnet/EmitirNfse`](dotnet/EmitirNfse/Program.cs) | [`dotnet/Webhook`](dotnet/Webhook/Program.cs) |

The API and its field names are in Portuguese, so the code comments are too.

## Before you start

You need:

- a Nota Gateway account and its API key;
- the ID of a company registered to issue NFS-e (the `empresaId`);
- a city with a test environment. Not every city has one. When it doesn't, the [documentation](https://docs.notagateway.com.br/docs/como-emitir-nota-fiscal-em-ambiente-de-homologação.md) (in Portuguese) explains how to test.

## Setup

```bash
cp .env.example .env    # fill in NG_API_KEY and NG_EMPRESA_ID
set -a; source .env; set +a
```

`NG_API_URL` is optional. It defaults to `https://api.notagateway.com.br`. If you were given a test account with a different address, use that address.

`.env` is in `.gitignore`. Keep the key out of the code.

## Issue an NFS-e

```bash
./curl/emitir-nfse.sh                                 # needs curl and jq
node node/emitir-nfse.mjs
python3 python/emitir_nfse.py
php php/emitir-nfse.php
dotnet run --project dotnet/EmitirNfse
```

They all send the same R$ 1.00 invoice with `"ambienteEmissao": "Homologacao"`. Issuance is asynchronous: the API returns the `nfeId` right away, and the invoice moves through `SolicitandoAutorizacao`, `EmProcessoDeAutorizacao` and `AutorizadaAguardandoGeracaoPDF` until it reaches `Autorizada` (authorized) or `Negada` (rejected). In our tests this took between 30 seconds and just over a minute.

To issue in production, switch to `"ambienteEmissao": "Producao"`.

The service code and the ISS rate come from the company's registration. To send other values on one invoice, use `servico.codigoServicoMunicipio` and `servico.aliquotaIss`.

## Receive the webhook

Nota Gateway notifies your system when an invoice reaches `Autorizada`, `Negada`, `Cancelada` or `CancelamentoNegado`.

1. Start a receiver. They all listen on `http://localhost:3000/webhook/notagateway` (change the port with `PORT`).

   ```bash
   node node/webhook.mjs
   python3 python/webhook.py
   php -S localhost:3000 php/webhook.php
   dotnet run --project dotnet/Webhook
   ```

2. Register the receiver's public URL in the Nota Gateway dashboard, under **Web hooks > Novo web hook**, with Content-Type `application/json`. To test on your machine, use a tunnel, for example `cloudflared tunnel --url http://localhost:3000`.

3. To test without waiting for a new invoice, simulate the notice with the `nfeId` of an invoice you already issued:

   ```bash
   ./curl/simular-webhook.sh <nfeId>
   ```

The notice body looks like this (full example in [`webhook/exemplo-aviso.json`](webhook/exemplo-aviso.json)):

```json
{
  "tipo": "NFS-e",
  "empresaId": "…",
  "nfeId": "…",
  "nfeIdExterno": "the id you sent when issuing",
  "nfeStatus": "Autorizada",
  "nfeMotivoStatus": null,
  "nfeLinkPdf": "https://…/pdf",
  "nfeLinkXml": "https://…/xml",
  "nfeNumero": "5122",
  "nfeNumeroRps": 9
}
```

The receivers do three things that apply to any integration:

- **Check before acting.** The notice isn't signed. The receiver checks that `empresaId` is yours and reads the invoice from the API before updating anything.
- **Ignore repeats.** The same notice can arrive more than once. `nfeId` + `nfeStatus` identifies each one.
- **Return an error when they can't process it.** If the API lookup fails, the receiver answers `500` and Nota Gateway tries again later.

## Things we ran into while testing

- **Send the key as it is.** It is already encoded. Don't use Basic Auth's "username and password" mode, which encodes it again.
- **Send a User-Agent.** Without one, some libraries (such as Python's `urllib`) get `403` with `error code: 1010`.
- **The customer's address must match the CNPJ.** In cities on the national NFS-e system (Emissor Nacional), the address city must be the one registered for the CNPJ (error `E0244`). The CNPJ in the examples is public and registered in Brasília/DF. Replace it with your customer's data.

## Tested

On 02/12/2026 (2 December), each example issued an NFS-e that was authorized in the test environment, in Belo Horizonte/MG, through the Emissor Nacional. Versions used: curl 8.7, Node.js 22, Python 3.9, PHP 8.5 and .NET 10. The receivers were tested with the real notices for those invoices and for a rejected one: a valid notice, a repeat, another company, invalid JSON and a status that doesn't match the API.

## Documentation (in Portuguese)

- [API documentation](https://docs.notagateway.com.br)
- [Issuing an invoice](https://docs.notagateway.com.br/reference/emissao-de-nota-fiscal.md)
- [Webhook](https://docs.notagateway.com.br/docs/webhook.md)
- [Issuing in the test environment](https://docs.notagateway.com.br/docs/como-emitir-nota-fiscal-em-ambiente-de-homologação.md)

## Libraries from the eNotas Gateway era

If you already use the libraries published back when it was eNotas Gateway, their code is here:

- [eNotasGW/php-client](https://github.com/eNotasGW/php-client): PHP, for NFS-e (Packagist `enotas/php-client`)
- [eNotasGW/php-client-v2](https://github.com/eNotasGW/php-client-v2): PHP, for NF-e and NFC-e (Packagist `enotas/php-client-v2`)
- [eNotasGW/.net-client](https://github.com/eNotasGW/.net-client): .NET

## License

[MIT](LICENSE)
