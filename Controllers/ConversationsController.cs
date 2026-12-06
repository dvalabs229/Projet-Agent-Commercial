using Agent24.Data;
using Agent24.Models;
using Agent24.Services;
using Agent24.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Agent24.Controllers;

public class ConversationsController : Controller
{
    private const int LongueurApercu = 60;

    private readonly AppDbContext _db;
    private readonly IMessagerie _messagerie;
    private readonly ICommerceCourant _commerceCourant;
    private readonly ConvertisseurHeure _heure;
    private readonly NotificateurConversations _notificateur;
    private readonly ILogger<ConversationsController> _log;
    private readonly IStockageMedias _stockage;

    public ConversationsController(
        AppDbContext db, IMessagerie messagerie, ICommerceCourant commerceCourant, ConvertisseurHeure heure,
        NotificateurConversations notificateur, ILogger<ConversationsController> log, IStockageMedias stockage)
    {
        _stockage = stockage;
        _notificateur = notificateur;
        _db = db;
        _messagerie = messagerie;
        _commerceCourant = commerceCourant;
        _heure = heure;
        _log = log;
    }

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        return View(new ConversationsPageViewModel { Conversations = await ChargerListeAsync(null, ct) });
    }

    public async Task<IActionResult> Detail(Guid id, CancellationToken ct)
    {
        var vm = await ChargerDetailAsync(id, ct);
        if (vm is null) return NotFound();
        return View(vm);
    }

    // Morceaux de page rechargés par le navigateur à chaque mise à jour en temps réel (HTML rendu par Razor).
    // Les deux sont filtrés sur le commerce courant.
    [HttpGet]
    public async Task<IActionResult> Liste(Guid? active, CancellationToken ct)
    {
        return PartialView("_ListeConversations", await ChargerListeAsync(active, ct));
    }

    [HttpGet]
    public async Task<IActionResult> Fil(Guid id, CancellationToken ct)
    {
        var vm = await ChargerDetailAsync(id, ct, avecListe: false);
        if (vm is null) return NotFound();
        return PartialView("_FilMessages", vm.Messages);
    }

    // Types de fichiers servis tels quels ; tout le reste part en application/octet-stream.
    private static readonly HashSet<string> MimesConnus = new()
    {
        "audio/ogg", "audio/mpeg", "audio/mp4", "image/jpeg", "image/png", "image/webp", "image/gif"
    };

    // Fichier d'un message (vocal, image, sticker). Le navigateur ne donne jamais de chemin, seulement l'id du message :
    // il doit appartenir à une conversation du commerce courant, sinon 404.
    [HttpGet]
    public async Task<IActionResult> Media(Guid id, CancellationToken ct)
    {
        var commerceId = await _commerceCourant.ObtenirCommerceIdAsync(ct);

        var media = await _db.Messages
            .Where(m => m.Id == id && m.Conversation.CommerceId == commerceId && m.MediaChemin != null)
            .Select(m => new { m.MediaChemin, m.MediaMime })
            .FirstOrDefaultAsync(ct);
        if (media is null) return NotFound();

        var flux = await _stockage.OuvrirAsync(commerceId, media.MediaChemin, ct);
        if (flux is null) return NotFound();

        var mime = media.MediaMime is not null && MimesConnus.Contains(media.MediaMime)
            ? media.MediaMime
            : "application/octet-stream";

        // Réglés dans l'action : ils remplacent le « no-store » appliqué à toutes les pages (le fichier d'un message ne change jamais,
        // et le fil est rechargé souvent par le temps réel).
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers.CacheControl = "private, max-age=3600";
        Response.Headers.Remove("Pragma");

        // Les plages d'octets permettent d'avancer dans un vocal.
        return File(flux, mime, enableRangeProcessing: true);
    }

    // Le mode voulu vient du formulaire (et non une simple bascule) : un double clic ou une page
    // devenue périmée ne peuvent pas inverser ce que le commerçant a demandé.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangerMode(Guid id, ModeConversation mode, CancellationToken ct)
    {
        if (!Enum.IsDefined(mode)) return BadRequest();

        var conversation = await ObtenirConversationAsync(id, ct);
        if (conversation is null) return NotFound();

        conversation.Mode = mode;
        conversation.AttenteResponsable = false; // le commerçant a pris la conversation en charge
        await _db.SaveChangesAsync(ct);
        await _notificateur.ConversationMiseAJourAsync(conversation.CommerceId, conversation.Id); // autres onglets ouverts

        return RedirectToAction(nameof(Detail), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EnvoyerManuel(
        Guid id, [FromForm(Name = nameof(DetailConversationViewModel.Envoi))] EnvoiManuelViewModel envoi, CancellationToken ct)
    {
        var conversation = await ObtenirConversationAsync(id, ct);
        if (conversation is null) return NotFound();

        if (ModelState.IsValid)
        {
            var texte = envoi.Texte.Trim();

            // La conversation a été filtrée sur le commerce courant : c'est donc le commerce de la conversation,
            // et c'est sa session wuzapi qui envoie le message.
            var commerce = await _commerceCourant.ObtenirCommerceAsync(ct);
            try
            {
                // On enregistre seulement si wuzapi a accepté le message.
                var idEnvoi = await _messagerie.EnvoyerTexteAsync(commerce, conversation.NumeroClient, texte, ct);

                var maintenant = DateTime.UtcNow;
                _db.Messages.Add(new Message
                {
                    ConversationId = conversation.Id,
                    IdExterne = idEnvoi,
                    Sens = SensMessage.Sortant,
                    Texte = texte,
                    DateMessage = maintenant,
                    Traite = true,
                    EnvoyeParCommercant = true
                });
                conversation.DateDernierMessage = maintenant;
                conversation.Mode = ModeConversation.Humain; // le commerçant prend la main
                conversation.AttenteResponsable = false;
                await _db.SaveChangesAsync(ct);
                await _notificateur.ConversationMiseAJourAsync(conversation.CommerceId, conversation.Id);

                TempData["Confirmation"] = "Message envoyé. Vous avez la main : l’agent ne répond plus à ce client.";
                return RedirectToAction(nameof(Detail), new { id });
            }
            catch (Exception ex) when (ex is HttpRequestException || (ex is TaskCanceledException && !ct.IsCancellationRequested))
            {
                _log.LogWarning(ex, "Envoi manuel impossible (conversation {ConversationId})", conversation.Id);
                ModelState.AddModelError("",
                    "Le message n'a pas été envoyé : wuzapi est injoignable ou WhatsApp n'est pas connecté. " +
                    "Vérifiez que wuzapi est démarré (port 8080) et que le numéro est lié (page WhatsApp), puis réessayez.");
            }
            catch (InvalidOperationException ex)
            {
                // Par exemple : variable WUZAPI_ADMIN_TOKEN absente ou commerce sans session wuzapi.
                // Le détail reste dans le journal : il n'est jamais affiché au commerçant.
                _log.LogWarning(ex, "Envoi manuel impossible (conversation {ConversationId})", conversation.Id);
                ModelState.AddModelError("",
                    "Le message n'a pas été envoyé : la connexion WhatsApp de votre commerce n'est pas disponible. Réessayez dans quelques instants.");
            }
        }

        // Formulaire invalide ou envoi échoué : on réaffiche la page, avec le texte déjà saisi.
        var vm = await ChargerDetailAsync(id, ct);
        if (vm is null) return NotFound();
        vm.Envoi = envoi ?? new EnvoiManuelViewModel();
        return View(nameof(Detail), vm);
    }

    // Les 100 conversations les plus récentes du commerce courant, avec leur dernier message.
    // idActif : la conversation ouverte à droite (surlignée dans la liste).
    private async Task<List<ConversationResumeViewModel>> ChargerListeAsync(Guid? idActif, CancellationToken ct)
    {
        var commerceId = await _commerceCourant.ObtenirCommerceIdAsync(ct);

        // Une seule requête : le dernier message de chaque conversation est lu par une sous-requête.
        var lignes = await _db.Conversations
            .Where(c => c.CommerceId == commerceId)
            .OrderByDescending(c => c.DateDernierMessage).ThenByDescending(c => c.Id)
            .Take(100)
            .Select(c => new
            {
                c.Id,
                c.NumeroClient,
                c.NomClient,
                c.NumeroTelephone,
                c.Mode,
                c.AttenteResponsable,
                c.DateDernierMessage,
                Dernier = c.Messages
                    .OrderByDescending(m => m.Position) // dernier message = dernier inséré
                    .Select(m => new { m.Texte, m.Sens, m.EnvoyeParCommercant, m.TypeContenu })
                    .FirstOrDefault()
            })
            .ToListAsync(ct);

        var aujourdhui = _heure.Locale(DateTime.UtcNow).Date;

        return lignes.Select(l =>
        {
            var apercu = ApercuMessage(l.Dernier?.TypeContenu ?? TypeContenu.Texte, l.Dernier?.Texte);
            var prefixe = l.Dernier is null || apercu == "" || l.Dernier.Sens != SensMessage.Sortant
                ? ""
                : l.Dernier.EnvoyeParCommercant ? "Vous : " : "Agent : ";
            var initiales = Texte.Initiales(l.NomClient);

            return new ConversationResumeViewModel
            {
                Id = l.Id,
                NomAffichage = NomAffichage(l.NomClient, l.NumeroClient, l.NumeroTelephone),
                Initiales = initiales == "" ? "#" : initiales,
                ApercuDernierMessage = apercu,
                ApercuAvecAuteur = prefixe + apercu,
                DateDernierMessage = l.DateDernierMessage,
                EtiquetteDate = EtiquetteDate(l.DateDernierMessage, aujourdhui),
                Mode = l.Mode,
                ATraiter = l.AttenteResponsable,
                Active = l.Id == idActif
            };
        }).ToList();
    }

    // Aujourd'hui : l'heure ; hier : « Hier » ; 6 derniers jours : « Jeu. » ; plus ancien : « 03/12 ».
    private string EtiquetteDate(DateTime dateUtc, DateTime aujourdhui)
    {
        var date = _heure.Locale(dateUtc);
        var ecart = (aujourdhui - date.Date).Days;

        if (ecart <= 0) return date.ToString("HH:mm");
        if (ecart == 1) return "Hier";
        if (ecart <= 6) return JoursAbreges[(int)date.DayOfWeek];
        return date.ToString("dd/MM");
    }

    private static readonly string[] JoursAbreges = { "Dim.", "Lun.", "Mar.", "Mer.", "Jeu.", "Ven.", "Sam." };

    // Le filtre sur CommerceId empêche d'ouvrir la conversation d'un autre commerce.
    // Messages triés par Position (colonne interne, jamais envoyée au navigateur) : c'est l'ordre d'enregistrement, le même que celui vu par le LLM.
    private async Task<DetailConversationViewModel?> ChargerDetailAsync(Guid id, CancellationToken ct, bool avecListe = true)
    {
        var commerceId = await _commerceCourant.ObtenirCommerceIdAsync(ct);

        var conversation = await _db.Conversations
            .Where(c => c.Id == id && c.CommerceId == commerceId)
            .Select(c => new
            {
                c.Id,
                c.NumeroClient,
                c.NomClient,
                c.NumeroTelephone,
                c.Mode,
                c.AttenteResponsable,
                Messages = c.Messages
                    .OrderBy(m => m.Position)
                    .Select(m => new { m.Id, m.Texte, m.DateMessage, m.Sens, m.EnvoyeParCommercant, m.TypeContenu, m.MediaChemin, m.DureeSecondes, m.Traite })
                    .ToList()
            })
            .FirstOrDefaultAsync(ct);

        if (conversation is null) return null;

        var aujourdhui = _heure.Locale(DateTime.UtcNow).Date;
        var initiales = Texte.Initiales(conversation.NomClient);

        return new DetailConversationViewModel
        {
            Id = conversation.Id,
            NomAffichage = NomAffichage(conversation.NomClient, conversation.NumeroClient, conversation.NumeroTelephone),
            Numero = NumeroAffiche(conversation.NumeroClient, conversation.NumeroTelephone),
            Initiales = initiales == "" ? "#" : initiales,
            Mode = conversation.Mode,
            AttenteResponsable = conversation.AttenteResponsable,
            Messages = conversation.Messages.Select(m => new MessageConversationViewModel
            {
                Id = m.Id,
                Texte = m.Texte,
                TypeContenu = m.TypeContenu,
                DureeSecondes = m.DureeSecondes,
                AMedia = m.MediaChemin is not null, // pas d'appel au bucket ici : si l'objet manque, la route Media répond 404 (l'interface le gère)
                Traite = m.Traite,
                DateMessage = m.DateMessage,
                Sortant = m.Sens == SensMessage.Sortant,
                Auteur = m.Sens == SensMessage.Entrant ? AuteurMessage.Client
                    : m.EnvoyeParCommercant ? AuteurMessage.Commercant
                    : AuteurMessage.Agent,
                Jour = JourAffiche(m.DateMessage, aujourdhui)
            }).ToList(),
            Liste = avecListe ? await ChargerListeAsync(conversation.Id, ct) : new()
        };
    }

    // « Aujourd’hui », « Hier », sinon « jeudi 3 décembre » (l'année s'ajoute si ce n'est pas l'année en cours).
    private string JourAffiche(DateTime dateUtc, DateTime aujourdhui)
    {
        var date = _heure.Locale(dateUtc).Date;
        var ecart = (aujourdhui - date).Days;

        if (ecart <= 0) return "Aujourd’hui";
        if (ecart == 1) return "Hier";

        var jour = $"{JoursComplets[(int)date.DayOfWeek]} {date.Day} {Mois[date.Month - 1]}";
        return date.Year == aujourdhui.Year ? jour : $"{jour} {date.Year}";
    }

    private static readonly string[] JoursComplets = { "dimanche", "lundi", "mardi", "mercredi", "jeudi", "vendredi", "samedi" };
    private static readonly string[] Mois =
    {
        "janvier", "février", "mars", "avril", "mai", "juin",
        "juillet", "août", "septembre", "octobre", "novembre", "décembre"
    };

    // L'entité (suivie par EF) d'une conversation du commerce courant, ou null.
    private async Task<Conversation?> ObtenirConversationAsync(Guid id, CancellationToken ct)
    {
        var commerceId = await _commerceCourant.ObtenirCommerceIdAsync(ct);

        return await _db.Conversations
            .FirstOrDefaultAsync(c => c.Id == id && c.CommerceId == commerceId, ct);
    }

    // Numéro formaté : celui de l'identifiant @s.whatsapp.net ou, pour un identifiant @lid (qui n'est pas
    // un numéro), le vrai numéro fourni par wuzapi s'il est connu. Vide sinon.
    private static string NumeroAffiche(string numeroClient, string? numeroTelephone)
    {
        const string suffixeNumero = "@s.whatsapp.net";
        if (!numeroClient.EndsWith(suffixeNumero, StringComparison.OrdinalIgnoreCase))
            return Texte.FormaterNumero(numeroTelephone);

        var brut = numeroClient[..^suffixeNumero.Length];
        var deuxPoints = brut.IndexOf(':'); // suffixe d'appareil éventuel (22901020304:12)
        if (deuxPoints > 0) brut = brut[..deuxPoints];
        return Texte.FormaterNumero(brut);
    }

    // Ce que le commerçant voit : le nom du client s'il est connu ; sinon son numéro formaté, ou
    // « Client sans nom » (identifiant @lid dont le vrai numéro est inconnu).
    // Affichage seulement : NumeroClient reste intact en base.
    private static string NomAffichage(string? nomClient, string numeroClient, string? numeroTelephone)
    {
        if (!string.IsNullOrWhiteSpace(nomClient)) return nomClient.Trim();

        var numero = NumeroAffiche(numeroClient, numeroTelephone);
        if (numero != "") return numero;

        var arobase = numeroClient.IndexOf('@');
        var suffixe = arobase > 0 ? numeroClient[arobase..] : "";
        if (suffixe.Equals("@lid", StringComparison.OrdinalIgnoreCase) || suffixe.Equals("@s.whatsapp.net", StringComparison.OrdinalIgnoreCase))
            return "Client sans nom";

        return arobase > 0 ? numeroClient[..arobase] : numeroClient;
    }

    // Aperçu d'un message : un média est annoncé (« Message vocal », « Image »...), suivi de son texte s'il y en a un
    // (légende ou transcription). Le texte de remplacement d'une pièce jointe non prise en charge n'est jamais affiché.
    private static string ApercuMessage(TypeContenu type, string? texte)
    {
        var libelle = type switch
        {
            TypeContenu.Vocal => "Message vocal",
            TypeContenu.Image => "Image",
            TypeContenu.Sticker => "Sticker",
            TypeContenu.NonSupporte => "Pièce jointe non prise en charge",
            _ => ""
        };

        if (libelle == "") return Apercu(texte);
        if (type == TypeContenu.NonSupporte || string.IsNullOrWhiteSpace(texte)) return libelle;
        return Apercu(libelle + " : " + texte);
    }

    // Aperçu sur une seule ligne, limité à 60 caractères.
    private static string Apercu(string? texte)
    {
        if (string.IsNullOrWhiteSpace(texte)) return "";

        var t = texte.Replace("\r", " ").Replace("\n", " ").Trim();
        if (t.Length <= LongueurApercu) return t;

        var n = LongueurApercu;
        if (char.IsHighSurrogate(t[n - 1])) n--; // ne pas couper un emoji en deux
        return t[..n] + "…";
    }
}
