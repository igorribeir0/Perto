using System.Collections.Concurrent;
using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 256 * 1024);
builder.Services.AddHttpClient("meta", c => c.Timeout = TimeSpan.FromSeconds(15));

string Required(string key) => builder.Configuration[key] is { Length: > 0 } value
    ? value : throw new InvalidOperationException($"Configuração obrigatória ausente: {key}");
var verifyToken = Required("Meta:VerifyToken");
var appSecret = Required("Meta:AppSecret");
var accessToken = Required("Meta:AccessToken");
var phoneNumberId = Required("Meta:PhoneNumberId");
var apiVersion = builder.Configuration["Meta:GraphVersion"] ?? "v27.0";
var allowedNumbers = Required("Pilot:AllowedNumbers")
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
    .Select(n => n.TrimStart('+'))
    .ToHashSet(StringComparer.Ordinal);
if (allowedNumbers.Count == 0)
    throw new InvalidOperationException("Informe ao menos um telefone em Pilot:AllowedNumbers");

var lists = new ConcurrentDictionary<string, ConcurrentQueue<string>>();
var processedIds = new ConcurrentDictionary<string, byte>();
var app = builder.Build();

app.MapGet("/health", () => Results.Ok(new { service = "Perto WhatsApp Pilot", status = "ok" }));

// Handshake obrigatório da Meta.
app.MapGet("/webhook", (HttpRequest request) =>
{
    var mode = request.Query["hub.mode"].ToString();
    var supplied = request.Query["hub.verify_token"].ToString();
    var challenge = request.Query["hub.challenge"].ToString();
    if (mode != "subscribe" || !SecureEquals(supplied, verifyToken))
        return Results.StatusCode(403);
    return Results.Text(challenge, "text/plain");
});

// Apenas eventos assinados; nunca registrar telefones e conteúdo no log.
app.MapPost("/webhook", async (HttpRequest request, IHttpClientFactory factory) =>
{
    var signature = request.Headers["X-Hub-Signature-256"].ToString();
    if (!signature.StartsWith("sha256=", StringComparison.OrdinalIgnoreCase))
        return Results.Unauthorized();

    using var stream = new MemoryStream();
    await request.Body.CopyToAsync(stream);
    var data = stream.ToArray();
    var expected = HMACSHA256.HashData(Encoding.UTF8.GetBytes(appSecret), data);
    byte[] supplied;
    try { supplied = Convert.FromHexString(signature[7..]); }
    catch (FormatException) { return Results.Unauthorized(); }
    if (!CryptographicOperations.FixedTimeEquals(supplied, expected))
        return Results.Unauthorized();

    try
    {
        using var document = JsonDocument.Parse(data);
        if (!TryArray(document.RootElement, "entry", out var entries))
            return Results.Ok(new { received = true });

        foreach (var entry in entries.EnumerateArray())
        {
            if (!TryArray(entry, "changes", out var changes)) continue;
            foreach (var change in changes.EnumerateArray())
            {
                if (!change.TryGetProperty("value", out var value)) continue;
                // Status das mensagens enviadas: não registrar número, texto ou ID do usuário.
                if (TryArray(value, "statuses", out var statuses))
                {
                    foreach (var delivery in statuses.EnumerateArray())
                    {
                        if (delivery.ValueKind != JsonValueKind.Object) continue;
                        var deliveryState = delivery.TryGetProperty("status", out var stateField)
                            ? stateField.GetString() : "unknown";
                        if (delivery.TryGetProperty("errors", out var errors) &&
                            errors.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var error in errors.EnumerateArray())
                            {
                                int? deliveryCode = error.ValueKind == JsonValueKind.Object &&
                                    error.TryGetProperty("code", out var errorCode) &&
                                    errorCode.TryGetInt32(out var codeNumber) ? codeNumber : null;
                                app.Logger.LogWarning("Meta delivery status={State}; errorCode={ErrorCode}",
                                    deliveryState, deliveryCode);
                            }
                        }
                        else
                        {
                            app.Logger.LogInformation("Meta delivery status={State}", deliveryState);
                        }
                    }
                }
                if (!value.TryGetProperty("metadata", out var metadata) ||
                    !metadata.TryGetProperty("phone_number_id", out var numberId) ||
                    numberId.GetString() != phoneNumberId) continue;
                if (!TryArray(value, "messages", out var messages)) continue;

                foreach (var message in messages.EnumerateArray())
                {
                    if (!message.TryGetProperty("type", out var type) || type.GetString() != "text") continue;
                    if (!message.TryGetProperty("from", out var fromJson) ||
                        !message.TryGetProperty("id", out var idJson) ||
                        !message.TryGetProperty("text", out var textJson) ||
                        !textJson.TryGetProperty("body", out var bodyJson)) continue;

                    var from = fromJson.GetString();
                    var id = idJson.GetString();
                    var body = bodyJson.GetString();
                    if (string.IsNullOrWhiteSpace(from) || string.IsNullOrWhiteSpace(id) ||
                        body is null || !allowedNumbers.Contains(from)) continue;
                    if (!processedIds.TryAdd(id, 0)) continue;

                    var reply = Reply(from, body);
                    using var outbound = new HttpRequestMessage(HttpMethod.Post,
                        $"https://graph.facebook.com/{apiVersion}/{phoneNumberId}/messages");
                    outbound.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
                    outbound.Content = JsonContent.Create(new
                    {
                        messaging_product = "whatsapp", to = from, type = "text",
                        text = new { preview_url = false, body = reply }
                    });

                    try
                    {
                        using var response = await factory.CreateClient("meta").SendAsync(outbound);
                        if (!response.IsSuccessStatusCode)
                        {
                            processedIds.TryRemove(id, out _);
                            // Registrar apenas códigos técnicos de erro — nunca payload, texto, telefones ou tokens.
                            int? metaCode = null;
                            int? metaSubcode = null;
                            try
                            {
                                using var errorStream = await response.Content.ReadAsStreamAsync();
                                using var errorDocument = await JsonDocument.ParseAsync(errorStream);
                                if (errorDocument.RootElement.TryGetProperty("error", out var metaError))
                                {
                                    if (metaError.TryGetProperty("code", out var codeField) &&
                                        codeField.TryGetInt32(out var codeValue)) metaCode = codeValue;
                                    if (metaError.TryGetProperty("error_subcode", out var subcodeField) &&
                                        subcodeField.TryGetInt32(out var subcodeValue)) metaSubcode = subcodeValue;
                                }
                            }
                            catch (JsonException) { } // A Meta pode retornar uma resposta não JSON.
                            app.Logger.LogWarning(
                                "Falha no envio à Meta: HTTP {Status}; MetaCode={MetaCode}; MetaSubcode={MetaSubcode}",
                                (int)response.StatusCode, metaCode, metaSubcode);
                            return Results.StatusCode(503);
                        }
                    }
                    catch (HttpRequestException)
                    {
                        processedIds.TryRemove(id, out _);
                        app.Logger.LogWarning("Falha de rede ao enviar resposta à Meta");
                        return Results.StatusCode(503);
                    }
                    catch (TaskCanceledException)
                    {
                        processedIds.TryRemove(id, out _);
                        app.Logger.LogWarning("Timeout ao enviar resposta à Meta");
                        return Results.StatusCode(503);
                    }
                }
            }
        }
        return Results.Ok(new { received = true });
    }
    catch (JsonException)
    {
        return Results.BadRequest(new { error = "Invalid JSON" });
    }
});

