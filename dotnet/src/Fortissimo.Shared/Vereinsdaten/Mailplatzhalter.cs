using Fortissimo.Shared;

namespace Fortissimo.Shared.Vereinsdaten;

/// <summary>
/// Die Platzhalter, die in den pflegbaren Mailtexten für Spielauftrag und Rechnung stehen
/// dürfen - geteilt zwischen Server (setzt sie ein) und Oberfläche (zeigt sie an).
///
/// **Im Vertragsprojekt und nicht im Backend**, damit die Liste unter den Eingabefeldern
/// aus derselben Quelle kommt wie das Einsetzen. Eine von Hand gepflegte zweite Liste
/// veraltete beim ersten neuen Platzhalter - und der Benutzer merkte es erst, wenn
/// „{betrag}" unverändert beim Kunden landet.
/// </summary>
public static class Mailplatzhalter
{
    public static readonly (string Name, string Bedeutung) Anrede = ("anrede", "Sehr geehrte Frau … / Sehr geehrte Damen und Herren");
    public static readonly (string Name, string Bedeutung) Kunde = ("kunde", "Name des Kunden");
    public static readonly (string Name, string Bedeutung) Termin = ("termin", "Bezeichnung des Termins");
    public static readonly (string Name, string Bedeutung) Datum = ("datum", "Datum des Termins");
    public static readonly (string Name, string Bedeutung) Verein = ("verein", "Name des Vereins");
    public static readonly (string Name, string Bedeutung) Rechnungsnummer = ("rechnungsnummer", "Nummer der Rechnung");

    /// Was bei dieser Dokumentart einsetzbar ist. Die Rechnungsnummer gibt es nur bei der
    /// Rechnung - beim Spielauftrag bliebe sie leer.
    public static IReadOnlyList<(string Name, string Bedeutung)> Fuer(Dokumentart art) =>
        art == Dokumentart.RECHNUNG
            ? [Anrede, Kunde, Termin, Datum, Verein, Rechnungsnummer]
            : [Anrede, Kunde, Termin, Datum, Verein];
}
