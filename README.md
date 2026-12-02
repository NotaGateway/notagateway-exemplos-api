# Exemplos da API da Nota Gateway

Exemplos curtos para autenticar, emitir uma NFS-e e receber o webhook da API da Nota Gateway, em curl, Node.js, Python, PHP e .NET. Nenhum usa biblioteca externa. A Nota Gateway é a antiga eNotas Gateway.

[Read in English](README.en.md)

## O que cada exemplo faz

1. Autentica com a chave da API: `Authorization: Basic <sua chave>`.
2. Emite uma NFS-e em homologação: `POST /v1/empresas/{empresaId}/nfes`.
3. Consulta a nota até ela chegar a um status final: `GET /v1/empresas/{empresaId}/nfes/{nfeId}`.
4. Recebe o webhook, confere a nota na API e ignora avisos repetidos.

| Linguagem | Emitir e consultar | Receber o webhook |
|---|---|---|
| curl | [`curl/emitir-nfse.sh`](curl/emitir-nfse.sh) | [`curl/simular-webhook.sh`](curl/simular-webhook.sh) (testa os receptores) |
| Node.js 18+ | [`node/emitir-nfse.mjs`](node/emitir-nfse.mjs) | [`node/webhook.mjs`](node/webhook.mjs) |
| Python 3.8+ | [`python/emitir_nfse.py`](python/emitir_nfse.py) | [`python/webhook.py`](python/webhook.py) |
| PHP 7.4+ | [`php/emitir-nfse.php`](php/emitir-nfse.php) | [`php/webhook.php`](php/webhook.php) |
| .NET 10 | [`dotnet/EmitirNfse`](dotnet/EmitirNfse/Program.cs) | [`dotnet/Webhook`](dotnet/Webhook/Program.cs) |

## Antes de começar

Você precisa de:

- uma conta na Nota Gateway e a chave da API dessa conta;
- o ID de uma empresa cadastrada para emitir NFS-e (o `empresaId`);
- uma prefeitura com ambiente de homologação. Quando a prefeitura não tem, a [documentação](https://docs.notagateway.com.br/docs/como-emitir-nota-fiscal-em-ambiente-de-homologação.md) explica como testar.

## Configurar

```bash
cp .env.example .env    # preencha NG_API_KEY e NG_EMPRESA_ID
set -a; source .env; set +a
```

`NG_API_URL` é opcional. O padrão é `https://api.notagateway.com.br`. Se você recebeu uma conta de testes com outro endereço, use esse endereço.

O `.env` está no `.gitignore`. Não coloque a chave no código.

## Emitir uma NFS-e

```bash
./curl/emitir-nfse.sh                                 # requer curl e jq
node node/emitir-nfse.mjs
python3 python/emitir_nfse.py
php php/emitir-nfse.php
dotnet run --project dotnet/EmitirNfse
```

Todos enviam a mesma nota de R$ 1,00 com `"ambienteEmissao": "Homologacao"`. A emissão é assíncrona: a API devolve o `nfeId` na hora, e a nota passa por `SolicitandoAutorizacao`, `EmProcessoDeAutorizacao` e `AutorizadaAguardandoGeracaoPDF` até chegar a `Autorizada` ou `Negada`. Nos testes que a gente fez, isso levou entre 30 segundos e pouco mais de 1 minuto.

Para emitir em produção, troque para `"ambienteEmissao": "Producao"`.

A API usa o código de serviço e a alíquota de ISS do cadastro da empresa. Para mandar outros valores numa nota, use `servico.codigoServicoMunicipio` e `servico.aliquotaIss`.

## Receber o webhook

A Nota Gateway avisa o seu sistema quando a nota chega a `Autorizada`, `Negada`, `Cancelada` ou `CancelamentoNegado`.

1. Suba um receptor. Todos escutam em `http://localhost:3000/webhook/notagateway` (troque a porta com `PORT`).

   ```bash
   node node/webhook.mjs
   python3 python/webhook.py
   php -S localhost:3000 php/webhook.php
   dotnet run --project dotnet/Webhook
   ```

2. Cadastre a URL pública do receptor no painel da Nota Gateway, em **Web hooks > Novo web hook**, com Content-Type `application/json`. Para testar na sua máquina, exponha a porta com um túnel, por exemplo `cloudflared tunnel --url http://localhost:3000`.

3. Para testar sem esperar uma nota nova, simule o aviso com o `nfeId` de uma nota já emitida:

   ```bash
   ./curl/simular-webhook.sh <nfeId>
   ```

O corpo do aviso é assim (exemplo completo em [`webhook/exemplo-aviso.json`](webhook/exemplo-aviso.json)):

```json
{
  "tipo": "NFS-e",
  "empresaId": "…",
  "nfeId": "…",
  "nfeIdExterno": "o id que você mandou na emissão",
  "nfeStatus": "Autorizada",
  "nfeMotivoStatus": null,
  "nfeLinkPdf": "https://…/pdf",
  "nfeLinkXml": "https://…/xml",
  "nfeNumero": "5122",
  "nfeNumeroRps": 9
}
```

Os receptores fazem três coisas que valem para qualquer integração:

- **Conferem antes de usar.** O aviso não vem assinado. O receptor confere se o `empresaId` é o seu e consulta a nota na API antes de atualizar qualquer coisa.
- **Ignoram repetidos.** O mesmo aviso pode chegar mais de uma vez. A chave `nfeId` + `nfeStatus` identifica cada um.
- **Respondem erro quando não conseguem tratar.** Se a consulta à API falha, o receptor responde `500` e a Nota Gateway tenta de novo mais tarde.

## O que a gente encontrou nos testes

- **Envie a chave do jeito que ela vem.** Ela já está codificada. Não use o modo "usuário e senha" do Basic Auth, porque ele codifica a chave de novo.
- **Mande um User-Agent.** Sem ele, algumas bibliotecas (como o `urllib` do Python) recebem `403` com `error code: 1010`.
- **O endereço do cliente precisa bater com o CNPJ.** Nas cidades do Emissor Nacional, o município do endereço tem que ser o do cadastro do CNPJ (erro `E0244`). O CNPJ dos exemplos é público e fica em Brasília/DF. Troque pelos dados do seu cliente.

## Testado

Em 02/12/2026, cada exemplo emitiu uma NFS-e autorizada em homologação, em Belo Horizonte/MG, pelo Emissor Nacional. Versões usadas: curl 8.7, Node.js 22, Python 3.9, PHP 8.5 e .NET 10. Os receptores foram testados com os avisos reais dessas notas e de uma nota negada: aviso válido, repetido, de outra empresa, JSON inválido e status que não confere com a API.

## Documentação

- [Documentação da API](https://docs.notagateway.com.br)
- [Emissão de nota fiscal](https://docs.notagateway.com.br/reference/emissao-de-nota-fiscal.md)
- [Webhook](https://docs.notagateway.com.br/docs/webhook.md)
- [Como emitir em homologação](https://docs.notagateway.com.br/docs/como-emitir-nota-fiscal-em-ambiente-de-homologação.md)

## Bibliotecas da época da eNotas Gateway

Quem já usa as bibliotecas publicadas na época da eNotas Gateway encontra o código delas aqui:

- [eNotasGW/php-client](https://github.com/eNotasGW/php-client): PHP, para NFS-e (Packagist `enotas/php-client`)
- [eNotasGW/php-client-v2](https://github.com/eNotasGW/php-client-v2): PHP, para NF-e e NFC-e (Packagist `enotas/php-client-v2`)
- [eNotasGW/.net-client](https://github.com/eNotasGW/.net-client): .NET

## Licença

[MIT](LICENSE)
