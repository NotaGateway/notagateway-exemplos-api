// Emite uma NFS-e em homologação e consulta até o status final.
// Requer .NET 10, sem pacotes extras.
// Uso: NG_API_KEY=... NG_EMPRESA_ID=... dotnet run

using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

var apiUrl = Environment.GetEnvironmentVariable("NG_API_URL") ?? "https://api.notagateway.com.br";
var apiKey = Environment.GetEnvironmentVariable("NG_API_KEY");
var empresaId = Environment.GetEnvironmentVariable("NG_EMPRESA_ID");
if (string.IsNullOrEmpty(apiKey) || string.IsNullOrEmpty(empresaId))
{
    Console.Error.WriteLine("Defina NG_API_KEY e NG_EMPRESA_ID.");
    return 1;
}

using var http = new HttpClient { BaseAddress = new Uri(apiUrl) };
// A chave da API já vem codificada: vai como está, depois de "Basic".
http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", apiKey);
// Sem um User-Agent, a requisição pode ser bloqueada (erro 1010).
http.DefaultRequestHeaders.UserAgent.ParseAdd("notagateway-exemplos-api/1.0 (dotnet)");

var idExterno = $"exemplo-dotnet-{DateTime.UtcNow:yyyyMMddHHmmss}";

var nota = new
{
    idExterno,
    ambienteEmissao = "Homologacao",
    enviarPorEmail = false,
    cliente = new
    {
        tipoPessoa = "J",
        nome = "Cliente de Exemplo Ltda",
        cpfCnpj = "00000000000191",
        endereco = new
        {
            pais = "Brasil",
            uf = "DF",
            cidade = "Brasília",
            logradouro = "SAUN Quadra 5 Lote B",
            numero = "S/N",
            bairro = "Asa Norte",
            cep = "70040912",
        },
    },
    servico = new
    {
        descricao = "Serviço de exemplo emitido em homologação",
    },
    valorTotal = 1.00m,
};

// 1. Emitir. A resposta traz o nfeId; a emissão segue de forma assíncrona.
var emitida = await LerJson(await http.PostAsJsonAsync($"/v1/empresas/{empresaId}/nfes", nota));
var nfeId = emitida.GetProperty("nfeId").GetString();
Console.WriteLine($"Nota enviada. idExterno={idExterno} nfeId={nfeId}");

// 2. Consultar até um status final (Autorizada ou Negada).
//    Em produção, prefira o webhook; a consulta serve para testes e conferência.
for (var tentativa = 0; tentativa < 36; tentativa++)
{
    var atual = await LerJson(await http.GetAsync($"/v1/empresas/{empresaId}/nfes/{nfeId}"));
    var status = atual.GetProperty("status").GetString();
    Console.WriteLine($"status: {status}");

    if (status == "Autorizada")
    {
        Console.WriteLine($"número: {atual.GetProperty("numero").GetString()}");
        Console.WriteLine($"código de verificação: {atual.GetProperty("codigoVerificacao").GetString()}");
        Console.WriteLine($"PDF: {atual.GetProperty("linkDownloadPDF").GetString()}");
        Console.WriteLine($"XML: {atual.GetProperty("linkDownloadXML").GetString()}");
        return 0;
    }
    if (status == "Negada")
    {
        Console.WriteLine(atual.GetProperty("motivoStatus").GetString());
        return 1;
    }
    await Task.Delay(TimeSpan.FromSeconds(5));
}

Console.WriteLine($"A nota ainda não chegou a um status final. Consulte de novo pelo nfeId {nfeId}.");
return 2;

// O motivo da negativa pode vir com quebras de linha cruas dentro do texto,
// o que o System.Text.Json recusa. Trocar por espaço resolve sem mudar o conteúdo.
static async Task<JsonElement> LerJson(HttpResponseMessage resposta)
{
    var texto = (await resposta.Content.ReadAsStringAsync())
        .Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');
    if (!resposta.IsSuccessStatusCode)
        throw new HttpRequestException($"HTTP {(int)resposta.StatusCode}: {texto}");
    return JsonDocument.Parse(texto).RootElement.Clone();
}
