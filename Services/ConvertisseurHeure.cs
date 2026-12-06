namespace Agent24.Services;

// Convertit les heures stockées en UTC vers le fuseau du commerçant (clé FuseauHoraire de appsettings.json,
// par exemple "Africa/Lagos"). À l'affichage seulement : la base reste en UTC.
public class ConvertisseurHeure
{
    private readonly TimeZoneInfo _fuseau;

    public ConvertisseurHeure(IConfiguration configuration, ILogger<ConvertisseurHeure> log)
    {
        var id = configuration["FuseauHoraire"];
        if (string.IsNullOrWhiteSpace(id)) id = "UTC";

        try
        {
            _fuseau = TimeZoneInfo.FindSystemTimeZoneById(id.Trim());
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException || ex is InvalidTimeZoneException)
        {
            // Une faute de frappe ne doit pas casser les pages : on affiche en UTC et on le signale.
            log.LogWarning(ex, "Fuseau horaire {Fuseau} introuvable (clé FuseauHoraire) : affichage en UTC.", id);
            _fuseau = TimeZoneInfo.Utc;
        }
    }

    // Npgsql relit les colonnes timestamptz avec Kind = Utc ; EnUtc ne fait que garantir ce Kind avant de convertir
    // (ConvertTimeFromUtc refuse un DateTime de Kind Local).
    public DateTime Locale(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DatesUtc.EnUtc(utc), _fuseau);

    // Minuit d'aujourd'hui dans le fuseau du commerçant, exprimé en UTC : sert à filtrer les dates de la base.
    public DateTime DebutJourUtc()
    {
        var minuit = DateTime.SpecifyKind(Locale(DateTime.UtcNow).Date, DateTimeKind.Unspecified);

        // Cas rare : minuit n'existe pas ce jour-là (changement d'heure à minuit) : on prend 01:00.
        if (_fuseau.IsInvalidTime(minuit)) minuit = minuit.AddHours(1);

        // Valeur comparée à des colonnes timestamptz : Kind = Utc obligatoire.
        return DatesUtc.EnUtc(TimeZoneInfo.ConvertTimeToUtc(minuit, _fuseau));
    }
}
