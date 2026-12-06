using Agent24.Models;

namespace Agent24.Services;

public interface IServiceMessages
{
    /// <summary>
    /// Enregistre un message reçu d'un client, dans la conversation (commerceId, numeroClient), retrouvée ou créée.
    /// Retourne le message enregistré, ou null s'il existait déjà dans cette conversation (même IdExterne).
    /// "nomClient" (facultatif) est le nom d'affichage WhatsApp du client : il est enregistré
    /// à la création de la conversation et mis à jour s'il change. Null ou vide = on ne touche à rien.
    /// "numeroTelephone" (facultatif) est le vrai numéro du client (chiffres seuls), quand wuzapi le fournit
    /// pour un identifiant @lid. Même règle : null ou vide = on ne touche à rien.
    /// "typeContenu", "mediaChemin" (relatif), "mediaMime" et "dureeSecondes" décrivent un média (vocal, image, sticker).
    /// Comme tout message entrant, un vocal, une image ou un sticker est enregistré non traité : l'agent le reprend avec son lot.
    /// </summary>
    Task<Message?> EnregistrerEntrantAsync(
        Guid commerceId, string numeroClient, string? nomClient, string idExterne, string texte, DateTime dateMessage,
        CancellationToken ct = default, string? numeroTelephone = null,
        TypeContenu typeContenu = TypeContenu.Texte, string? mediaChemin = null, string? mediaMime = null, int? dureeSecondes = null);
}
