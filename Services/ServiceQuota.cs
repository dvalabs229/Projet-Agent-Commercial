using Agent24.Data;
using Agent24.Models;
using Microsoft.EntityFrameworkCore;

namespace Agent24.Services;

// Quota de messages gratuits : seules les vraies réponses de l'agent comptent.
public class ServiceQuota
{
    private readonly AppDbContext _db;

    public ServiceQuota(AppDbContext db, IConfiguration configuration)
    {
        _db = db;
        Limite = configuration.GetValue("Quota:MessagesGratuits", 100);
    }

    public int Limite { get; }

    // Messages sortants ni envoyés à la main ni d'attente, sur tout l'historique du commerce.
    public Task<int> CompterUtilisesAsync(Guid commerceId, CancellationToken ct = default) =>
        _db.Messages.CountAsync(m =>
            m.Conversation.CommerceId == commerceId
            && m.Sens == SensMessage.Sortant
            && !m.EnvoyeParCommercant
            && !m.EstMessageAttente, ct);
}
