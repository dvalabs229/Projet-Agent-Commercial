using Microsoft.AspNetCore.Identity;

namespace Agent24.Models;

// Compte d'un commerçant. Le nom d'utilisateur est l'adresse e-mail.
// Chaque compte est rattaché à un commerce (sa fiche, ses conversations).
public class ApplicationUser : IdentityUser<Guid>
{
    public Guid CommerceId { get; set; }
    public Commerce Commerce { get; set; } = null!;
}
