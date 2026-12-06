namespace Agent24.Services;

// Regroupe les rafales de messages : une seule tâche par conversation, qui attend un moment de silence
// puis traite d'un coup tous les messages en attente (voir TraitementLot). Enregistré en singleton.
// Une conversation présente dans le dictionnaire = un traitement est en cours pour elle.
public class PlanificateurRafales
{
    private class Etat
    {
        public DateTime Dernier;        // arrivée du dernier message
        public DateTime? Premier;       // arrivée du premier message du lot en attente
        public long Version;            // +1 à chaque message planifié : détecte un message arrivé pendant un traitement
    }

    private readonly Dictionary<Guid, Etat> _etats = new();
    private readonly object _verrou = new();

    private readonly TraitementLot _lot;
    private readonly ILogger<PlanificateurRafales> _log;
    private readonly TimeSpan _fenetre;
    private readonly TimeSpan _attenteMaximale;

    public PlanificateurRafales(TraitementLot lot, IConfiguration config, ILogger<PlanificateurRafales> log)
    {
        _lot = lot;
        _log = log;
        _fenetre = TimeSpan.FromSeconds(Math.Max(0, config.GetValue("Rafales:FenetreSecondes", 5)));
        _attenteMaximale = TimeSpan.FromSeconds(Math.Max(0, config.GetValue("Rafales:AttenteMaximaleSecondes", 20)));
    }

    // Non bloquant : note l'arrivée d'un message et lance la tâche de la conversation si elle n'existe pas déjà.
    public void Planifier(Guid conversationId, CancellationToken ct)
    {
        bool lancer = false;
        lock (_verrou)
        {
            var maintenant = DateTime.UtcNow;
            if (!_etats.TryGetValue(conversationId, out var etat))
            {
                etat = new Etat();
                _etats[conversationId] = etat;
                lancer = true;
            }
            etat.Dernier = maintenant;
            etat.Premier ??= maintenant;
            etat.Version++;
        }

        if (lancer)
            _ = Task.Run(() => TacheConversationAsync(conversationId, ct), CancellationToken.None);
    }

    // Tâche d'une conversation : attendre le silence, traiter le lot, recommencer si un message est arrivé entre-temps.
    private async Task TacheConversationAsync(Guid conversationId, CancellationToken ct)
    {
        var termine = false;
        try
        {
            while (!ct.IsCancellationRequested)
            {
                // (a) Silence de FenetreSecondes, ou AttenteMaximaleSecondes depuis le premier message du lot.
                while (true)
                {
                    TimeSpan reste;
                    lock (_verrou)
                    {
                        var etat = _etats[conversationId];
                        var maintenant = DateTime.UtcNow;
                        etat.Premier ??= maintenant;
                        var silence = etat.Dernier + _fenetre - maintenant;
                        var maximum = etat.Premier.Value + _attenteMaximale - maintenant;
                        reste = silence < maximum ? silence : maximum;
                    }
                    if (reste <= TimeSpan.Zero) break;
                    await Task.Delay(reste, ct);
                }

                // (b) On note la version AVANT de charger le lot : tout message planifié après sera vu en (d).
                long version;
                lock (_verrou)
                {
                    var etat = _etats[conversationId];
                    version = etat.Version;
                    etat.Premier = null; // le prochain message ouvrira un nouveau lot
                }

                // (c) Traitement du lot (ne lance pas d'exception, sauf l'arrêt de l'application).
                var nouvelEssaiPlanifie = await _lot.TraiterAsync(conversationId, ct);

                // (d) Fin atomique : si un message est arrivé pendant le traitement, on recommence ;
                // sinon on retire la conversation du dictionnaire. Après un échec, la tâche s'arrête :
                // le nouvel essai replanifiera la conversation après son délai.
                lock (_verrou)
                {
                    var etat = _etats[conversationId];
                    if (nouvelEssaiPlanifie || etat.Version == version)
                    {
                        _etats.Remove(conversationId);
                        termine = true;
                        return;
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Arrêt normal de l'application : les messages non traités seront ré-enfilés au démarrage.
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Erreur inattendue dans la tâche de la conversation {ConversationId}", conversationId);
        }
        finally
        {
            // Quoi qu'il arrive, la conversation ne doit pas rester bloquée « en cours ».
            if (!termine)
            {
                lock (_verrou) _etats.Remove(conversationId);
            }
        }
    }
}
