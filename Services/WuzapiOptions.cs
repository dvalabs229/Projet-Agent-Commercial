namespace Agent24.Services;

public class WuzapiOptions
{
    public string BaseUrl { get; set; } = "http://localhost:8080";
    // URL que wuzapi appelle (POST) pour chaque événement reçu.
    public string WebhookUrl { get; set; } = "";
    // Lu depuis la variable d'environnement WUZAPI_ADMIN_TOKEN (secret Codespaces).
    public string AdminToken { get; set; } = "";
    // Lu depuis la variable d'environnement WUZAPI_HMAC_KEY (secret Codespaces).
    // Sert à vérifier la signature x-hmac-signature des webhooks.
    public string HmacKey { get; set; } = "";
}
