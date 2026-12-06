using System.ComponentModel.DataAnnotations;

namespace Agent24.ViewModels;

public class ConfigurationCommerceViewModel
{
    [Required(ErrorMessage = "Le nom de votre boutique est obligatoire.")]
    [StringLength(100, ErrorMessage = "Le nom de votre boutique ne doit pas dépasser {1} caractères.")]
    [Display(Name = "Nom de votre boutique")]
    public string Nom { get; set; } = "";

    // Envoyée au LLM à chaque message : la limiter maîtrise le coût.
    [Required(ErrorMessage = "La description de votre activité est obligatoire.")]
    [StringLength(6000, ErrorMessage = "La description de votre activité ne doit pas dépasser {1} caractères.")]
    [Display(Name = "Décrivez votre activité")]
    public string FicheCommerce { get; set; } = "";
}
