namespace Agent24.Services;

// Section "Medias" de appsettings.json : bucket privé compatible S3 (Supabase Storage aujourd'hui, Cloudflare R2 plus tard :
// seule la configuration change). Endpoint, Region et Bucket peuvent aussi venir des variables d'environnement
// Medias__Endpoint, Medias__Region et Medias__Bucket.
public class MediasOptions
{
    // Adresse de l'API S3, par exemple https://<référence-du-projet>.storage.supabase.co/storage/v1/s3
    public string Endpoint { get; set; } = "";
    // Région de signature indiquée par le fournisseur (réglages S3 de Supabase ; « auto » chez Cloudflare R2).
    public string Region { get; set; } = "";
    public string Bucket { get; set; } = "medias";
    // Un fichier plus gros n'est ni enregistré ni relu.
    public int TailleMaxOctets { get; set; } = 4_000_000;
    // Lus depuis les variables d'environnement MEDIAS_ACCESS_KEY et MEDIAS_SECRET_KEY (secrets Codespaces). Jamais journalisés.
    public string AccessKey { get; set; } = "";
    public string SecretKey { get; set; } = "";
}
