using System.Net;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Options;

namespace Agent24.Services;

/// <summary>
/// Stockage des médias dans un bucket PRIVÉ via l'API compatible S3 (Supabase Storage ; Cloudflare R2 plus tard, en ne changeant
/// que la configuration). Enregistré en singleton. Section "Medias" de appsettings.json (Endpoint, Region, Bucket, TailleMaxOctets),
/// identifiants dans les variables d'environnement MEDIAS_ACCESS_KEY et MEDIAS_SECRET_KEY.
/// Si la configuration est incomplète, le constructeur journalise une erreur claire et ne plante pas : le site démarre,
/// seuls les médias sont indisponibles. Aucun appel réseau n'est fait avant la première lecture ou écriture.
/// </summary>
public class StockageMediasS3 : IStockageMedias, IDisposable
{
    private const int TailleMaxParDefaut = 4_000_000;

    private readonly AmazonS3Client? _client; // null = stockage non configuré
    private readonly string _bucket;
    private readonly ILogger<StockageMediasS3> _log;

    public StockageMediasS3(IOptions<MediasOptions> options, ILogger<StockageMediasS3> log)
    {
        _log = log;

        var o = options.Value;
        TailleMaxOctets = o.TailleMaxOctets > 0 ? o.TailleMaxOctets : TailleMaxParDefaut;
        _bucket = (o.Bucket ?? "").Trim();
        var endpoint = (o.Endpoint ?? "").Trim();
        var region = (o.Region ?? "").Trim();
        var accessKey = (o.AccessKey ?? "").Trim();
        var secretKey = (o.SecretKey ?? "").Trim();

        // Contrôle de la configuration : tout ce qui manque est listé en une seule erreur (jamais les valeurs).
        var problemes = new List<string>();
        Uri? adresse = null;
        if (endpoint.Length == 0)
            problemes.Add("Medias:Endpoint (variable Medias__Endpoint) est vide");
        else if (!Uri.TryCreate(endpoint, UriKind.Absolute, out adresse)
                 || (adresse.Scheme != Uri.UriSchemeHttps && adresse.Scheme != Uri.UriSchemeHttp))
            problemes.Add("Medias:Endpoint n'est pas une adresse http(s) valide");

        if (_bucket.Length == 0) problemes.Add("Medias:Bucket (variable Medias__Bucket) est vide");
        if (accessKey.Length == 0) problemes.Add("la variable d'environnement MEDIAS_ACCESS_KEY est absente");
        if (secretKey.Length == 0) problemes.Add("la variable d'environnement MEDIAS_SECRET_KEY est absente");

        if (problemes.Count > 0)
        {
            _log.LogError(
                "Stockage des médias NON configuré : {Problemes}. Le site fonctionne, mais les vocaux et images reçus ne seront ni enregistrés ni affichés.",
                string.Join(" ; ", problemes));
            return;
        }

        if (region.Length == 0)
            _log.LogWarning("Medias:Region (variable Medias__Region) est vide : la signature des requêtes risque d'être refusée par le service.");

        try
        {
            var config = new AmazonS3Config
            {
                ServiceURL = endpoint,
                ForcePathStyle = true, // https://<hôte>/<bucket>/<clé>, comme l'exigent Supabase et Cloudflare R2
                Timeout = TimeSpan.FromSeconds(20),
                MaxErrorRetry = 2,
                // Le SDK récent ajoute par défaut des sommes de contrôle (CRC) que les services « compatibles S3 » ne gèrent pas toujours :
                // on ne les envoie et ne les vérifie que lorsque l'opération les exige.
                RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
                ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED
            };
            if (region.Length > 0) config.AuthenticationRegion = region;

            _client = new AmazonS3Client(new BasicAWSCredentials(accessKey, secretKey), config);
            _log.LogInformation("Stockage des médias configuré : bucket {Bucket} sur {Hote} (aucun appel réseau au démarrage)",
                _bucket, adresse?.Host);
        }
        catch (Exception ex)
        {
            _log.LogError("Stockage des médias NON configuré : le client S3 n'a pas pu être créé ({Erreur}). Le site fonctionne sans les médias.",
                Decrire(ex));
        }
    }

    public int TailleMaxOctets { get; }

