namespace Agent24.Services;

public enum EtatAgent { Inactif, Actif, EnPause, QuotaAtteint }

public static class CalculEtatAgent
{
    public static EtatAgent Calculer(bool whatsappLie, bool enPause, int utilises, int limite)
    {
        if (!whatsappLie) return EtatAgent.Inactif;
        if (enPause) return EtatAgent.EnPause;
        if (utilises >= limite) return EtatAgent.QuotaAtteint;
        return EtatAgent.Actif;
    }
}
