using Agent24.Models;

namespace Agent24.ViewModels;

public class DetailConversationViewModel
{
    public Guid Id { get; set; }
    // Nom du client s'il est connu, sinon son numéro formaté (ou « Client sans nom »).
    public string NomAffichage { get; set; } = "";
    // Numéro formaté ; vide s'il est inconnu (identifiant @lid).
    public string Numero { get; set; } = "";
    public string Initiales { get; set; } = "";
    public ModeConversation Mode { get; set; }
    // L'agent a passé la main et le commerçant n'a pas encore pris la conversation.
    public bool AttenteResponsable { get; set; }
    public List<MessageConversationViewModel> Messages { get; set; } = new();

    // La liste de gauche, avec cette conversation marquée Active.
    public List<ConversationResumeViewModel> Liste { get; set; } = new();

    // Formulaire d'envoi manuel (rempli à nouveau si l'envoi échoue).
    public EnvoiManuelViewModel Envoi { get; set; } = new();
}
