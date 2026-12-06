namespace Agent24.Services;

/// <summary>
/// Stockage des fichiers reçus des clients (vocaux, images, stickers), sur le disque. Enregistré en singleton.
/// Section "Medias" de appsettings.json : Dossier (relatif au dossier de l'application) et TailleMaxOctets.
/// Les chemins échangés avec le reste de l'application sont toujours RELATIFS : « {commerceId:N}/{guid:N}.{extension} » (Guid au format « N », sans tirets).
/// </summary>
public class StockageMedias
{
    private readonly string _racine;

    public StockageMedias(IConfiguration config, IHostEnvironment env)
    {
        var dossier = config["Medias:Dossier"];
        if (string.IsNullOrWhiteSpace(dossier)) dossier = "App_Data/medias";

        _racine = Path.GetFullPath(Path.Combine(env.ContentRootPath, dossier)).TrimEnd(Path.DirectorySeparatorChar);
        TailleMaxOctets = config.GetValue("Medias:TailleMaxOctets", 4_000_000);
    }

    // Un fichier plus gros n'est pas enregistré.
    public int TailleMaxOctets { get; }

    // Écrit le fichier et retourne son chemin relatif.
    public async Task<string> EnregistrerAsync(Guid commerceId, byte[] octets, string? mime, CancellationToken ct = default)
    {
        var relatif = $"{commerceId:N}/{Guid.NewGuid():N}.{Extension(mime)}";
        var complet = Resoudre(relatif)!; // chemin construit ici : toujours dans le dossier des médias

        Directory.CreateDirectory(Path.GetDirectoryName(complet)!);
        await File.WriteAllBytesAsync(complet, octets, ct);
        return relatif;
    }

    // Le fichier existe-t-il (et le chemin reste-t-il dans le dossier des médias) ?
    public bool Existe(string? cheminRelatif)
    {
        var complet = Resoudre(cheminRelatif);
        return complet is not null && File.Exists(complet);
    }

    // Flux du fichier, ou null s'il n'existe pas, s'il n'appartient pas au commerce (le chemin commence par « {commerceId:N}/ »)
    // ou si le chemin sort du dossier des médias. Une erreur de lecture donne aussi null : son message contiendrait le chemin complet.
    public Stream? Ouvrir(Guid commerceId, string? cheminRelatif)
    {
        if (cheminRelatif is null || !cheminRelatif.StartsWith($"{commerceId:N}/", StringComparison.Ordinal)) return null;

        var complet = Resoudre(cheminRelatif);
        if (complet is null || !File.Exists(complet)) return null;

        try { return new FileStream(complet, FileMode.Open, FileAccess.Read, FileShare.Read); }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    // Supprime le fichier (par exemple quand le message se révèle être un doublon). Ne lance jamais d'exception.
    public void Supprimer(string? cheminRelatif)
    {
        var complet = Resoudre(cheminRelatif);
        if (complet is null) return;

        try { File.Delete(complet); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    // Chemin complet, ou null si le chemin est vide, absolu, contient « .. » ou sort du dossier des médias.
    private string? Resoudre(string? cheminRelatif)
    {
        if (string.IsNullOrWhiteSpace(cheminRelatif) || Path.IsPathRooted(cheminRelatif)) return null;
        if (cheminRelatif.Split('/', '\\').Contains("..")) return null;

        try
        {
            var complet = Path.GetFullPath(Path.Combine(_racine, cheminRelatif));
            return complet.StartsWith(_racine + Path.DirectorySeparatorChar, StringComparison.Ordinal) ? complet : null;
        }
        catch (ArgumentException)
        {
            return null; // caractère invalide dans le chemin
        }
    }

    private static string Extension(string? mime) => (mime ?? "").Split(';')[0].Trim().ToLowerInvariant() switch
    {
        "audio/ogg" or "audio/opus" => "ogg",
        "image/jpeg" or "image/jpg" => "jpg",
        "image/png" => "png",
        "image/webp" => "webp",
        _ => "bin"
    };
}
