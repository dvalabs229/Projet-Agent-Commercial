namespace Agent24.Models;

public class Conversation
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid CommerceId { get; set; }
    public Commerce Commerce { get; set; } = null!;

    // Identifiant WhatsApp du client (par exemple 164613496782877@lid).
    public string NumeroClient { get; set; } = "";

    // Nom d'affichage WhatsApp du client (PushName du webhook), quand il est connu. Sert uniquement
    // à l'affichage : ne jamais l'utiliser pour envoyer un message (voir NumeroClient).
    public string? NomClient { get; set; }

    // Vrai numéro de téléphone du client (chiffres seuls, par exemple 22901020304), quand wuzapi le fournit.
    // Utile quand NumeroClient est un identifiant @lid, qui n'est pas un numéro. Affichage seulement.
    public string? NumeroTelephone { get; set; }

    public ModeConversation Mode { get; set; } = ModeConversation.Auto;
    // true = le client attend une réponse du responsable (le commerçant).
    public bool AttenteResponsable { get; set; }

    public DateTime DateDernierMessage { get; set; } = DateTime.UtcNow;

    public List<Message> Messages { get; set; } = new();
}
