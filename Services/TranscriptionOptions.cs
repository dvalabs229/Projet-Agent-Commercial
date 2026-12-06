namespace Agent24.Services;

// Section "Transcription" de appsettings.json. API compatible OpenAI (Groq par défaut).
public class TranscriptionOptions
{
    public string BaseUrl { get; set; } = "https://api.groq.com/openai/v1/";
    public string Modele { get; set; } = "whisper-large-v3-turbo";
    // Un vocal plus long n'est pas transcrit.
    public int DureeMaxSecondes { get; set; } = 120;
    // Délai maximal d'un appel de transcription.
    public int DelaiSecondes { get; set; } = 60;
    // Lu depuis la variable d'environnement TRANSCRIPTION_API_KEY (secret Codespaces). Jamais journalisé.
    public string ApiKey { get; set; } = "";
}
