namespace Agent24.Services;

public interface ITranscripteur
{
    /// <summary>
    /// Transcrit un fichier audio (la langue est détectée automatiquement). Retourne le texte, vide si rien n'est compris.
    /// Lève une exception si l'appel échoue (réseau, clé, erreur HTTP).
    /// </summary>
    Task<string> TranscrireAsync(byte[] audio, string mime, CancellationToken ct);
}
