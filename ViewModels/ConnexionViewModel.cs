using System.ComponentModel.DataAnnotations;

namespace Agent24.ViewModels;

public class ConnexionViewModel
{
    [Required(ErrorMessage = "L'adresse e-mail est obligatoire.")]
    [EmailAddress(ErrorMessage = "L'adresse e-mail est invalide.")]
    [Display(Name = "Adresse e-mail")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Le mot de passe est obligatoire.")]
    [DataType(DataType.Password)]
    [Display(Name = "Mot de passe")]
    public string MotDePasse { get; set; } = "";

    // Page demandée avant la connexion : on y revient après (seulement si c'est une adresse locale).
    public string? ReturnUrl { get; set; }
}
