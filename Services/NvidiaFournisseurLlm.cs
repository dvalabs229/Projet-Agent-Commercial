using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace Agent24.Services;

// Pour le développement : API gratuite de build.nvidia.com, compatible avec le format "OpenAI"
// (POST https://integrate.api.nvidia.com/v1/chat/completions, clé en "Bearer").
// L'adresse de base et le délai sont réglés dans Program.cs.
public class NvidiaFournisseurLlm : IFournisseurLlm
{
    private const string MessageRepli =
        "Désolé, je n'arrive pas à répondre pour le moment. Le commerçant vous écrira bientôt. / Sorry, I can't reply right now. The shop owner will write to you soon.";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _http;
    private readonly LlmOptions _opt;
    private readonly ILogger<NvidiaFournisseurLlm> _log;

    public NvidiaFournisseurLlm(HttpClient http, IOptions<LlmOptions> opt, ILogger<NvidiaFournisseurLlm> log)
    {
        _http = http;
        _opt = opt.Value;
        _log = log;
    }

    public async Task<string> RepondreAsync(string promptSysteme, IReadOnlyList<MessageLlm> messages, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_opt.NvidiaApiKey))
            throw new InvalidOperationException("La variable NVIDIA_API_KEY est absente.");

        // Format OpenAI : le prompt système est le premier message, avec le rôle "system".
        var tous = new List<object> { new { role = "system", content = promptSysteme } };
        tous.AddRange(messages.Select(m => new { role = m.Role, content = ContenuMessage(m) }));

        var corps = new
        {
            model = _opt.NvidiaModele,
            messages = tous,
            max_tokens = _opt.MaxTokens,
            // Modèle "raisonneur" : on coupe la réflexion pour des réponses rapides et courtes.
            chat_template_kwargs = new { enable_thinking = false }
        };

        using var req = new HttpRequestMessage(HttpMethod.Post, "chat/completions")
        {
            Content = JsonContent.Create(corps, options: Json)
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _opt.NvidiaApiKey);

        using var rep = await _http.SendAsync(req, ct);
        var json = await rep.Content.ReadAsStringAsync(ct);

        if (!rep.IsSuccessStatusCode)
        {
            var extrait = ExtraireMessageErreur(json);
            _log.LogError("API Nvidia : erreur HTTP {Code} : {Extrait}", (int)rep.StatusCode, extrait);
            var indice = (int)rep.StatusCode is 401 or 403
                ? " (vérifiez NVIDIA_API_KEY et l'accès aux « Public API Endpoints » de votre compte build.nvidia.com)"
                : "";
            throw new HttpRequestException(
                $"L'API Nvidia a répondu {(int)rep.StatusCode} : {extrait}{indice}", null, rep.StatusCode);
        }

        try
        {
            return LireReponse(json);
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException("Réponse illisible de l'API Nvidia.", ex);
        }
    }

    // Sans image : le texte seul. Avec images : des blocs "image_url" (URL de données), puis le bloc texte.
    private static object ContenuMessage(MessageLlm m)
    {
        if (m.Images is null || m.Images.Count == 0) return m.Texte;

        var blocs = new List<object>();
        foreach (var image in m.Images)
            blocs.Add(new { type = "image_url", image_url = new { url = $"data:{image.TypeMime};base64,{image.DonneesBase64}" } });
        blocs.Add(new { type = "text", text = m.Texte });
        return blocs;
    }

    // Réponse attendue : { "choices": [ { "message": { "content": "..." }, "finish_reason": "stop" } ] }
    // Le raisonnement éventuel est dans "reasoning_content", séparé : on ne lit que "content".
    private string LireReponse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var racine = doc.RootElement;
        if (racine.ValueKind != JsonValueKind.Object)
            throw new InvalidOperationException("Réponse inattendue de l'API Nvidia.");

        if (!racine.TryGetProperty("choices", out var choix) || choix.ValueKind != JsonValueKind.Array
            || choix.GetArrayLength() == 0 || choix[0].ValueKind != JsonValueKind.Object)
        {
            _log.LogWarning("Réponse Nvidia sans choix : message de repli envoyé");
            return MessageRepli;
        }

        var premier = choix[0];
        var fin = premier.TryGetProperty("finish_reason", out var f) && f.ValueKind == JsonValueKind.String
            ? f.GetString()
            : null;

        string? texte = null;
        if (premier.TryGetProperty("message", out var message) && message.ValueKind == JsonValueKind.Object
            && message.TryGetProperty("content", out var contenu) && contenu.ValueKind == JsonValueKind.String)
            texte = contenu.GetString();

        // Par prudence : si une balise de réflexion est restée dans le texte, on ne garde que ce qui suit.
        if (texte is not null && texte.Contains("</think>"))
            texte = texte[(texte.LastIndexOf("</think>", StringComparison.Ordinal) + "</think>".Length)..];

        texte = texte?.Trim();

        if (fin == "content_filter")
        {
            _log.LogWarning("Réponse Nvidia filtrée (finish_reason : content_filter) : message de repli envoyé");
            return MessageRepli;
        }

        if (string.IsNullOrEmpty(texte))
        {
            _log.LogWarning("Réponse vide du modèle (finish_reason : {Fin}) : message de repli envoyé", fin ?? "inconnu");
            return MessageRepli;
        }

        if (fin == "length")
            _log.LogWarning("Réponse coupée : limite de {Max} tokens atteinte (Llm:MaxTokens)", _opt.MaxTokens);

        return texte;
    }

    // Erreurs possibles : { "error": { "message": "..." } } (format OpenAI)
    // ou { "status": 403, "title": "Forbidden", "detail": "..." } (format NVIDIA). Sinon, le début du corps brut.
    private static string ExtraireMessageErreur(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var racine = doc.RootElement;
            if (racine.ValueKind == JsonValueKind.Object)
            {
                if (racine.TryGetProperty("error", out var erreur) && erreur.ValueKind == JsonValueKind.Object
                    && erreur.TryGetProperty("message", out var message) && message.ValueKind == JsonValueKind.String)
                    return Raccourcir(message.GetString());

                if (racine.TryGetProperty("detail", out var detail) && detail.ValueKind == JsonValueKind.String)
                    return Raccourcir(detail.GetString());

                if (racine.TryGetProperty("title", out var titre) && titre.ValueKind == JsonValueKind.String)
                    return Raccourcir(titre.GetString());
            }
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
