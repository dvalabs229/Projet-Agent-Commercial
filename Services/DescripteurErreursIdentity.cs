using Microsoft.AspNetCore.Identity;

namespace Agent24.Services;

// Messages d'erreur d'Identity en français (par défaut, ils sont en anglais).
// Seuls ceux qu'un visiteur peut rencontrer à l'inscription sont traduits.
public class DescripteurErreursIdentity : IdentityErrorDescriber
{
    public override IdentityError PasswordTooShort(int length) => new()
    {
        Code = nameof(PasswordTooShort),
        Description = $"Le mot de passe doit contenir au moins {length} caractères."
    };

    public override IdentityError PasswordRequiresDigit() => new()
    {
        Code = nameof(PasswordRequiresDigit),
        Description = "Le mot de passe doit contenir au moins un chiffre."
    };

    public override IdentityError PasswordRequiresLower() => new()
    {
        Code = nameof(PasswordRequiresLower),
        Description = "Le mot de passe doit contenir au moins une lettre minuscule."
    };

    public override IdentityError PasswordRequiresUpper() => new()
    {
        Code = nameof(PasswordRequiresUpper),
        Description = "Le mot de passe doit contenir au moins une lettre majuscule."
    };

    // À l'inscription, DuplicateUserName et DuplicateEmail se déclenchent ensemble (nom d'utilisateur = e-mail) :
    // même texte pour les deux, le contrôleur n'affiche qu'une fois chaque message distinct.
    public override IdentityError DuplicateUserName(string userName) => new()
    {
        Code = nameof(DuplicateUserName),
        Description = "Un compte existe déjà avec cette adresse e-mail."
    };

    public override IdentityError DuplicateEmail(string email) => new()
    {
        Code = nameof(DuplicateEmail),
        Description = "Un compte existe déjà avec cette adresse e-mail."
    };

    public override IdentityError InvalidUserName(string? userName) => new()
    {
        Code = nameof(InvalidUserName),
        Description = "Cette adresse e-mail contient des caractères non acceptés."
    };

    public override IdentityError InvalidEmail(string? email) => new()
    {
        Code = nameof(InvalidEmail),
        Description = "L'adresse e-mail est invalide."
    };

    public override IdentityError DefaultError() => new()
    {
        Code = nameof(DefaultError),
        Description = "Une erreur est survenue. Réessayez."
    };
}
