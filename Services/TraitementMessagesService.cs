using Agent24.Data;
using Agent24.Models;
using Microsoft.EntityFrameworkCore;

namespace Agent24.Services;

// Lit la file des messages et confie chaque conversation au planificateur de rafales.
// Ce service ne traite rien lui-même : voir PlanificateurRafales (quand) et TraitementLot (comment).
public class TraitementMessagesService : BackgroundService
{
    private readonly FileMessages _file;
    private readonly IServiceScopeFactory _scopes;
    private readonly PlanificateurRafales _planificateur;
    private readonly ILogger<TraitementMessagesService> _log;

    public TraitementMessagesService(
        FileMessages file, IServiceScopeFactory scopes, PlanificateurRafales planificateur,
        ILogger<TraitementMessagesService> log)
    {
        _file = file;
        _scopes = scopes;
        _planificateur = planificateur;
        _log = log;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            // La file est en mémoire : au démarrage, on y remet ce qui n'a pas été traité.
            await ReenfilerNonTraitesAsync(stoppingToken);

            await foreach (var idMessage in _file.LireAsync(stoppingToken))
            {
                try
                {
                    using var scope = _scopes.CreateScope();
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                    var conversationId = await db.Messages
                        .Where(m => m.Id == idMessage)
                        .Select(m => (Guid?)m.ConversationId)
                        .FirstOrDefaultAsync(stoppingToken);

                    if (conversationId is null)
                        _log.LogWarning("Message {Id} introuvable en base : ignoré", idMessage);
                    else
                        _planificateur.Planifier(conversationId.Value, stoppingToken); // non bloquant
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // Une erreur sur un message ne doit jamais arrêter le service.
                    // Le message reste non traité en base : il sera repris au prochain démarrage.
                    _log.LogError(ex, "Impossible de planifier le message {Id}", idMessage);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Arrêt normal de l'application.
        }
    }

    // Du plus ancien au plus récent (date, puis ordre d'insertion : Position), pour que les réponses partent dans l'ordre des questions.
    private async Task ReenfilerNonTraitesAsync(CancellationToken ct)
    {
        try
        {
            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var ids = await db.Messages
                .Where(m => m.Sens == SensMessage.Entrant && !m.Traite)
                .OrderBy(m => m.DateMessage).ThenBy(m => m.Position)
                .Select(m => m.Id)
                .ToListAsync(ct);

            foreach (var id in ids) _file.Enfiler(id);

            _log.LogInformation("{Nombre} message(s) non traité(s) ré-enfilé(s) au démarrage", ids.Count);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log.LogError(ex, "Impossible de ré-enfiler les messages non traités au démarrage");
        }
    }
}