    public async Task<string> EnregistrerAsync(Guid commerceId, byte[] octets, string? mime, CancellationToken ct = default)
    {
        if (_client is null)
            throw new IOException("Stockage des médias non configuré (voir l'erreur journalisée au démarrage).");
        if (octets.Length > TailleMaxOctets)
            throw new IOException("Fichier trop volumineux pour le stockage des médias.");

        var cle = $"{commerceId:N}/{Guid.NewGuid():N}.{Extension(mime)}";

        try
        {
            using var contenu = new MemoryStream(octets, writable: false);
            var requete = new PutObjectRequest
            {
                BucketName = _bucket,
                Key = cle,
                InputStream = contenu,
                ContentType = TypeMime(mime)
            };
            await _client.PutObjectAsync(requete, ct);
            return cle;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // Journal : le type d'erreur et le code du service, jamais de clé d'accès ni d'adresse signée.
            var detail = Decrire(ex);
            _log.LogError("Écriture d'un média impossible dans le stockage : {Erreur}", detail);
            throw new IOException("Écriture dans le stockage des médias impossible (" + detail + ").");
        }
    }

    public async Task<Stream?> OuvrirAsync(Guid commerceId, string? cle, CancellationToken ct = default)
    {
        if (_client is null) return null;
        if (cle is null || !CleValide(cle) || !cle.StartsWith($"{commerceId:N}/", StringComparison.Ordinal)) return null;

        try
        {
            using var reponse = await _client.GetObjectAsync(new GetObjectRequest { BucketName = _bucket, Key = cle }, ct);

            // Le flux réseau n'est jamais rendu tel quel : il sert à File(..., enableRangeProcessing: true), qui a besoin
            // d'un flux positionnable. Le fichier est donc copié en mémoire (TailleMaxOctets au plus).
            var memoire = new MemoryStream();
            var tampon = new byte[81920];
            int lu;
            while ((lu = await reponse.ResponseStream.ReadAsync(tampon.AsMemory(), ct)) > 0)
            {
                if (memoire.Length + lu > TailleMaxOctets)
                {
                    _log.LogError("Lecture d'un média abandonnée : l'objet dépasse {Max} octets.", TailleMaxOctets);
                    return null;
                }
                memoire.Write(tampon, 0, lu);
            }

            memoire.Position = 0;
            return memoire;
        }
        catch (AmazonServiceException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null; // l'objet n'existe pas : cas normal, rien à journaliser
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            _log.LogError("Lecture d'un média impossible dans le stockage : {Erreur}", Decrire(ex));
            return null;
        }
    }

    public async Task SupprimerAsync(string? cle, CancellationToken ct = default)
    {
        if (_client is null || cle is null || !CleValide(cle)) return;

        try
        {
            await _client.DeleteObjectAsync(new DeleteObjectRequest { BucketName = _bucket, Key = cle }, ct);
        }
        catch (Exception ex)
        {
            // Ne lève jamais d'exception (même à l'arrêt de l'application) : au pire, l'objet reste en place.
            _log.LogWarning("Suppression d'un média impossible dans le stockage : {Erreur}", Decrire(ex));
        }
    }

    public void Dispose() => _client?.Dispose();

    // Clé acceptable : non vide, ni absolue, ni avec « .. », ni avec une barre oblique inverse ou un caractère de contrôle.
    // (L'appartenance au commerce est vérifiée à part, par le préfixe.)
    private static bool CleValide(string cle)
    {
        if (string.IsNullOrWhiteSpace(cle)) return false;
        if (cle.StartsWith('/') || cle.StartsWith('\\') || Path.IsPathRooted(cle)) return false; // chemin absolu
        if (cle.Length > 1 && cle[1] == ':') return false; // lecteur Windows (C:...)
        if (cle.Contains('\\') || cle.Any(char.IsControl)) return false;
        return !cle.Split('/').Contains("..");
    }

    // Texte d'une erreur pour le journal : jamais de clé d'accès ni d'adresse. Pour une réponse du service, son code et son message.
    private static string Decrire(Exception ex) => ex is AmazonServiceException s
        ? $"{ex.GetType().Name}, HTTP {(int)s.StatusCode}, code « {s.ErrorCode} » : {s.Message}"
        : ex.GetType().Name + (ex.InnerException is null ? "" : " (" + ex.InnerException.GetType().Name + ")");

    private static string TypeMime(string? mime)
    {
        var nu = (mime ?? "").Split(';')[0].Trim().ToLowerInvariant();
        return nu.Length == 0 ? "application/octet-stream" : nu;
    }

    // Même table d'extensions que l'ancien stockage sur disque.
    private static string Extension(string? mime) => (mime ?? "").Split(';')[0].Trim().ToLowerInvariant() switch
    {
        "audio/ogg" or "audio/opus" => "ogg",
        "image/jpeg" or "image/jpg" => "jpg",
        "image/png" => "png",
        "image/webp" => "webp",
        _ => "bin"
    };
}
