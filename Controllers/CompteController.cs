using Agent24.Data;
using Agent24.Models;
using Agent24.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Agent24.Controllers;

// Pages publiques : il faut pouvoir s'inscrire et se connecter sans être connecté.
// Deconnexion l'est aussi : après l'expiration de la session, elle ne doit pas renvoyer vers la connexion
// avec une adresse de retour qui n'existe qu'en POST.
[AllowAnonymous]
public class CompteController : Controller
{
    private readonly UserManager<ApplicationUser> _utilisateurs;
    private readonly SignInManager<ApplicationUser> _connexion;
    private readonly AppDbContext _db;

    public CompteController(
        UserManager<ApplicationUser> utilisateurs, SignInManager<ApplicationUser> connexion, AppDbContext db)
    {
        _utilisateurs = utilisateurs;
        _connexion = connexion;
        _db = db;
    }

    [HttpGet]
    public IActionResult Inscription() => View(new InscriptionViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Inscription(InscriptionViewModel vm)
    {
        if (!ModelState.IsValid) return View(vm);

        // Le nom d'utilisateur est l'adresse e-mail.
        var email = vm.Email.Trim();

        // Commerce + utilisateur dans une même transaction : si la création du compte échoue
        // (e-mail déjà pris, mot de passe refusé...), le commerce n'est pas créé non plus.
        // UserManager utilise le même AppDbContext, donc la même transaction.
        //
        // La connexion à PostgreSQL réessaie après une coupure passagère (EnableRetryOnFailure) : EF refuse alors une
        // transaction ouverte à la main, sauf dans la stratégie d'exécution. Si une panne passagère survient, tout le bloc
        // ci-dessous est rejoué depuis le début (la transaction précédente est annulée).
        var strategie = _db.Database.CreateExecutionStrategy();
        ApplicationUser? utilisateur = null;
        IdentityResult? resultat = null;

        await strategie.ExecuteAsync(async () =>
        {
            _db.ChangeTracker.Clear(); // un rejeu ne doit pas retrouver le commerce de l'essai précédent
            await using var transaction = await _db.Database.BeginTransactionAsync();

            // Chaque inscription crée son propre commerce. Son Id (Guid) est connu dès la construction : sa session wuzapi
            // (nom "commerce-<Id au format N>" et jeton aléatoire) est générée avant l'unique enregistrement, dans la même transaction.
            var commerce = new Commerce { Nom = vm.NomCommerce.Trim(), FicheCommerce = "" };
            commerce.GenererSessionWuzapi();
            _db.Commerces.Add(commerce);
            await _db.SaveChangesAsync();

            utilisateur = new ApplicationUser { UserName = email, Email = email, CommerceId = commerce.Id };

            resultat = await _utilisateurs.CreateAsync(utilisateur, vm.MotDePasse);
            if (!resultat.Succeeded)
            {
                await transaction.RollbackAsync();
                _db.ChangeTracker.Clear(); // oublie le commerce annulé
                return;
            }

            await transaction.CommitAsync();
        });

        if (resultat is not { Succeeded: true })
        {
            foreach (var message in (resultat?.Errors ?? Enumerable.Empty<IdentityError>()).Select(e => e.Description).Distinct())
                ModelState.AddModelError(string.Empty, message);
            return View(vm);
        }

        // Session de 14 jours (voir ConfigureApplicationCookie) : on connecte directement le nouveau compte.
        await _connexion.SignInAsync(utilisateur!, isPersistent: true);
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public IActionResult Connexion(string? returnUrl = null) =>
        View(new ConnexionViewModel { ReturnUrl = returnUrl });

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Connexion(ConnexionViewModel vm)
    {
        if (!ModelState.IsValid) return View(vm);

        // lockoutOnFailure: true : après trop d'échecs, le compte est verrouillé quelques minutes.
        var resultat = await _connexion.PasswordSignInAsync(
            vm.Email.Trim(), vm.MotDePasse, isPersistent: true, lockoutOnFailure: true);

        if (resultat.Succeeded)
        {
            // Jamais de redirection vers un autre site : seulement une adresse de cette application.
            if (!string.IsNullOrEmpty(vm.ReturnUrl) && Url.IsLocalUrl(vm.ReturnUrl))
                return LocalRedirect(vm.ReturnUrl);
            return RedirectToAction("Index", "Home");
        }

        // Même message pour un e-mail inconnu et pour un mauvais mot de passe : on ne révèle pas quels comptes existent.
        ModelState.AddModelError(string.Empty, resultat.IsLockedOut
            ? "Trop de tentatives échouées : le compte est verrouillé pendant quelques minutes. Réessayez plus tard."
            : "Adresse e-mail ou mot de passe incorrect.");
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Deconnexion()
    {
        await _connexion.SignOutAsync();
        return RedirectToAction("Accueil", "Vitrine");
    }
}
