namespace Fortissimo.Shared.Version;

public record ChangelogAbschnitt(string Version, string? Datum, string[] Eintraege)
{
    public virtual bool Equals(ChangelogAbschnitt? o) => o is not null && Version == o.Version && Datum == o.Datum && Eintraege.SequenceEqual(o.Eintraege);
    public override int GetHashCode() => HashCode.Combine(Version, Datum, Eintraege.Length);
}

/// Versionsnummer und Vereinsname der laufenden Installation.
///
/// Der `Vereinsname` liegt hier und nicht an den Vereinsdaten: Er kommt aus der
/// Umgebungsvariablen `VEREINSNAME` des Containers (Entscheidung des Nutzers vom
/// 2026-09-15), und dieser Endpunkt ist der einzige ohne Anmeldung - die Anmeldeseite
/// braucht den Namen, bevor irgendjemand angemeldet ist.
///
/// **Der Aenderungsverlauf steht bewusst NICHT hier**, sondern hinter
/// `GET /version/changelog` mit Anmeldung. Bis zum 2026-09-18 kam er in dieser Antwort
/// mit und war damit fuer jeden im Netz abrufbar, obwohl die Seite "Was ist neu" eine
/// Anmeldung verlangt - der Schutz sass nur in der Oberflaeche, nicht an den Daten.
public record VersionsInfo(string Version, string Vereinsname);
