namespace Agent24.Models;

public class Message
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    // Colonne INTERNE, générée par la base (identité auto-incrémentée) : ordre d'insertion des messages.
    // Elle remplace Id pour tout ce qui dépend de l'ordre. Jamais exposée (ni URL, ni view model, ni JS).
    public long Position { get; set; }

    public Guid ConversationId { get; set; }
    public Conversation Conversation { get; set; } = null!;

    // Identifiant du message chez WhatsApp (unique dans la conversation, sert à éviter les doublons).
    // Pas unique entre conversations : un même message, envoyé d'un commerce à un autre, a le même identifiant chez les deux.
    public string? IdExterne { get; set; }

    public SensMessage Sens { get; set; }
    // Ce que l'agent lit : texte du client, légende d'une image, plus tard transcription d'un vocal.
    public string Texte { get; set; } = "";

    // Nature du contenu (les messages existants sont du texte).
    public TypeContenu TypeContenu { get; set; } = TypeContenu.Texte;

    // Fichier joint : chemin RELATIF dans le dossier des médias (jamais un chemin absolu), type MIME, durée d'un vocal.
    public string? MediaChemin { get; set; }
    public string? MediaMime { get; set; }
    public int? DureeSecondes { get; set; }
    public DateTime DateMessage { get; set; } = DateTime.UtcNow;

    public bool Traite { get; set; } = false;
    public int NombreEssais { get; set; } = 0;

    // true = message envoyé à la main par le commerçant ; false = message du client ou réponse de l'agent.
    public bool EnvoyeParCommercant { get; set; }

    // true = message d'attente automatique envoyé quand l'agent passe la main au commerçant.
    public bool EstMessageAttente { get; set; }
}
