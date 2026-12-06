using Agent24.Data;
using Agent24.Models;
using Agent24.Services;
using Agent24.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Agent24.Controllers;

public class CommerceController : Controller
{
    private readonly AppDbContext _db;
    private readonly ICommerceCourant _commerceCourant;

    public CommerceController(AppDbContext db, ICommerceCourant commerceCourant)
    {
        _db = db;
        _commerceCourant = commerceCourant;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var commerce = await ObtenirCommerceAsync(ct);
        if (commerce is null) return NotFound();

        return View(new ConfigurationCommerceViewModel
        {
            Nom = commerce.Nom,
            FicheCommerce = commerce.FicheCommerce
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(ConfigurationCommerceViewModel vm, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(vm);

        var commerce = await ObtenirCommerceAsync(ct);
        if (commerce is null) return NotFound();

        commerce.Nom = vm.Nom.Trim();
        commerce.FicheCommerce = vm.FicheCommerce.Trim();
        await _db.SaveChangesAsync(ct);

        // Post/Redirect/Get : un rafraîchissement de la page ne renvoie pas le formulaire.
        TempData["Confirmation"] = "Modifications enregistrées. L’agent utilise ces informations dès maintenant.";
        return RedirectToAction(nameof(Index));
    }

    // Le commerce de l'utilisateur connecté (jamais un identifiant venu du formulaire).
    private async Task<Commerce?> ObtenirCommerceAsync(CancellationToken ct)
    {
        var commerceId = await _commerceCourant.ObtenirCommerceIdAsync(ct);
        return await _db.Commerces.FirstOrDefaultAsync(c => c.Id == commerceId, ct);
    }
}
