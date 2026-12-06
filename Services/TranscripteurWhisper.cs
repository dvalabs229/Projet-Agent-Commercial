using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace Agent24.Services;

// Appel de l'API de transcription compatible OpenAI : POST {BaseUrl}audio/transcriptions (multipart/form-data).
// L'adresse de base et le délai sont réglés dans Program.cs. Pour passer à OpenAI (whisper-1) :
// changer BaseUrl, Modele et la clé.
public class TranscripteurWhisper : ITranscripteur
{
    private readonly HttpClient _http;
    private readonly TranscriptionOptions _opt;

    public TranscripteurWhisper(HttpClient http, IOptions<TranscriptionOptions> opt)
    {
        _http = http;
        _opt = opt.Value;
    }

    public async Task<string> TranscrireAsync(byte[] audio, string mime, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_opt.ApiKey))
            throw new InvalidOperationException("La variable TRANSCRIPTION_API_KEY est absente.");

        // Type de contenu : le mime sans les paramètres (« audio/ogg; codecs=opus » -> « audio/ogg »).
        var mimeNu = (mime ?? "").Split(';')[0].Trim().ToLowerInvariant();
        if (mimeNu.Length == 0) mimeNu = "audio/ogg";

        using var corps = new MultipartFormDataContent();
        var fichier = new ByteArrayContent(audio);
        fichier.Headers.ContentType = new MediaTypeHeaderValue(mimeNu);
        corps.Add(fichier, "file", "vocal." + Extension(mimeNu));
        corps.Add(new StringContent(_opt.Modele), "model");
        corps.Add(new StringContent("json"), "response_format");
        corps.Add(new StringContent("0"), "temperature");

        using var req = new HttpRequestMessage(HttpMethod.Post, "audio/transcriptions") { Content = corps };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _opt.ApiKey);

        using var rep = await _http.SendAsync(req, ct);
        var json = await rep.Content.ReadAsStringAsync(ct);

        // Les messages d'erreur ne contiennent jamais la clé.
        if (!rep.IsSuccessStatusCode)
            throw new HttpRequestException($"L'API de transcription a répondu {(int)rep.StatusCode} : {ExtraireErreur(json)}", null, rep.StatusCode);

        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("text", out var texte) && texte.ValueKind == JsonValueKind.String
                    ? texte.GetString() ?? ""
                    : "";
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException("Réponse illisible de l'API de transcription.", ex);
        }
    }

    private static string Extension(string mime) => mime switch
    {
        "audio/opus" => "opus",
        "audio/mpeg" or "audio/mp3" => "mp3",
        "audio/mp4" or "audio/m4a" or "audio/x-m4a" or "audio/aac" => "m4a",
        "audio/wav" or "audio/x-wav" => "wav",
        "audio/webm" => "webm",
        _ => "ogg" // audio/ogg et valeur par défaut
    };

    // Erreur attendue : { "error": { "message": "..." } }. Sinon : « sans détail ».
    private static string ExtraireErreur(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("error", out var erreur) && erreur.ValueKind == JsonValueKind.Object
                && erreur.TryGetProperty("message", out var message) && message.ValueKind == JsonValueKind.String)
            {
                var texte = (message.GetString() ?? "").Trim();
                if (texte.Length > 0) return texte.Length <= 200 ? texte : texte[..200] + "…";
            }
        }
        catch (JsonException)
        {
            // Pas du JSON : pas de détail.
        }
        return "(sans détail)";
    }
}
