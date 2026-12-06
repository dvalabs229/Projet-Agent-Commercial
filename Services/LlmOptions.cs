namespace Agent24.Services;

public class LlmOptions
{
    // "Claude" (Anthropic) ou "Nvidia" (API gratuite build.nvidia.com, pour le développement).
    public string Fournisseur { get; set; } = "Claude";

    // Claude
    public string Modele { get; set; } = "claude-haiku-5-5";
    public int MaxTokens { get; set; } = 500;
    // Nombre de messages de la conversation envoyés au LLM (message courant inclus). Plus il est grand, plus l'appel coûte cher.
    public int NombreMessagesHistorique { get; set; } = 20;
    // Lu depuis la variable d'environnement ANTHROPIC_API_KEY (secret Codespaces). Jamais journalisé.
    public string ApiKey { get; set; } = "";

    // Nvidia
    public string NvidiaModele { get; set; } = "nvidia/nemotron-3.5-super-vl-120b-a12b";
    // Lu depuis la variable d'environnement NVIDIA_API_KEY (clé "nvapi-..."). Jamais journalisé.
    public string NvidiaApiKey { get; set; } = "";
}
