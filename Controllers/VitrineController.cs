using System.Diagnostics;
using Agent24.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agent24.Controllers;

// Pages publiques (vitrine) : accessibles sans être connecté.
[AllowAnonymous]
public class VitrineController : Controller
{
    // Un utilisateur connecté va directement à son tableau de bord.
    public IActionResult Accueil()
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Home");
        return View();
    }

    public IActionResult EnConstruction() => View();

    // Appelée par UseStatusCodePagesWithReExecute : 404 = page introuvable, autres codes = erreur générique.
    public IActionResult Erreur(int code)
    {
        if (code == 404) return View("Introuvable");
        return View("Error", new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }

    public IActionResult MentionsLegales() => View();

    public IActionResult Confidentialite() => View();

    public IActionResult Conditions() => View();
}
