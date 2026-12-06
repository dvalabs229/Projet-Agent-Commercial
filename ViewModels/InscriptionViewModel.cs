using System.ComponentModel.DataAnnotations;

namespace Agent24.ViewModels;

public class InscriptionViewModel
{
    [Required(ErrorMessage = "Le nom du commerce est obligatoire.")]
    [StringLength(100, ErrorMessage = "Le nom du commerce ne doit pas dépasser {1} caractères.")]
    [Display(Name = "Nom du commerce")]
    public string NomCommerce { get; set; } = "";

    [Required(ErrorMessage = "L'adresse e-mail est obligatoire.")]
    [EmailAddress(ErrorMessage = "L'adresse e-mail est invalide.")]
    [StringLength(256, ErrorMessage = "L'adresse e-mail ne doit pas dépasser {1} caractères.")]
    [Display(Name = "Adresse e-mail")]
    public string Email { get; set; } = "";

    // Seule règle : 8 caractères minimum (voir aussi Program.cs, RequiredLength).
    [Required(ErrorMessage = "Le mot de passe est obligatoire.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Le mot de passe doit contenir entre {2} et {1} caractères.")]
    [DataType(DataType.Password)]
    [Display(Name = "Mot de passe")]
    public string MotDePasse { get; set; } = "";

    [Required(ErrorMessage = "Confirmez le mot de passe.")]
    [Compare(nameof(MotDePasse), ErrorMessage = "Les deux mots de passe ne sont pas identiques.")]
    [DataType(DataType.Password)]
    [Display(Name = "Confirmation du mot de passe")]
    public string ConfirmationMotDePasse { get; set; } = "";
}
