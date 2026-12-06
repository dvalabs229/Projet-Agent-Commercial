using System.Diagnostics;
using Agent24.Data;
using Agent24.Models;
using Agent24.Services;
using Agent24.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Agent24.Controllers;

public class HomeController : Controller
{
    // Au-delà, l'accueil affiche « indisponible » plutôt que de faire attendre la page.
    private static readonly TimeSpan DelaiStatutWhatsApp = TimeSpan.FromSeconds(3);

    private readonly AppDbContext _db;
    private readonly IMessagerie _messagerie;
    private readonly ICommerceCourant _commerceCourant;
    private readonly ConvertisseurHeure _heure;
    private readonly ServiceQuota _quota;
    private readonly ILogger<HomeController> _log;

    public HomeController(
        AppDbContext db, IMessagerie messagerie, ICommerceCourant commerceCourant, ConvertisseurHeure heure, ServiceQuota quota, ILogger<HomeController> log)
    {
        _db = db;
        _messagerie = messagerie;
        _commerceCourant = commerceCourant;
        _heure = heure;
        _quota = quota;
        _log = log;
    }

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        return View(await ChargerAsync(ct));
    }

    // Le contenu de la page seul (HTML rendu par Razor) : le navigateur le recharge sans recharger la page.
    [HttpGet]
    public async Task<IActionResult> Contenu(CancellationToken ct)
    {
        return PartialView("_ContenuAccueil", await ChargerAsync(ct));
    }

    private async Task<TableauDeBordViewModel> ChargerAsync(CancellationToken ct)
    {
        var commerce = await _commerceCourant.ObtenirCommerceAsync(ct);
        var whatsapp = await ObtenirEtatWhatsAppAsync(ct);

        var vm = new TableauDeBordViewModel
        {
            NomCommerce = commerce.Nom,
            Whatsapp = whatsapp,
            AgentConfigure = !string.IsNullOrWhiteSpace(commerce.FicheCommerce)
        };

        // « Aujourd'hui » = depuis minuit dans le fuseau du commerçant (les dates de la base sont en UTC).
        var debutJourUtc = _heure.DebutJourUtc();
        vm.MessagesRecusAujourdhui = await _db.Messages
            .CountAsync(m => m.Conversation.CommerceId == commerce.Id
                && m.Sens == SensMessage.Entrant
                && m.DateMessage >= debutJourUtc, ct);

        // Seules les vraies réponses de l'agent : ni les messages du commerçant, ni les messages d'attente.
        vm.ReponsesAgentAujourdhui = await _db.Messages
            .CountAsync(m => m.Conversation.CommerceId == commerce.Id
                && m.Sens == SensMessage.Sortant
                && !m.EnvoyeParCommercant
                && !m.EstMessageAttente
                && m.DateMessage >= debutJourUtc, ct);

        // Quota : réponses de l'agent sur tout l'historique, par rapport à la limite.
        var utilises = await _quota.CompterUtilisesAsync(commerce.Id, ct);
        var limite = _quota.Limite;
        vm.PourcentageQuota = limite <= 0 ? 100 : Math.Min(100, (int)Math.Round(100.0 * utilises / limite));
        vm.EtatAgent = CalculEtatAgent.Calculer(vm.WhatsappLie, commerce.AgentEnPause, utilises, limite);

        // Graphique : 24 heures, de l'heure en cours moins 23 h jusqu'à l'heure en cours (fuseau du commerçant).
        var maintenantLocal = _heure.Locale(DateTime.UtcNow);
        var heureCourante = DebutHeure(maintenantLocal);
        var premiere = heureCourante.AddHours(-23);

        var envoyes = await _db.Messages
            .Where(m => m.Conversation.CommerceId == commerce.Id
                && m.Sens == SensMessage.Sortant
                && !m.EstMessageAttente
                && m.DateMessage >= DateTime.UtcNow.AddHours(-26))
            .Select(m => new { m.DateMessage, m.EnvoyeParCommercant })
            .ToListAsync(ct);

        for (var i = 0; i < 24; i++)
        {
            var debut = premiere.AddHours(i);
            var aujourdhui = debut.Date == heureCourante.Date;
            var heure = debut.Hour.ToString("00") + " h";
            vm.Barres.Add(new BarreActivite
            {
                Jour = aujourdhui ? "Aujourd’hui" : "Hier",
                Plage = $"{debut.Hour} h à {(debut.Hour + 1) % 24} h",
                Actuelle = i == 23,
                Etiquette = i == 23 ? "Maintenant" : i % 6 == 0 ? (i == 0 && !aujourdhui ? "Hier " + heure : heure) : null
            });
        }
        foreach (var m in envoyes)
        {
            var index = (int)(DebutHeure(_heure.Locale(m.DateMessage)) - premiere).TotalHours;
            if (index < 0 || index > 23) continue;
            if (m.EnvoyeParCommercant) vm.Barres[index].Responsable++;
            else vm.Barres[index].Agent++;
        }
        vm.MaxBarre = Math.Max(1, vm.Barres.Max(b => b.Total));

        // Activité récente : les 3 derniers messages envoyés.
        var recents = await _db.Messages
            .Where(m => m.Conversation.CommerceId == commerce.Id && m.Sens == SensMessage.Sortant)
            .OrderByDescending(m => m.DateMessage).ThenByDescending(m => m.Position)
            .Take(3)
            .Select(m => new
            {
                m.DateMessage, m.EnvoyeParCommercant, m.EstMessageAttente,
                m.ConversationId, m.Conversation.NomClient, m.Conversation.NumeroClient
            })
            .ToListAsync(ct);

        vm.Activites = recents.Select(m => new ActiviteRecente
        {
            Type = m.EstMessageAttente ? TypeActivite.Attente
                : m.EnvoyeParCommercant ? TypeActivite.Responsable
                : TypeActivite.Agent,
            Client = NomAffichage(m.NomClient, m.NumeroClient),
            ConversationId = m.ConversationId,
            Heure = TexteHeure(_heure.Locale(m.DateMessage), maintenantLocal)
        }).ToList();

        return vm;
    }

    // Début de l'heure (minutes et secondes à zéro).
    private static DateTime DebutHeure(DateTime d) => new(d.Year, d.Month, d.Day, d.Hour, 0, 0);

    // « 14:09 » aujourd'hui, « Hier 14:09 » hier, sinon « 03/12 14:09 ».
    private static string TexteHeure(DateTime date, DateTime maintenant)
    {
        if (date.Date == maintenant.Date) return date.ToString("HH:mm");
        if (date.Date == maintenant.Date.AddDays(-1)) return "Hier " + date.ToString("HH:mm");
        return date.ToString("dd/MM HH:mm");
    }

    // Nom du client s'il est connu, sinon son identifiant WhatsApp sans le suffixe (comme la liste des conversations).
    private static string NomAffichage(string? nomClient, string numeroClient)
    {
        if (!string.IsNullOrWhiteSpace(nomClient)) return nomClient.Trim();

        var arobase = numeroClient.IndexOf('@');
        return arobase > 0 ? numeroClient[..arobase] : numeroClient;
    }

    // Page d'erreur : accessible sans connexion (une erreur peut survenir avant toute connexion).
    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }

    // Jamais d'exception ici : si wuzapi est injoignable, lent ou répond de travers, la page s'affiche quand même.
    private async Task<EtatWhatsApp> ObtenirEtatWhatsAppAsync(CancellationToken ct)
    {
        using var delai = CancellationTokenSource.CreateLinkedTokenSource(ct);
        delai.CancelAfter(DelaiStatutWhatsApp);

        try
        {
            var commerce = await _commerceCourant.ObtenirCommerceAsync(delai.Token);
            var statut = await _messagerie.ObtenirStatutAsync(commerce, delai.Token);
            return statut.Lie ? EtatWhatsApp.Connecte : EtatWhatsApp.NonConnecte;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            _log.LogWarning(ex, "Statut WhatsApp indisponible pour le tableau de bord");
            return EtatWhatsApp.Indisponible;
        }
    }
}
