namespace Agent24.Services;

// Npgsql refuse d'écrire dans une colonne « timestamptz » un DateTime dont Kind n'est pas Utc.
// Toute date qui vient de l'extérieur (wuzapi, paramètre d'une méthode) passe par EnUtc avant d'être
// enregistrée ou comparée à une colonne de la base.
public static class DatesUtc
{
    // Utc : inchangée. Local : convertie en UTC. Unspecified : considérée comme déjà en UTC (c'est le cas
    // d'une date calculée avec AssumeUniversal, ou relue d'une colonne sans fuseau).
    public static DateTime EnUtc(DateTime date) => date.Kind switch
    {
        DateTimeKind.Utc => date,
        DateTimeKind.Local => date.ToUniversalTime(),
        _ => DateTime.SpecifyKind(date, DateTimeKind.Utc)
    };
}
