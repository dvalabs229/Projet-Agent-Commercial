using Agent24.Data;
using Agent24.Services;
using Agent24.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace Agent24.Controllers;

public class WhatsappController : Controller
{
    private readonly AppDbContext _db;
    private readonly IMessagerie _messagerie;
    private readonly ICommerceCourant _commerceCourant;
    private readonly ServiceQuota _quota;
    private readonly NotificateurConversations _notificateur;
    private readonly ILogger<WhatsappController> _log;

    public WhatsappController(
        AppDbContext db, IMessagerie messagerie, ICommerceCourant commerceCourant, ServiceQuota quota,
        NotificateurConversations notificateur, ILogger<WhatsappController> log)
    {
        _db = db;
        _messagerie = messagerie;
        _commerceCourant = commerceCourant;
        _quota = quota;
        _notificateur = notificateur;
        _log = log;
    }

    // qr = 1 : le commerçant a cliqué sur « Connecter mon WhatsApp ». Sans lui, aucune connexion n'est lancée.
    public async Task<IActionResult> Index(int qr = 0, CancellationToken ct = default)
    {
        return View(await ChargerAsync(qr, ct));
    }

    // Le contenu de la page seul (HTML rendu par Razor) : le navigateur le recharge sans recharger la page.
    [HttpGet]
    public async Task<IActionResult> Contenu(int qr = 0, CancellationToken ct = default)
    {
        return PartialView("_ContenuWhatsapp", await ChargerAsync(qr, ct));
    }

    private async Task<ConnexionWhatsAppViewModel> ChargerAsync(int qr, CancellationToken ct)
    {
        // Le commerce de l'utilisateur connecté : c'est sa session wuzapi (son numéro WhatsApp) qui est utilisée.
        var commerce = await _commerceCourant.ObtenirCommerceAsync(ct);

        var vm = new ConnexionWhatsAppViewModel();
        try
        {
            var statut = await _messagerie.ObtenirStatutAsync(commerce, ct);
            vm.Lie = statut.Lie;

            if (statut.Lie)
            {
                vm.Numero = Texte.FormaterNumero(statut.Numero);
                var utilises = await _quota.CompterUtilisesAsync(commerce.Id, ct);
                vm.EtatAgent = CalculEtatAgent.Calculer(true, commerce.AgentEnPause, utilises, _quota.Limite);
            }
            else if (qr == 1)
            {
                vm.AfficherQr = true;
                if (!statut.Connecte) await _messagerie.ConnecterAsync(commerce, ct);
                vm.Qr = await _messagerie.ObtenirQrAsync(commerce, ct);
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            vm.Erreur = "Impossible de joindre wuzapi. Vérifiez qu'il est démarré (port 8080).";
        }
        catch (InvalidOperationException ex)
        {
            // Le détail (variable absente, commerce sans session wuzapi...) reste dans le journal :
            // il n'est jamais affiché au commerçant.
            _log.LogWarning(ex, "Connexion WhatsApp indisponible (commerce {CommerceId})", commerce.Id);
            vm.Erreur = "La connexion WhatsApp est momentanément indisponible. Réessayez dans quelques instants.";
        }

        return vm;
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Deconnecter(CancellationToken ct)
    {
        var commerce = await _commerceCourant.ObtenirCommerceAsync(ct);
        try
        {
            await _messagerie.DeconnecterAsync(commerce, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            // La page Index affichera l'erreur si wuzapi est injoignable.
        }
        await _notificateur.WhatsappMisAJourAsync(commerce.Id); // autres onglets ouverts
        return RedirectToAction(nameof(Index));
    }

    // Pause et reprise de l'agent. Les conversations déjà « À traiter » ne sont pas touchées.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Pause(CancellationToken ct) => ChangerPauseAsync(true, ct);

    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Reprendre(CancellationToken ct) => ChangerPauseAsync(false, ct);

    private async Task<IActionResult> ChangerPauseAsync(bool enPause, CancellationToken ct)
    {
        var commerce = await _commerceCourant.ObtenirCommerceAsync(ct);
        commerce.AgentEnPause = enPause;
        await _db.SaveChangesAsync(ct);
        await _notificateur.WhatsappMisAJourAsync(commerce.Id); // autres onglets ouverts
        return RedirectToAction(nameof(Index));
    }
}
