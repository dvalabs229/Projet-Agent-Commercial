using System.ComponentModel.DataAnnotations;

namespace Agent24.ViewModels;

// Formulaire d'envoi d'un message par le commerçant.
public class EnvoiManuelViewModel
{
    [Required(ErrorMessage = "Écrivez un message avant d'envoyer.")]
    [StringLength(1000, ErrorMessage = "Le message ne doit pas dépasser {1} caractères.")]
    [Display(Name = "Message")]
    public string Texte { get; set; } = "";
}
