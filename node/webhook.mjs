// Recebe o webhook da Nota Gateway e confere a nota pela API antes de usar.
// Requer Node.js 18 ou mais novo, sem dependências.
// Uso: NG_API_KEY=... NG_EMPRESA_ID=... node webhook.mjs
// Cadastre no painel a URL pública que aponta para http://localhost:3000/webhook/notagateway

import { createServer } from "node:http";

const API_URL = process.env.NG_API_URL ?? "https://api.notagateway.com.br";
const API_KEY = process.env.NG_API_KEY;
const EMPRESA_ID = process.env.NG_EMPRESA_ID;
const PORTA = Number(process.env.PORT ?? 3000);
if (!API_KEY || !EMPRESA_ID) {
  console.error("Defina NG_API_KEY e NG_EMPRESA_ID.");
  process.exit(1);
}

// O mesmo aviso pode chegar mais de uma vez. Guarde o que já foi tratado
// (aqui em memória; na sua aplicação, no banco de dados).
const jaTratados = new Set();

function lerCorpo(req) {
  return new Promise((resolve, reject) => {
    let corpo = "";
    req.on("data", (parte) => (corpo += parte));
    req.on("end", () => resolve(corpo));
    req.on("error", reject);
  });
}

async function consultarNota(nfeId) {
  const resposta = await fetch(`${API_URL}/v1/empresas/${EMPRESA_ID}/nfes/${nfeId}`, {
    headers: { Authorization: `Basic ${API_KEY}` },
  });
  const texto = (await resposta.text()).replace(/[\r\n\t]/g, " ");
  if (!resposta.ok) throw new Error(`HTTP ${resposta.status}: ${texto}`);
  return JSON.parse(texto);
}

const servidor = createServer(async (req, res) => {
  if (req.method !== "POST" || req.url !== "/webhook/notagateway") {
    res.writeHead(404).end();
    return;
  }

  let aviso;
  try {
    aviso = JSON.parse((await lerCorpo(req)).replace(/[\r\n\t]/g, " "));
  } catch {
    res.writeHead(400).end();
    return;
  }

  // O aviso não vem assinado. Confira a empresa e depois a própria nota na API.
  if (aviso.empresaId !== EMPRESA_ID) {
    res.writeHead(403).end();
    return;
  }

  const chave = `${aviso.nfeId}:${aviso.nfeStatus}`;
  if (jaTratados.has(chave)) {
    console.log(`Aviso repetido, ignorado: ${chave}`);
    res.writeHead(200).end();
    return;
  }

  try {
    const nota = await consultarNota(aviso.nfeId);
    if (nota.status !== aviso.nfeStatus) {
      console.log(`Status diferente na API (${nota.status}); aviso ignorado.`);
      res.writeHead(200).end();
      return;
    }
    jaTratados.add(chave);
    console.log(`Nota ${aviso.nfeIdExterno} ${nota.status}. Número: ${nota.numero ?? "-"}`);
    if (nota.status === "Negada") console.log(`Motivo: ${nota.motivoStatus}`);
    // Aqui entra a sua regra: atualizar o pedido, guardar o PDF e o XML etc.
    res.writeHead(200).end();
  } catch (erro) {
    // Responder erro faz a Nota Gateway tentar de novo mais tarde.
    console.error(erro);
    res.writeHead(500).end();
  }
});

servidor.listen(PORTA, () => {
  console.log(`Aguardando webhooks em http://localhost:${PORTA}/webhook/notagateway`);
});
