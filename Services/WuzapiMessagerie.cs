using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Agent24.Models;
using Microsoft.Extensions.Options;

namespace Agent24.Services;

public class WuzapiMessagerie : IMessagerie
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    // Événements demandés à wuzapi : les messages, et l'état de la connexion WhatsApp (page Mon WhatsApp en temps réel).
    private static readonly string[] Evenements = { "Message", "Connected", "Disconnected", "PairSuccess", "LoggedOut", "QR" };

    private readonly HttpClient _http;
    private readonly WuzapiOptions _opt;
    private readonly ILogger<WuzapiMessagerie> _log;

    public WuzapiMessagerie(HttpClient http, IOptions<WuzapiOptions> opt, ILogger<WuzapiMessagerie> log)
    {
        _http = http;
        _opt = opt.Value;
        _log = log;
    }

    public async Task<StatutWhatsApp> ObtenirStatutAsync(Commerce commerce, CancellationToken ct = default)
    {
        var rep = await EnvoyerAsync(commerce, HttpMethod.Get, "/session/status", null, ct);
        rep.EnsureSuccessStatusCode();
        var donnees = await LireAsync<DonneesStatut>(rep, ct);
        return new StatutWhatsApp(donnees?.Connected ?? false, donnees?.LoggedIn ?? false, ExtraireNumero(donnees));
    }

    public async Task ConnecterAsync(Commerce commerce, CancellationToken ct = default)
    {
        await ConfigurerWebhookAsync(commerce, ct);
        await ConfigurerHmacAsync(commerce, ct);

        var rep = await EnvoyerAsync(commerce, HttpMethod.Post, "/session/connect",
            new { subscribe = Evenements, immediate = true }, ct);
        if (!rep.IsSuccessStatusCode)
            _log.LogWarning("wuzapi /session/connect a répondu {Code} (commerce {CommerceId})", (int)rep.StatusCode, commerce.Id);
    }

    public async Task ConfigurerWebhookAsync(Commerce commerce, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_opt.WebhookUrl))
        {
            _log.LogWarning("Wuzapi:WebhookUrl est vide : le webhook n'est pas configuré.");
            return;
        }

        // POST /webhook règle l'URL ET les événements : sans "events", wuzapi vide les abonnements.
        var rep = await EnvoyerAsync(commerce, HttpMethod.Post, "/webhook",
            new { webhookURL = _opt.WebhookUrl, events = Evenements }, ct);
        if (rep.IsSuccessStatusCode)
            _log.LogInformation("Webhook wuzapi défini sur {Url} (commerce {CommerceId})", _opt.WebhookUrl, commerce.Id);
        else
            _log.LogWarning("wuzapi /webhook a répondu {Code} (commerce {CommerceId})", (int)rep.StatusCode, commerce.Id);
    }

    public async Task ConfigurerHmacAsync(Commerce commerce, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_opt.HmacKey))
        {
            _log.LogWarning("La variable WUZAPI_HMAC_KEY est absente : la clé HMAC n'est pas configurée, wuzapi ne signera pas ses webhooks.");
            return;
        }

        // Sans clé HMAC propre à l'utilisateur, wuzapi n'envoie pas l'en-tête x-hmac-signature.
        var rep = await EnvoyerAsync(commerce, HttpMethod.Post, "/session/hmac/config", new { hmac_key = _opt.HmacKey }, ct);
        if (rep.IsSuccessStatusCode)
            _log.LogInformation("Clé HMAC configurée pour l'utilisateur wuzapi (commerce {CommerceId})", commerce.Id);
        else
            _log.LogWarning("wuzapi /session/hmac/config a répondu {Code} (commerce {CommerceId}) : {Extrait}",
                (int)rep.StatusCode, commerce.Id, await ExtraitReponseAsync(rep, ct));
    }

    public async Task<string?> ObtenirQrAsync(Commerce commerce, CancellationToken ct = default)
    {
        var rep = await EnvoyerAsync(commerce, HttpMethod.Get, "/session/qr", null, ct);
        if (!rep.IsSuccessStatusCode) return null;
        var donnees = await LireAsync<DonneesQr>(rep, ct);
        return string.IsNullOrEmpty(donnees?.QRCode) ? null : donnees.QRCode;
    }

    public async Task<string?> EnvoyerTexteAsync(Commerce commerce, string numero, string texte, CancellationToken ct = default)
    {
        // Phone : identifiant complet du chat (@lid ou @s.whatsapp.net) ou chiffres du numéro international.
        var rep = await EnvoyerAsync(commerce, HttpMethod.Post, "/chat/send/text", new { phone = numero, body = texte }, ct);
        rep.EnsureSuccessStatusCode();

        var donnees = await LireAsync<DonneesEnvoi>(rep, ct);
        return string.IsNullOrEmpty(donnees?.Id) ? null : donnees.Id;
    }

    public async Task MarquerLuAsync(Commerce commerce, string chat, IEnumerable<string> idsMessages, CancellationToken ct = default)
    {
        var ids = idsMessages.Where(i => !string.IsNullOrWhiteSpace(i)).ToList();
        if (ids.Count == 0) return;

        // POST /chat/markread. Le nom du champ du chat varie selon la version de wuzapi ("Chat" ou "ChatPhone") :
        // les deux sont envoyés, wuzapi ignore celui qu'il ne connaît pas.
        var corps = new Dictionary<string, object> { ["Id"] = ids, ["Chat"] = chat, ["ChatPhone"] = chat };
        await EnvoyerToleranteAsync(commerce, "/chat/markread", corps, ct);
    }

    public async Task IndiquerEcritureAsync(Commerce commerce, string chat, CancellationToken ct = default)
    {
        // POST /chat/presence : Phone = identifiant complet du chat, State = composing.
        var corps = new Dictionary<string, object> { ["Phone"] = chat, ["State"] = "composing" };
        await EnvoyerToleranteAsync(commerce, "/chat/presence", corps, ct);
    }

    // Appel dont l'échec ne doit jamais gêner la réponse : réponse d'erreur ou exception = avertissement, sans contenu.
    private async Task EnvoyerToleranteAsync(Commerce commerce, string chemin, object corps, CancellationToken ct)
    {
        try
        {
            var rep = await EnvoyerAsync(commerce, HttpMethod.Post, chemin, corps, ct);
            if (!rep.IsSuccessStatusCode)
                _log.LogWarning("wuzapi {Chemin} a répondu {Code} (commerce {CommerceId}) : {Extrait}",
                    chemin, (int)rep.StatusCode, commerce.Id, await ExtraitReponseAsync(rep, ct));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log.LogWarning("wuzapi {Chemin} impossible (commerce {CommerceId}) : {Erreur}", chemin, commerce.Id, ex.Message);
        }
    }

    public async Task<byte[]?> TelechargerMediaAsync(Commerce commerce, TypeContenu type, DemandeMedia demande, CancellationToken ct = default)
    {
        // wuzapi n'a pas de route pour les stickers : on les télécharge comme des images.
        var chemin = type == TypeContenu.Vocal ? "/chat/downloadaudio" : "/chat/downloadimage";

        // Noms de champs de la documentation wuzapi (API.md). Un dictionnaire garde la casse telle quelle.
        var corps = new Dictionary<string, object>();
        if (demande.Url is not null) corps["Url"] = demande.Url;
        if (demande.DirectPath is not null) corps["DirectPath"] = demande.DirectPath;
        if (demande.MediaKey is not null) corps["MediaKey"] = demande.MediaKey;
        if (demande.Mimetype is not null) corps["Mimetype"] = demande.Mimetype;
        if (demande.FileEncSha256 is not null) corps["FileEncSHA256"] = demande.FileEncSha256;
        if (demande.FileSha256 is not null) corps["FileSHA256"] = demande.FileSha256;
        if (demande.FileLength is not null) corps["FileLength"] = demande.FileLength.Value;

        var rep = await EnvoyerAsync(commerce, HttpMethod.Post, chemin, corps, ct);
        if (!rep.IsSuccessStatusCode)
        {
            _log.LogWarning("wuzapi {Chemin} a répondu {Code} (commerce {CommerceId}) : {Extrait}",
                chemin, (int)rep.StatusCode, commerce.Id, await ExtraitReponseAsync(rep, ct));
            return null;
        }

        // Réponse : { "code": 200, "data": { "Data": "data:audio/ogg;base64,..." }, "success": true }. Lecture tolérante.
        using var doc = await JsonDocument.ParseAsync(await rep.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        var donnees = Champ(doc.RootElement, "data");
        var fichier = donnees.ValueKind == JsonValueKind.String ? donnees : Champ(donnees, "data");
        var b64 = fichier.ValueKind == JsonValueKind.String ? fichier.GetString() : null;
        if (string.IsNullOrEmpty(b64))
        {
            _log.LogWarning("wuzapi {Chemin} a répondu 200 sans fichier (commerce {CommerceId})", chemin, commerce.Id);
            return null;
        }

        // Le préfixe « data:...;base64, » est retiré s'il est présent.
        var debut = b64.IndexOf("base64,", StringComparison.OrdinalIgnoreCase);
        if (debut >= 0) b64 = b64[(debut + 7)..];

        try
        {
            return Convert.FromBase64String(b64);
        }
        catch (FormatException)
        {
            _log.LogWarning("wuzapi {Chemin} a renvoyé un fichier illisible (commerce {CommerceId})", chemin, commerce.Id);
            return null;
        }
    }

    // La propriété demandée sans tenir compte de la casse, ou un JsonElement vide si elle est absente.
    private static JsonElement Champ(JsonElement parent, string nom)
    {
        if (parent.ValueKind != JsonValueKind.Object) return default;
        foreach (var p in parent.EnumerateObject())
            if (p.Name.Equals(nom, StringComparison.OrdinalIgnoreCase)) return p.Value;
        return default;
    }

    public async Task DeconnecterAsync(Commerce commerce, CancellationToken ct = default)
    {
        var rep = await EnvoyerAsync(commerce, HttpMethod.Post, "/session/logout", null, ct);
        if (!rep.IsSuccessStatusCode)
            _log.LogWarning("wuzapi /session/logout a répondu {Code} (commerce {CommerceId})", (int)rep.StatusCode, commerce.Id);
    }

    // Envoie avec le jeton de l'utilisateur wuzapi du commerce. Si wuzapi ne le connaît pas (401),
    // on crée l'utilisateur via l'API admin puis on réessaie une fois.
    private async Task<HttpResponseMessage> EnvoyerAsync(Commerce commerce, HttpMethod methode, string chemin, object? corps, CancellationToken ct)
    {
        var rep = await EnvoyerUneFoisAsync(commerce, methode, chemin, corps, ct);
        if (rep.StatusCode != HttpStatusCode.Unauthorized) return rep;

        await CreerUtilisateurAsync(commerce, ct);
        return await EnvoyerUneFoisAsync(commerce, methode, chemin, corps, ct);
    }

    private Task<HttpResponseMessage> EnvoyerUneFoisAsync(Commerce commerce, HttpMethod methode, string chemin, object? corps, CancellationToken ct)
    {
        var req = new HttpRequestMessage(methode, chemin);
        req.Headers.Add("token", ObtenirJeton(commerce));
        if (corps is not null) req.Content = JsonContent.Create(corps, options: Json);
        return _http.SendAsync(req, ct);
    }

    private async Task CreerUtilisateurAsync(Commerce commerce, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_opt.AdminToken))
            throw new InvalidOperationException("La variable WUZAPI_ADMIN_TOKEN est absente.");

        var jeton = ObtenirJeton(commerce);
        if (string.IsNullOrWhiteSpace(commerce.NomSessionWuzapi))
            throw new InvalidOperationException($"Le commerce {commerce.Id} n'a pas de nom de session wuzapi.");

        var req = new HttpRequestMessage(HttpMethod.Post, "/admin/users");
        req.Headers.TryAddWithoutValidation("Authorization", _opt.AdminToken);
        req.Content = JsonContent.Create(
            new { name = commerce.NomSessionWuzapi, token = jeton, webhook = _opt.WebhookUrl, events = string.Join(",", Evenements) }, options: Json);

        var rep = await _http.SendAsync(req, ct);
        rep.EnsureSuccessStatusCode();
        _log.LogInformation("Utilisateur wuzapi {Nom} créé", commerce.NomSessionWuzapi);
    }

    // Le jeton wuzapi du commerce. Un commerce sans session wuzapi ne peut pas appeler wuzapi.
    private static string ObtenirJeton(Commerce commerce)
    {
        if (string.IsNullOrWhiteSpace(commerce.TokenWuzapi))
            throw new InvalidOperationException($"Le commerce {commerce.Id} n'a pas de session wuzapi (TokenWuzapi vide).");
        return commerce.TokenWuzapi;
    }

    // Début du corps d'une réponse d'erreur, pour le journal. La clé HMAC en est retirée au cas où wuzapi la répéterait.
    private async Task<string> ExtraitReponseAsync(HttpResponseMessage rep, CancellationToken ct)
    {
        var texte = await rep.Content.ReadAsStringAsync(ct);
        if (!string.IsNullOrEmpty(_opt.HmacKey)) texte = texte.Replace(_opt.HmacKey, "***");
        texte = texte.Replace("\r", " ").Replace("\n", " ").Trim();
        return texte.Length <= 200 ? texte : texte[..200] + "…";
    }

    // Numéro lu dans le champ jid (ex. 22901020304:12@s.whatsapp.net) : chiffres avant « : » ou « @ ».
    // Lecture tolérante : casse du nom ignorée, null si le champ est absent ou vide.
    private static string? ExtraireNumero(DonneesStatut? donnees)
    {
        if (donnees?.Autres is null) return null;

        foreach (var (nom, valeur) in donnees.Autres)
        {
            if (!nom.Equals("jid", StringComparison.OrdinalIgnoreCase) || valeur.ValueKind != JsonValueKind.String) continue;

            var jid = valeur.GetString() ?? "";
            var fin = jid.IndexOfAny(new[] { ':', '@' });
            if (fin >= 0) jid = jid[..fin];

            var chiffres = new string(jid.Where(char.IsDigit).ToArray());
            return chiffres.Length > 0 ? chiffres : null;
        }
        return null;
    }

    private static async Task<T?> LireAsync<T>(HttpResponseMessage rep, CancellationToken ct)
    {
        var enveloppe = await rep.Content.ReadFromJsonAsync<Enveloppe<T>>(Json, ct);
        return enveloppe is null ? default : enveloppe.Data;
    }
}

// Forme des réponses wuzapi : { "code": 200, "data": { ... }, "success": true }
internal class Enveloppe<T>
{
    public T? Data { get; set; }
}

internal class DonneesStatut
{
    public bool Connected { get; set; }
    public bool LoggedIn { get; set; }

    // Les autres champs de la réponse (dont jid), lus ensuite sans tenir compte de la casse.
    [System.Text.Json.Serialization.JsonExtensionData]
    public Dictionary<string, JsonElement>? Autres { get; set; }
}

internal class DonneesQr
{
    public string? QRCode { get; set; }
}

internal class DonneesEnvoi
{
    public string? Id { get; set; }
}
