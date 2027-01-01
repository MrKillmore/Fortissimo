using System.Globalization;
using Fortissimo.Shared.Statistik;
using Fortissimo.Web.Bausteine;

namespace Fortissimo.Web.Common;

/// Die Rechnung hinter den Diagrammen. Jede Methode faengt ihren Nullfall selbst ab -
/// eine Division durch null schlaegt hier sonst bis in die Balkenbreite durch.
public static class Diagrammrechnung
{
    private static readonly CultureInfo De = new("de-DE");

    /// Anteile in Prozent, auf eine Nachkommastelle.
    ///
    /// `MidpointRounding.AwayFromZero` ist nicht schmueckend: .NETs `Math.Round` rundet den
    /// Mittelpunkt vorgabeweise zur GERADEN Zahl - 12,5 wuerde zu 12 statt zu 13. Dieselbe
    /// Festlegung wie in `Geldbetrag` und `Api/Rechnungen/Steuer.cs`.
    ///
    /// Bei einer Gesamtsumme von null gibt es nichts zu verteilen - dann ist jeder Anteil
    /// 0 und nicht etwa NaN.
    public static IReadOnlyList<double> Anteile(IReadOnlyList<int> werte)
    {
        var summe = werte.Sum();
        if (summe == 0) return [.. werte.Select(_ => 0.0)];
        return [.. werte.Select(w => Math.Round(w * 1000.0 / summe, MidpointRounding.AwayFromZero) / 10)];
    }

    /// Punkte einer Linie auf eine Zeichenflaeche abbilden.
    ///
    /// Sind alle Werte gleich, liefe die Linie sonst durch eine Division durch null. In dem
    /// Fall verlaeuft sie waagerecht auf halber Hoehe - die ehrlichste Darstellung von
    /// "hat sich nichts veraendert".
    ///
    /// Ein einzelner Punkt steht in der Mitte; ohne Werte gibt es keine Punkte.
    public static IReadOnlyList<(double X, double Y)> LinienPunkte(
        IReadOnlyList<int> werte, double breite, double hoehe, double rand = 4)
    {
        if (werte.Count == 0) return [];
        if (werte.Count == 1) return [(breite / 2, hoehe / 2)];

        double min = werte.Min(), max = werte.Max();
        var spanne = max - min;
        var nutzHoehe = hoehe - 2 * rand;
        return [.. werte.Select((w, i) => (
            X: i / (double)(werte.Count - 1) * breite,
            Y: spanne == 0 ? hoehe / 2 : rand + nutzHoehe - (w - min) / spanne * nutzHoehe))];
    }

    /// Bogenlaengen fuer einen Ring: Laenge je Segment plus Startversatz. Bei lauter Nullen
    /// wird nichts gezeichnet.
    public static IReadOnlyList<(double Laenge, double Versatz)> RingSegmente(
        IReadOnlyList<int> werte, double umfang)
    {
        var summe = werte.Sum();
        if (summe == 0) return [.. werte.Select(_ => (0.0, 0.0))];

        var gelaufen = 0.0;
        var raus = new List<(double, double)>(werte.Count);
        foreach (var w in werte)
        {
            var laenge = w / (double)summe * umfang;
            raus.Add((laenge, -gelaufen));
            gelaufen += laenge;
        }
        return raus;
    }

    /// Eine Zahl fuer ein SVG-ATTRIBUT. Feste, invariante Kultur: Die Anwendung laeuft auf
    /// de-DE, und ein `stroke-dasharray` mit Komma statt Punkt ist ungueltiges SVG. Drei
    /// Nachkommastellen reichen bei einem Radius von 60 px auf ein Zehntel Pixel genau.
    ///
    /// **Jede Zahl, die in ein SVG-Attribut geht, laeuft hier durch** - `d`, `points`,
    /// `cx`, `cy`, `r`, `stroke-dasharray`, `stroke-dashoffset`, `viewBox`. Ganze Zahlen
    /// sind ausgenommen: `int.ToString()` setzt unter keiner Kultur ein Trennzeichen.
    ///
    /// Die negative Null wird vorher eingeebnet - sonst stuende der erste Ringversatz als
    /// `stroke-dashoffset="-0"` im Markup.
    public static string Zahl(double wert) =>
        (wert == 0 ? 0d : wert).ToString("0.###", CultureInfo.InvariantCulture);

    /// Eine Prozentzahl fuer den KLARTEXT daneben - dort gehoert das deutsche Komma hin.
    /// Feste Kultur wie in `Common/Anzeige.cs`: Ein Test laeuft ohne Program.cs.
    public static string Prozent(double wert) => wert.ToString("0.#", De);

    /// Der Vertrag liefert `VerteilungsEintrag`, die Diagramm-Bausteine nehmen `Balken` -
    /// feldgleich, aber verschiedene Typen. Ein `Balken` in Fortissimo.Shared waere eine
    /// Darstellungsschicht im Datenvertrag; diese Umwandlung ist der Preis dafuer.
    public static IReadOnlyList<Balken> Aus(IEnumerable<VerteilungsEintrag> eintraege) =>
        [.. eintraege.Select(e => new Balken(e.Label, e.Anzahl))];

    /// Eine Quote als Klartext. **`null` heisst "es gab nichts zu zaehlen", nicht "null
    /// Prozent"** - ein `?? 0` waere an jeder der sieben Stellen eine Falschaussage: Wer
    /// nie gefragt wurde, hat keine Zusagequote von 0 %.
    ///
    /// Ueber `Prozentpunkte`, also ueber einen `int`: Ein `double` ginge durch die
    /// UMGEBUNGSkultur und koennte unter `LC_ALL` anders ausfallen. Ein `int` kann das nicht.
    public static string Quote(double? quote) => quote is null ? "—" : $"{Prozentpunkte(quote)} %";

    /// Dieselbe Quote als Balkenlaenge. Hier ist `0` richtig: Ein Balken hat eine Laenge,
    /// und "keine Angabe" zeichnet man nicht - man laesst die Zeile weg. Genau das tun die
    /// Seiten mit ihren Filtern.
    ///
    /// `AwayFromZero` wie in `Anteile`.
    public static int Prozentpunkte(double? quote) =>
        quote is { } q ? (int)Math.Round(q * 100, MidpointRounding.AwayFromZero) : 0;
}
