namespace Agent24.Services;

/// <summary>
/// Stockage des fichiers reçus des clients (vocaux, images, stickers). Entièrement asynchrone : aucun chemin disque n'est exposé.
/// Les clés échangées avec le reste de l'application sont toujours RELATIVES : « {commerceId:N}/{guid:N}.{extension} »
/// (Guid au format « N », sans tirets).
/// </summary>
public interface IStockageMedias
{
    // Un fichier plus gros n'est pas enregistré.
    int TailleMaxOctets { get; }

    /// <summary>
    /// Enregistre le fichier et retourne sa clé relative. Toute impossibilité d'écrire (stockage non configuré, réseau,
    /// refus du service, fichier trop gros) lève une IOException dont le message ne contient ni clé d'accès ni adresse.
    /// </summary>
    Task<string> EnregistrerAsync(Guid commerceId, byte[] octets, string? mime, CancellationToken ct = default);

    /// <summary>
    /// Contenu du fichier, entièrement lu en mémoire (flux positionné au début, qui permet les plages d'octets), ou null si :
    /// la clé est vide, absolue ou contient « .. » ; elle n'appartient pas au commerce (elle ne commence pas par « {commerceId:N}/ ») ;
    /// l'objet n'existe pas ; ou une autre erreur survient (elle est alors journalisée, sans clé d'accès ni URL signée).
    /// </summary>
    Task<Stream?> OuvrirAsync(Guid commerceId, string? cle, CancellationToken ct = default);

    /// <summary>
    /// Supprime le fichier (par exemple quand le message se révèle être un doublon). Ne lève jamais d'exception :
    /// un échec est seulement journalisé.
    /// </summary>
    Task SupprimerAsync(string? cle, CancellationToken ct = default);
}
