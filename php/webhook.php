<?php
// Recebe o webhook da Nota Gateway e confere a nota pela API antes de usar.
// Requer PHP 7.4 ou mais novo com a extensão curl, sem dependências.
// Para testar: NG_API_KEY=... NG_EMPRESA_ID=... php -S localhost:3000 webhook.php
// Cadastre no painel a URL pública que aponta para http://localhost:3000/webhook/notagateway

$apiUrl = getenv('NG_API_URL') ?: 'https://api.notagateway.com.br';
$apiKey = getenv('NG_API_KEY');
$empresaId = getenv('NG_EMPRESA_ID');

if ($_SERVER['REQUEST_METHOD'] !== 'POST' || parse_url($_SERVER['REQUEST_URI'], PHP_URL_PATH) !== '/webhook/notagateway') {
    http_response_code(404);
    exit;
}

$aviso = json_decode(str_replace(["\r", "\n", "\t"], ' ', file_get_contents('php://input')), true);
if (!is_array($aviso)) {
    http_response_code(400);
    exit;
}

// O aviso não vem assinado. Confira a empresa e depois a própria nota na API.
if (($aviso['empresaId'] ?? null) !== $empresaId) {
    http_response_code(403);
    exit;
}

// O mesmo aviso pode chegar mais de uma vez. Guarde o que já foi tratado.
// Aqui, um arquivo temporário; na sua aplicação, o banco de dados.
$chave = $aviso['nfeId'] . ':' . $aviso['nfeStatus'];
$registro = sys_get_temp_dir() . '/notagateway-webhooks-tratados.txt';
$tratados = file_exists($registro) ? file($registro, FILE_IGNORE_NEW_LINES) : [];
if (in_array($chave, $tratados, true)) {
    error_log("Aviso repetido, ignorado: $chave");
    http_response_code(200);
    exit;
}

$ch = curl_init("$apiUrl/v1/empresas/$empresaId/nfes/" . rawurlencode($aviso['nfeId']));
curl_setopt_array($ch, [
    CURLOPT_RETURNTRANSFER => true,
    CURLOPT_TIMEOUT => 30,
    CURLOPT_HTTPHEADER => [
        'Authorization: Basic ' . $apiKey,
        'User-Agent: notagateway-exemplos-api/1.0 (php)',
    ],
]);
$texto = curl_exec($ch);
if ($texto === false || curl_getinfo($ch, CURLINFO_HTTP_CODE) >= 400) {
    // Responder erro faz a Nota Gateway tentar de novo mais tarde.
    error_log('Falha ao consultar a nota: ' . ($texto ?: curl_error($ch)));
    http_response_code(500);
    exit;
}
$nota = json_decode(str_replace(["\r", "\n", "\t"], ' ', $texto), true);

if ($nota['status'] !== $aviso['nfeStatus']) {
    error_log("Status diferente na API ({$nota['status']}); aviso ignorado.");
    http_response_code(200);
    exit;
}

file_put_contents($registro, $chave . "\n", FILE_APPEND | LOCK_EX);
error_log("Nota {$aviso['nfeIdExterno']} {$nota['status']}. Número: " . ($nota['numero'] ?? '-'));
if ($nota['status'] === 'Negada') {
    error_log("Motivo: {$nota['motivoStatus']}");
}
// Aqui entra a sua regra: atualizar o pedido, guardar o PDF e o XML etc.
http_response_code(200);