app.Run();

string Reply(string from, string raw)
{
    var text = raw.Trim();
    if (text.Length > 250) return "Mensagem muito longa. Envie *menu* para ver os comandos.";
    if (text.Equals("oi", StringComparison.OrdinalIgnoreCase) ||
        text.Equals("ola", StringComparison.OrdinalIgnoreCase) ||
        text.Equals("olá", StringComparison.OrdinalIgnoreCase) ||
        text.Equals("perto", StringComparison.OrdinalIgnoreCase) ||
        text.Equals("menu", StringComparison.OrdinalIgnoreCase))
        return "👋 *Perto — Seu dia, mais simples!*\n\n" +
               "💸 *dividir 120 por 4* — divide uma conta\n" +
               "🛒 *lista adicionar café* — adiciona uma compra\n" +
               "📋 *lista* — mostra suas compras\n" +
               "🗑️ *lista limpar* — apaga a lista\n\n" +
               "Este é nosso primeiro piloto!";

    var division = Regex.Match(text,
        @"^dividir\s+(?:r\$\s*)?(\d{1,8}(?:[.,]\d{1,2})?)\s+por\s+(\d{1,2})$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
    if (division.Success && decimal.TryParse(division.Groups[1].Value.Replace(',', '.'),
            NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount) &&
        int.TryParse(division.Groups[2].Value, out var people) && people > 0 && amount > 0)
    {
        long cents = decimal.ToInt64(amount * 100m);
        long each = cents / people;
        long extra = cents % people;
        var formattedAmount = (cents / 100m).ToString("C", CultureInfo.GetCultureInfo("pt-BR"));
        var standard = (each / 100m).ToString("C", CultureInfo.GetCultureInfo("pt-BR"));
        if (extra == 0) return $"💸 *Divisão de conta*\nTotal: {formattedAmount}\nPessoas: {people}\nCada pessoa paga *{standard}*.";
        var higher = ((each + 1) / 100m).ToString("C", CultureInfo.GetCultureInfo("pt-BR"));
        return $"💸 *Divisão exata*\nTotal: {formattedAmount}\n" +
               $"{extra} pessoa(s) pagam *{higher}* e {people - extra} pagam *{standard}*.";
    }

    var addition = Regex.Match(text, @"^(?:lista\s+(?:adicionar|add)|adicionar)\s+(.+)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
    if (addition.Success)
    {
        var item = addition.Groups[1].Value.Trim();
        if (item.Length is < 2 or > 100) return "O item deve ter entre 2 e 100 caracteres.";
        var list = lists.GetOrAdd(from, _ => new ConcurrentQueue<string>());
        if (list.Count >= 30) return "Sua lista já tem 30 itens. Envie *lista limpar* para começar outra.";
        list.Enqueue(item);
        return $"✅ *{item}* adicionado!\nEnvie *lista* para consultar.";
    }
    if (text.Equals("lista limpar", StringComparison.OrdinalIgnoreCase))
    {
        lists.TryRemove(from, out _);
        return "🗑️ Lista apagada!";
    }
    if (text.Equals("lista", StringComparison.OrdinalIgnoreCase))
    {
        if (!lists.TryGetValue(from, out var list) || list.IsEmpty)
            return "🛒 Sua lista está vazia. Envie *lista adicionar arroz*.";
        return "🛒 *Sua lista de compras*\n" +
               string.Join("\n", list.ToArray().Select((item, i) => $"{i + 1}. {item}"));
    }
    return "Ainda não entendi esse pedido. 😊\nEnvie *menu* para ver o que o Perto já faz.";
}

static bool TryArray(JsonElement parent, string name, out JsonElement element)
{
    element = default;
    return parent.ValueKind == JsonValueKind.Object &&
           parent.TryGetProperty(name, out element) && element.ValueKind == JsonValueKind.Array;
}

static bool SecureEquals(string a, string b)
{
    var left = Encoding.UTF8.GetBytes(a);
    var right = Encoding.UTF8.GetBytes(b);
    return CryptographicOperations.FixedTimeEquals(left, right);
}
