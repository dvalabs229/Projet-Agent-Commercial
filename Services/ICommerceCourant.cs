using Agent24.Models;

namespace Agent24.Services;

/// <summary>
/// Commerce de l'utilisateur connecté. À utiliser uniquement dans les requêtes web (contrôleurs) :
/// jamais dans TraitementMessagesService ni ServiceMessages, qui tournent sans utilisateur connecté.
/// </summary>
public interface ICommerceCourant
{
    /// <summary>Identifiant du commerce de l'utilisateur connecté. Lève une exception si aucun utilisateur
    /// n'est connecté ou si son compte n'a pas de commerce.</summary>
    Task<Guid> ObtenirCommerceIdAsync(CancellationToken ct = default);

    /// <summary>Le commerce de l'utilisateur connecté (entité suivie par EF). Mêmes exceptions que ObtenirCommerceIdAsync.</summary>
    Task<Commerce> ObtenirCommerceAsync(CancellationToken ct = default);
}
