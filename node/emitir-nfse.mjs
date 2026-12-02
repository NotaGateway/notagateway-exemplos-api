// Emite uma NFS-e em homologação e consulta até o status final.
// Requer Node.js 18 ou mais novo (fetch nativo), sem dependências.
// Uso: NG_API_KEY=... NG_EMPRESA_ID=... node emitir-nfse.mjs

const API_URL = process.env.NG_API_URL ?? "https://api.notagateway.com.br";
const API_KEY = process.env.NG_API_KEY;
const EMPRESA_ID = process.env.NG_EMPRESA_ID;
if (!API_KEY || !EMPRESA_ID) {
  console.error("Defina NG_API_KEY e NG_EMPRESA_ID.");
  process.exit(1);
}

// A chave da API já vem codificada: vai como está, depois de "Basic".
const headers = {
  Authorization: `Basic ${API_KEY}`,
  "Content-Type": "application/json",
};

// O motivo da negativa pode vir com quebras de linha cruas dentro do texto,
// o que o JSON.parse recusa. Trocar por espaço resolve sem mudar o conteúdo.
async function lerJson(resposta) {
  const texto = (await resposta.text()).replace(/[\r\n\t]/g, " ");
  if (!resposta.ok) throw new Error(`HTTP ${resposta.status}: ${texto}`);
  return JSON.parse(texto);
}

const idExterno = `exemplo-node-${Date.now()}`;

const nota = {
  idExterno,
  ambienteEmissao: "Homologacao",
  enviarPorEmail: false,
  cliente: {
    tipoPessoa: "J",
    nome: "Cliente de Exemplo Ltda",
    cpfCnpj: "00000000000191",
    endereco: {
      pais: "Brasil",
      uf: "DF",
      cidade: "Brasília",
      logradouro: "SAUN Quadra 5 Lote B",
      numero: "S/N",
      bairro: "Asa Norte",
      cep: "70040912",
    },
  },
  servico: {
    descricao: "Serviço de exemplo emitido em homologação",
  },
  valorTotal: 1.0,
};

// 1. Emitir. A resposta traz o nfeId; a emissão segue de forma assíncrona.
const { nfeId } = await lerJson(
  await fetch(`${API_URL}/v1/empresas/${EMPRESA_ID}/nfes`, {
    method: "POST",
    headers,
    body: JSON.stringify(nota),
  }),
);
console.log(`Nota enviada. idExterno=${idExterno} nfeId=${nfeId}`);

// 2. Consultar até um status final (Autorizada ou Negada).
//    Em produção, prefira o webhook; a consulta serve para testes e conferência.
for (let tentativa = 0; tentativa < 36; tentativa++) {
  const atual = await lerJson(
    await fetch(`${API_URL}/v1/empresas/${EMPRESA_ID}/nfes/${nfeId}`, { headers }),
  );
  console.log(`status: ${atual.status}`);

  if (atual.status === "Autorizada") {
    console.log({
      numero: atual.numero,
      codigoVerificacao: atual.codigoVerificacao,
      pdf: atual.linkDownloadPDF,
      xml: atual.linkDownloadXML,
    });
    process.exit(0);
  }
  if (atual.status === "Negada") {
    console.log(atual.motivoStatus);
    process.exit(1);
  }
  await new Promise((r) => setTimeout(r, 5000));
}

console.log(`A nota ainda não chegou a um status final. Consulte de novo pelo nfeId ${nfeId}.`);
process.exit(2);
