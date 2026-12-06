using System.Security.Cryptography;

namespace Agent24.Models;

public class Commerce
{
    // Identifiant généré par l'application (Guid version 7) : connu dès la construction, avant tout SaveChanges.
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public string Nom { get; set; } = "";

    // Texte libre : produits, tarifs, horaires, ton, consignes.
    public string FicheCommerce { get; set; } = "";

    // Utilisateur wuzapi de ce commerce (une session WhatsApp par commerce).
    // NomSessionWuzapi : nom de l'utilisateur, que wuzapi renvoie dans le champ instanceName de ses webhooks.
    // TokenWuzapi : jeton de l'utilisateur (en-tête "token" des appels wuzapi), 32 caractères hexadécimaux.
    // Renseignés à la création du commerce par GenererSessionWuzapi().
    public string? NomSessionWuzapi { get; set; }
    public string? TokenWuzapi { get; set; }

    // true = le commerçant a mis l'agent en pause (il ne répond plus).
    public bool AgentEnPause { get; set; }

    public List<Conversation> Conversations { get; set; } = new();

    // À appeler à la création d'un commerce. L'Id étant connu dès la construction, on peut l'appeler avant
    // le premier enregistrement : un seul SaveChanges suffit.
    public void GenererSessionWuzapi()
    {
        if (Id == Guid.Empty)
            throw new InvalidOperationException("Le commerce doit avoir un Id pour générer sa session wuzapi.");

        NomSessionWuzapi = "commerce-" + Id.ToString("N"); // « N » : 32 caractères hexadécimaux, sans tirets
        TokenWuzapi = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant(); // 16 octets = 32 caractères
    }
}
