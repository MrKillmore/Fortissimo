namespace Fortissimo.Api.Push;

public sealed record PushAboDaten(string Endpoint, string P256dh, string Auth);

/// Wohin der Klick auf die Meldung fuehren soll, z. B. "/mein/termine".
public sealed record PushMeldung(string Titel, string Text, string? Ziel = null);

/// Web-Push an die Geraete eines Benutzers.
/// Nur ein Anstupser - der eigentliche Inhalt bleibt im Postfach.
public interface IPush
{
    bool IstAktiv { get; }
    /// Kein Geheimnis - der Browser braucht ihn fuers Abo.
    string? OeffentlicherSchluessel { get; }
    Task Abonniere(int userId, PushAboDaten abo);
    Task Kuendige(int userId, string endpoint);
    Task<int> SendeAn(int userId, PushMeldung meldung);
}
