using Agent24.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace Agent24.Services;

// Prévient les navigateurs du commerce qu'une conversation ou l'état WhatsApp a changé.
// Singleton : IHubContext l'est aussi, donc il s'utilise partout (contrôleurs, service d'arrière-plan).
// Une panne de SignalR ne doit jamais empêcher le traitement d'un message : toute erreur est journalisée.
public class NotificateurConversations
{
    private readonly IHubContext<ConversationsHub> _hub;
    private readonly ILogger<NotificateurConversations> _log;

    public NotificateurConversations(IHubContext<ConversationsHub> hub, ILogger<NotificateurConversations> log)
    {
        _hub = hub;
        _log = log;
    }

    // Événement « ConversationMiseAJour » avec l'id (Guid) de la conversation.
    public async Task ConversationMiseAJourAsync(Guid commerceId, Guid conversationId)
    {
        try
        {
            await _hub.Clients.Group(ConversationsHub.NomGroupe(commerceId)).SendAsync("ConversationMiseAJour", conversationId);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Notification SignalR impossible (commerce {CommerceId}, conversation {ConversationId})", commerceId, conversationId);
        }
    }

    // Événement « WhatsappMisAJour » : connexion, déconnexion, pause de l'agent ou QR code renouvelé.
    public async Task WhatsappMisAJourAsync(Guid commerceId)
    {
        try
        {
            await _hub.Clients.Group(ConversationsHub.NomGroupe(commerceId)).SendAsync("WhatsappMisAJour");
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Notification SignalR impossible (commerce {CommerceId}, état WhatsApp)", commerceId);
        }
    }
}
