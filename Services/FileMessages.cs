using System.Threading.Channels;

namespace Agent24.Services;

/// <summary>
/// File en mémoire des identifiants de Message à traiter. Enregistrée en singleton.
/// Elle est perdue à l'arrêt de l'application (le ré-enfilage au démarrage viendra à l'étape 4b).
/// </summary>
public class FileMessages
{
    private readonly Channel<Guid> _canal = Channel.CreateUnbounded<Guid>();

    // File non bornée : l'écriture réussit toujours, sans attente.
    public void Enfiler(Guid idMessage) => _canal.Writer.TryWrite(idMessage);

    // Lecture asynchrone : attend tant que la file est vide, s'arrête quand le jeton est annulé.
    public IAsyncEnumerable<Guid> LireAsync(CancellationToken ct) => _canal.Reader.ReadAllAsync(ct);
}
