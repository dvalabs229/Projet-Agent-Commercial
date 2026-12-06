using Agent24.Data;
using Agent24.Models;
using Microsoft.EntityFrameworkCore;

namespace Agent24.Services;

public class ServiceMessages : IServiceMessages
{
    // Un seul enregistrement à la fois : évite deux conversations créées en double quand un client
    // envoie deux messages presque en même temps (l'application tourne en un seul exemplaire).
    private static readonly SemaphoreSlim Verrou = new(1, 1);

    private readonly AppDbContext _db;
    private readonly NotificateurConversations _notificateur;

    public ServiceMessages(AppDbContext db, NotificateurConversations notificateur)
    {
        _db = db;
        _notificateur = notificateur;
    }

    public async Task<Message?> EnregistrerEntrantAsync(
        Guid commerceId, string numeroClient, string? nomClient, string idExterne, string texte, DateTime dateMessage,
        CancellationToken ct = default, string? numeroTelephone = null,
        TypeContenu typeContenu = TypeContenu.Texte, string? mediaChemin = null, string? mediaMime = null, int? dureeSecondes = null)
    {
        // PostgreSQL (timestamptz) refuse un DateTime dont Kind n'est pas Utc : on le garantit ici, une fois pour toutes.
        dateMessage = DatesUtc.EnUtc(dateMessage);

        numeroTelephone = string.IsNullOrWhiteSpace(numeroTelephone) ? null : numeroTelephone.Trim();

        // Un nom vide équivaut à "pas de nom" : il ne doit jamais effacer un nom déjà connu.
        nomClient = string.IsNullOrWhiteSpace(nomClient) ? null : nomClient.Trim();

        Message? enregistre = null;

        await Verrou.WaitAsync(ct);
        try
        {
            // 1. Conversation du client chez ce commerce.
            var conversation = await _db.Conversations.FirstOrDefaultAsync(
                c => c.CommerceId == commerceId && c.NumeroClient == numeroClient, ct);

            // 2. Doublon déjà connu dans cette conversation ? (Sans conversation, il ne peut pas y en avoir.)
            if (conversation is not null
                && await _db.Messages.AnyAsync(m => m.ConversationId == conversation.Id && m.IdExterne == idExterne, ct))
                return null;

            if (conversation is null)
            {
                conversation = new Conversation
                {
                    CommerceId = commerceId,
                    NumeroClient = numeroClient,
                    NomClient = nomClient,
                    NumeroTelephone = numeroTelephone,
                    DateDernierMessage = dateMessage
                };
                _db.Conversations.Add(conversation);
            }
            else
            {
                if (dateMessage > conversation.DateDernierMessage)
                    conversation.DateDernierMessage = dateMessage;

                // Le client a pu changer son nom WhatsApp : on garde le plus récent.
                if (nomClient is not null && conversation.NomClient != nomClient)
                    conversation.NomClient = nomClient;

                if (numeroTelephone is not null && conversation.NumeroTelephone != numeroTelephone)
                    conversation.NumeroTelephone = numeroTelephone;
            }

            // 3. Message : conversation et message sont enregistrés ensemble, ou pas du tout.
            var message = new Message
            {
                Conversation = conversation,
                IdExterne = idExterne,
                Sens = SensMessage.Entrant,
                Texte = texte,
                TypeContenu = typeContenu,
                MediaChemin = mediaChemin,
                MediaMime = mediaMime,
                DureeSecondes = dureeSecondes,
                DateMessage = dateMessage
                // Traite reste à false : vocal, image et sticker sont traités avec leur lot.
            };
            _db.Messages.Add(message);

            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                // Violation de l'index unique ? Alors une autre requête a enregistré ce message
                // entre-temps dans cette conversation : c'est un doublon. Sinon, c'est une vraie erreur : on la relance.
                _db.ChangeTracker.Clear();
                if (await _db.Messages.AnyAsync(m => m.IdExterne == idExterne
                        && m.Conversation.CommerceId == commerceId && m.Conversation.NumeroClient == numeroClient, ct))
                    return null;
                throw;
            }

            enregistre = message;
        }
        finally
        {
            Verrou.Release();
        }

        // Après l'enregistrement et hors du verrou : un nouveau message client (jamais un doublon).
        if (enregistre is not null)
            await _notificateur.ConversationMiseAJourAsync(commerceId, enregistre.ConversationId);
        return enregistre;
    }
}
