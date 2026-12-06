using Agent24.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace Agent24.Hubs;

// Temps réel : le serveur envoie, le navigateur écoute. Aucune méthode n'est appelable par le navigateur.
// [Authorize] est nécessaire : le filtre global des contrôleurs ne protège pas les hubs.
[Authorize]
public class ConversationsHub : Hub
{
    private readonly AppDbContext _db;

    public ConversationsHub(AppDbContext db)
    {
        _db = db;
    }

    public static string NomGroupe(Guid commerceId) => $"commerce-{commerceId:N}";

    // Chaque connexion rejoint le groupe de SON commerce, retrouvé en base à partir du compte connecté
    // (jamais un identifiant envoyé par le navigateur).
    public override async Task OnConnectedAsync()
    {
        // UserIdentifier est une chaîne : le compte a un Guid pour identifiant. Une valeur invalide est rejetée.
        Guid? commerceId = null;
        if (Guid.TryParse(Context.UserIdentifier, out var idUtilisateur))
        {
            commerceId = await _db.Users
                .Where(u => u.Id == idUtilisateur)
                .Select(u => (Guid?)u.CommerceId)
                .FirstOrDefaultAsync(Context.ConnectionAborted);
        }

        if (commerceId is null || commerceId == Guid.Empty)
        {
            Context.Abort();
            return;
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, NomGroupe(commerceId.Value));
        await base.OnConnectedAsync();
    }
}
