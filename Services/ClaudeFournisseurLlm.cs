using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace Agent24.Services;

// Appel direct de l'API Messages d'Anthropic (POST https://api.anthropic.com/v1/messages), sans SDK.
// L'adresse de base et le délai (30 s) sont réglés dans Program.cs.
public class ClaudeFournisseurLlm : IFournisseurLlm
{
    private const string VersionApi = "2023-06-01";
    private const string MessageRepli =
        "Désolé, je n'arrive pas à répondre pour le moment. Le commerçant vous écrira bientôt. / Sorry, I can't reply right now. The shop owner will write to you soon.";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _http;
    private readonly LlmOptions _opt;
    private readonly ILogger<ClaudeFournisseurLlm> _log;

    public ClaudeFournisseurLlm(HttpClient http, IOptions<LlmOptions> opt, ILogger<ClaudeFournisseurLlm> log)
    {
        _http = http;
        _opt = opt.Value;
        _log = log;
    }

    public async Task<string> RepondreAsync(string promptSysteme, IReadOnlyList<MessageLlm> messages, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_opt.ApiKey))
            throw new InvalidOperationException("La variable ANTHROPIC_API_KEY est absente.");

        var corps = new
        {
            model = _opt.Modele,
            max_tokens = _opt.MaxTokens,
            system = promptSysteme,
            // Haiku 5.5 réfléchit par défaut et ces "tokens de réflexion" comptent dans max_tokens :
            // avec une limite de 500, il pourrait s'arrêter avant d'écrire la réponse.
            thinking = new { type = "disabled" },
            messages = messages.Select(m => new { role = m.Role, content = ContenuMessage(m) }).ToList()
        };

        using var req = new HttpRequestMessage(HttpMethod.Post, "v1/messages")
        {
            Content = JsonContent.Create(corps, options: Json)
        };
        req.Headers.Add("x-api-key", _opt.ApiKey);
        req.Headers.Add("anthropic-version", VersionApi);

        using var rep = await _http.SendAsync(req, ct);
        var json = await rep.Content.ReadAsStringAsync(ct);

        if (!rep.IsSuccessStatusCode)
        {
            var extrait = ExtraireMessageErreur(json);
            _log.LogError("API Anthropic : erreur HTTP {Code} : {Extrait}", (int)rep.StatusCode, extrait);
            throw new HttpRequestException(
                $"L'API Anthropic a répondu {(int)rep.StatusCode} : {extrait}", null, rep.StatusCode);
        }

        try
        {
            return LireReponse(json);
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException("Réponse illisible de l'API Anthropic.", ex);
        }
    }

    // Sans image : le texte seul. Avec images : des blocs, d'abord les images (base64), puis le texte.
    private static object ContenuMessage(MessageLlm m)
    {
        if (m.Images is null || m.Images.Count == 0) return m.Texte;

        var blocs = new List<object>();
        foreach (var image in m.Images)
            blocs.Add(new { type = "image", source = new { type = "base64", media_type = image.TypeMime, data = image.DonneesBase64 } });
        blocs.Add(new { type = "text", text = m.Texte });
        return blocs;
    }

    // Réponse attendue : { "content": [ {"type":"text","text":"..."}, ... ], "stop_reason": "end_turn", ... }
    // Il peut y avoir d'autres blocs (par exemple "thinking") : on ne garde que ceux de type "text".
    private string LireReponse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var racine = doc.RootElement;
        if (racine.ValueKind != JsonValueKind.Object)
            throw new InvalidOperationException("Réponse inattendue de l'API Anthropic.");

        var stopReason = racine.TryGetProperty("stop_reason", out var sr) && sr.ValueKind == JsonValueKind.String
            ? sr.GetString()
            : null;

        if (stopReason == "refusal")
        {
            string? categorie = null;
            if (racine.TryGetProperty("stop_details", out var details) && details.ValueKind == JsonValueKind.Object
                && details.TryGetProperty("category", out var cat) && cat.ValueKind == JsonValueKind.String)
                categorie = cat.GetString();

            _log.LogWarning("Le modèle a refusé de répondre (catégorie : {Categorie}) : message de repli envoyé", categorie ?? "inconnue");
            return MessageRepli;
        }

        var texte = new StringBuilder();
        if (racine.TryGetProperty("content", out var contenu) && contenu.ValueKind == JsonValueKind.Array)
        {
            foreach (var bloc in contenu.EnumerateArray())
            {
                if (bloc.ValueKind == JsonValueKind.Object
                    && bloc.TryGetProperty("type", out var type) && type.ValueKind == JsonValueKind.String
                    && type.GetString() == "text"
                    && bloc.TryGetProperty("text", out var t) && t.ValueKind == JsonValueKind.String)
                {
                    texte.Append(t.GetString());
                }
            }
        }

        var reponse = texte.ToString().Trim();
        if (reponse.Length == 0)
        {
            _log.LogWarning("Réponse vide du modèle (stop_reason : {Stop}) : message de repli envoyé", stopReason ?? "inconnu");
            return MessageRepli;
        }

        if (stopReason == "max_tokens")
            _log.LogWarning("Réponse coupée : limite de {Max} tokens atteinte (Llm:MaxTokens)", _opt.MaxTokens);

        return reponse;
    }

    // Erreur attendue : { "type": "error", "error": { "type": "...", "message": "..." } }
    // Sinon, on garde le début du corps brut. Le corps d'une erreur ne contient pas la clé.
    private static string ExtraireMessageErreur(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("error", out var erreur) && erreur.ValueKind == JsonValueKind.Object
                && erreur.TryGetProperty("message", out var message) && message.ValueKind == JsonValueKind.String)
                return Raccourcir(message.GetString());
        }
        catch (JsonException)
        {
            // Pas du JSON : on retombe sur le texte brut.
        }
        return Raccourcir(json);
    }

    private static string Raccourcir(string? texte)
    {
        if (string.IsNullOrWhiteSpace(texte)) return "(sans détail)";
        texte = texte.Trim();
        return texte.Length <= 200 ? texte : texte[..200] + "…";
    }
}
