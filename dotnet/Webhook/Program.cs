// Recebe o webhook da Nota Gateway e confere a nota pela API antes de usar.
// Requer .NET 10, sem pacotes extras.
// Uso: NG_API_KEY=... NG_EMPRESA_ID=... dotnet run
// Cadastre no painel a URL pública que aponta para http://localhost:3000/webhook/notagateway

using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Text.Json;

var apiUrl = Environment.GetEnvironmentVariable("NG_API_URL") ?? "https://api.notagateway.com.br";
var apiKey = Environment.GetEnvironmentVariable("NG_API_KEY");
var empresaId = Environment.GetEnvironmentVariable("NG_EMPRESA_ID");
var porta = Environment.GetEnvironmentVariable("PORT") ?? "3000";
if (string.IsNullOrEmpty(apiKey) || string.IsNullOrEmpty(empresaId))
{
    Console.Error.WriteLine("Defina NG_API_KEY e NG_EMPRESA_ID.");
    return 1;
}

var http = new HttpClient { BaseAddress = new Uri(apiUrl) };
http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", apiKey);
http.DefaultRequestHeaders.UserAgent.ParseAdd("notagateway-exemplos-api/1.0 (dotnet)");

// O mesmo aviso pode chegar mais de uma vez. Guarde o que já foi tratado
// (aqui em memória; na sua aplicação, no banco de dados).
var jaTratados = new ConcurrentDictionary<string, bool>();

var app = WebApplication.Create();

app.MapPost("/webhook/notagateway", async (HttpRequest request) =>
{
    JsonElement aviso;
    try
    {
        using var leitor = new StreamReader(request.Body);
        aviso = LerJson(await leitor.ReadToEndAsync());
    }
    catch (JsonException)
    {
        return Results.BadRequest();
    }

    // O aviso não vem assinado. Confira a empresa e depois a própria nota na API.
    if (Texto(aviso, "empresaId") != empresaId)
        return Results.StatusCode(403);

    var nfeId = Texto(aviso, "nfeId");
    var statusAviso = Texto(aviso, "nfeStatus");
    var chave = $"{nfeId}:{statusAviso}";
    if (jaTratados.ContainsKey(chave))
    {
        Console.WriteLine($"Aviso repetido, ignorado: {chave}");
        return Results.Ok();
    }

    var resposta = await http.GetAsync($"/v1/empresas/{empresaId}/nfes/{nfeId}");
    if (!resposta.IsSuccessStatusCode)
    {
        // Responder erro faz a Nota Gateway tentar de novo mais tarde.
        Console.Error.WriteLine($"Falha ao consultar a nota: HTTP {(int)resposta.StatusCode}");
        return Results.StatusCode(500);
    }
    var nota = LerJson(await resposta.Content.ReadAsStringAsync());
    var status = Texto(nota, "status");

    if (status != statusAviso)
    {
        Console.WriteLine($"Status diferente na API ({status}); aviso ignorado.");
        return Results.Ok();
    }

    if (!jaTratados.TryAdd(chave, true))
        return Results.Ok();
    Console.WriteLine($"Nota {Texto(aviso, "nfeIdExterno")} {status}. Número: {Texto(nota, "numero") ?? "-"}");
    if (status == "Negada")
        Console.WriteLine($"Motivo: {Texto(nota, "motivoStatus")}");
    // Aqui entra a sua regra: atualizar o pedido, guardar o PDF e o XML etc.
    return Results.Ok();
});

Console.WriteLine($"Aguardando webhooks em http://localhost:{porta}/webhook/notagateway");
app.Run($"http://localhost:{porta}");
return 0;

// O motivo da negativa pode vir com quebras de linha cruas dentro do texto.
static JsonElement LerJson(string texto) =>
    JsonDocument.Parse(texto.Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ')).RootElement.Clone();

static string? Texto(JsonElement json, string campo) =>
    json.TryGetProperty(campo, out var valor) && valor.ValueKind == JsonValueKind.String ? valor.GetString() : null;
