using Agent24.Models;

namespace Agent24.ViewModels;

// Une ligne de la liste des conversations.
public class ConversationResumeViewModel
{
    public Guid Id { get; set; }
    // Nom du client s'il est connu, sinon son numéro formaté (ou « Client sans nom »).
    public string NomAffichage { get; set; } = "";
    // Deux lettres du nom du client ; « # » s'il n'a pas de nom.
    public string Initiales { get; set; } = "";
    public string ApercuDernierMessage { get; set; } = "";
    // Aperçu précédé de « Vous : » (commerçant) ou « Agent : » ; sans préfixe pour un message du client.
    public string ApercuAvecAuteur { get; set; } = "";
    public DateTime DateDernierMessage { get; set; }
    // Heure du jour, « Hier », jour abrégé ou date courte.
    public string EtiquetteDate { get; set; } = "";
    public ModeConversation Mode { get; set; }
    // L'agent a passé la main et le commerçant n'a pas encore pris la conversation.
    public bool ATraiter { get; set; }
    // Conversation ouverte à droite.
    public bool Active { get; set; }
}
