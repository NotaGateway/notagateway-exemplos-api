<?php
// Emite uma NFS-e em homologação e consulta até o status final.
// Requer PHP 7.4 ou mais novo com a extensão curl, sem dependências.
// Uso: NG_API_KEY=... NG_EMPRESA_ID=... php emitir-nfse.php

$apiUrl = getenv('NG_API_URL') ?: 'https://api.notagateway.com.br';
$apiKey = getenv('NG_API_KEY');
$empresaId = getenv('NG_EMPRESA_ID');
if (!$apiKey || !$empresaId) {
    fwrite(STDERR, "Defina NG_API_KEY e NG_EMPRESA_ID.\n");
    exit(1);
}

function chamar(string $metodo, string $url, string $apiKey, ?array $corpo = null): array
{
    $ch = curl_init($url);
    curl_setopt_array($ch, [
        CURLOPT_CUSTOMREQUEST => $metodo,
        CURLOPT_RETURNTRANSFER => true,
        CURLOPT_TIMEOUT => 30,
        CURLOPT_HTTPHEADER => [
            // A chave da API já vem codificada: vai como está, depois de "Basic".
            'Authorization: Basic ' . $apiKey,
            'Content-Type: application/json',
            // Sem um User-Agent, a requisição pode ser bloqueada (erro 1010).
            'User-Agent: notagateway-exemplos-api/1.0 (php)',
        ],
    ]);
    if ($corpo !== null) {
        curl_setopt($ch, CURLOPT_POSTFIELDS, json_encode($corpo, JSON_UNESCAPED_UNICODE));
    }
    $texto = curl_exec($ch);
    $codigo = curl_getinfo($ch, CURLINFO_HTTP_CODE);
    if ($texto === false || $codigo >= 400) {
        fwrite(STDERR, "HTTP $codigo: " . ($texto ?: curl_error($ch)) . "\n");
        exit(1);
    }
    // O motivo da negativa pode vir com quebras de linha cruas dentro do texto.
    return json_decode(str_replace(["\r", "\n", "\t"], ' ', $texto), true) ?? [];
}

$idExterno = 'exemplo-php-' . date('YmdHis');

$nota = [
    'idExterno' => $idExterno,
    'ambienteEmissao' => 'Homologacao',
    'enviarPorEmail' => false,
    'cliente' => [
        'tipoPessoa' => 'J',
        'nome' => 'Cliente de Exemplo Ltda',
        'cpfCnpj' => '00000000000191',
        'endereco' => [
            'pais' => 'Brasil',
            'uf' => 'DF',
            'cidade' => 'Brasília',
            'logradouro' => 'SAUN Quadra 5 Lote B',
            'numero' => 'S/N',
            'bairro' => 'Asa Norte',
            'cep' => '70040912',
        ],
    ],
    'servico' => [
        'descricao' => 'Serviço de exemplo emitido em homologação',
    ],
    'valorTotal' => 1.00,
];

// 1. Emitir. A resposta traz o nfeId; a emissão segue de forma assíncrona.
$nfeId = chamar('POST', "$apiUrl/v1/empresas/$empresaId/nfes", $apiKey, $nota)['nfeId'];
echo "Nota enviada. idExterno=$idExterno nfeId=$nfeId\n";

// 2. Consultar até um status final (Autorizada ou Negada).
//    Em produção, prefira o webhook; a consulta serve para testes e conferência.
for ($tentativa = 0; $tentativa < 36; $tentativa++) {
    $atual = chamar('GET', "$apiUrl/v1/empresas/$empresaId/nfes/$nfeId", $apiKey);
    echo "status: {$atual['status']}\n";

    if ($atual['status'] === 'Autorizada') {
        echo "número: {$atual['numero']}\n";
        echo "código de verificação: {$atual['codigoVerificacao']}\n";
        echo "PDF: {$atual['linkDownloadPDF']}\n";
        echo "XML: {$atual['linkDownloadXML']}\n";
        exit(0);
    }
    if ($atual['status'] === 'Negada') {
        echo $atual['motivoStatus'] . "\n";
        exit(1);
    }
    sleep(5);
}

echo "A nota ainda não chegou a um status final. Consulte de novo pelo nfeId $nfeId.\n";
exit(2);
