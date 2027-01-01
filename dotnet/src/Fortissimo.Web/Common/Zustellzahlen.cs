using Fortissimo.Shared;
using Fortissimo.Shared.Nachrichten;

namespace Fortissimo.Web.Common;

/// Die Zustellungen einer Nachricht auf fuenf Zahlen gebracht.
///
/// Eigener Typ statt fuenf LINQ-Ausdruecken an zwei Seiten: Die Listenseite und die
/// Detailseite zeigen dieselben Zahlen in verschiedener Form, und die Regel "KEINE_ADRESSE
/// zaehlt nicht als offen" ist genau die Sorte Fachwissen, die man an zwei Orten
/// verschieden hinschreibt.
public readonly record struct Zustellzahlen(int Gesamt, int Gesendet, int Fehlgeschlagen,
    int Offen, int OhneAdresse)
{
    public static Zustellzahlen Aus(IReadOnlyList<NachrichtZustellungDto> zustellungen) => new(
        zustellungen.Count,
        zustellungen.Count(z => z.Status == ZustellStatus.GESENDET),
        zustellungen.Count(z => z.Status == ZustellStatus.FEHLGESCHLAGEN),
        zustellungen.Count(z => z.Status == ZustellStatus.OFFEN),
        zustellungen.Count(z => z.Status == ZustellStatus.KEINE_ADRESSE));

    /// Der Anteil abgeschlossener Zustellungen, ganzzahlig.
    ///
    /// **KEINE_ADRESSE ist ein Endzustand**: eine Wiederholung aendert dort nichts. Wuerde
    /// es als offen zaehlen, bliebe der Balken bei einem Empfaenger ohne Adresse fuer immer
    /// stehen. Deshalb rechnet der Anteil gegen `Gesamt - Offen`, nicht gegen `Gesendet`.
    public int AbgeschlossenProzent =>
        Gesamt == 0 ? 0 : (int)Math.Round((Gesamt - Offen) * 100.0 / Gesamt);

    /// Die Kurzform fuer die Listenspalte, einschliesslich des Falls "nur Postfach": Eine
    /// Nachricht ohne E-Mail-Kanal hat gar keine Zustellungen, "0/0" waere irrefuehrend.
    public string Kurztext
    {
        get
        {
            if (Gesamt == 0) return "nur Postfach";
            var teile = new List<string> { $"{Gesendet}/{Gesamt}" };
            if (Offen > 0) teile.Add("läuft…");
            if (Fehlgeschlagen > 0) teile.Add($"{Fehlgeschlagen} fehlgeschlagen");
            if (OhneAdresse > 0) teile.Add($"{OhneAdresse} ohne Adresse");
            return string.Join(" · ", teile);
        }
    }
}
