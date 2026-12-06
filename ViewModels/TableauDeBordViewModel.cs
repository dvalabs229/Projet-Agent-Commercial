using Agent24.Services;

namespace Agent24.ViewModels;

// Indisponible = wuzapi ne répond pas (ou pas à temps). NonConnecte = aucun numéro lié.
public enum EtatWhatsApp
{
    Indisponible,
    NonConnecte,
    Connecte
}

// Page d'accueil : état de l'agent, étapes de démarrage, chiffres du jour.
public class TableauDeBordViewModel
{
    public string NomCommerce { get; set; } = "";
    public EtatWhatsApp Whatsapp { get; set; } = EtatWhatsApp.Indisponible;
    public bool AgentConfigure { get; set; }
    public EtatAgent EtatAgent { get; set; } = EtatAgent.Inactif;

    public int MessagesRecusAujourdhui { get; set; }
    public int ReponsesAgentAujourdhui { get; set; }
    public int PourcentageQuota { get; set; }

    // Messages envoyés par heure sur les 24 dernières heures (de la plus ancienne à l'heure en cours).
    public List<BarreActivite> Barres { get; set; } = new();
    public int MaxBarre { get; set; } = 1;
    public bool AActivite24h => Barres.Any(b => b.Total > 0);

    // Derniers messages envoyés (agent, commerçant, message d'attente).
    public List<ActiviteRecente> Activites { get; set; } = new();

    public bool WhatsappLie => Whatsapp == EtatWhatsApp.Connecte;

    // Étapes de démarrage qui restent à faire (le compte est toujours créé).
    public int EtapesRestantes => (WhatsappLie ? 0 : 1) + (AgentConfigure ? 0 : 1);
}

// Une heure du graphique : messages envoyés par l'agent et par le commerçant.
public class BarreActivite
{
    public string Jour { get; set; } = "";       // « Aujourd’hui » ou « Hier »
    public string Plage { get; set; } = "";      // « 10 h à 11 h »
    public string? Etiquette { get; set; }       // texte de l'axe, si cette heure en a un
    public int Agent { get; set; }
    public int Responsable { get; set; }
    public bool Actuelle { get; set; }
    public int Total => Agent + Responsable;
}

public enum TypeActivite { Agent, Responsable, Attente }

// Une ligne de « Activité récente ».
public class ActiviteRecente
{
    public TypeActivite Type { get; set; }
    public string Client { get; set; } = "";
    public Guid ConversationId { get; set; }
    public string Heure { get; set; } = "";
}
