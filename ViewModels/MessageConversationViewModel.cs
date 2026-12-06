using Agent24.Models;

namespace Agent24.ViewModels;

public enum AuteurMessage
{
    Client,
    Agent,
    Commercant
}

// Une bulle du fil de discussion.
public class MessageConversationViewModel
{
    // Identifiant du message : sert à demander son fichier (Conversations/Media/{id}).
    public Guid Id { get; set; }
    public string Texte { get; set; } = "";

    public TypeContenu TypeContenu { get; set; }
    public int? DureeSecondes { get; set; }

    // true = le message a un fichier, et ce fichier est présent sur le disque.
    public bool AMedia { get; set; }

    // Le message a été pris en charge par l'agent (sert à « Transcription indisponible » pour un vocal).
    public bool Traite { get; set; }
    public DateTime DateMessage { get; set; }

    // true = envoyé par l'agent ou le commerçant (bulle à droite), false = envoyé par le client (bulle à gauche).
    public bool Sortant { get; set; }

    // Client, Agent (réponse automatique, message d'attente compris) ou Commercant (envoi manuel).
    public AuteurMessage Auteur { get; set; }

    // Jour affiché dans le séparateur, en heure locale : « Aujourd’hui », « Hier » ou « jeudi 3 décembre ».
    public string Jour { get; set; } = "";
}
