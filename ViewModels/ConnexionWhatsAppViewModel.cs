using Agent24.Services;

namespace Agent24.ViewModels;

public class ConnexionWhatsAppViewModel
{
    public bool Lie { get; set; }
    public string? Qr { get; set; }
    public string? Erreur { get; set; }

    // Numéro lié, déjà formaté ("+229 01 02 03 04 08") ; vide s'il est inconnu.
    public string Numero { get; set; } = "";

    public EtatAgent EtatAgent { get; set; } = EtatAgent.Inactif;

    // true = écran QR (demandé avec ?qr=1, numéro non lié).
    public bool AfficherQr { get; set; }
}
