using System.Globalization;

namespace Fortissimo.Web.Common;

/// Uebersetzt eine Eurobetrag-Eingabe (Text, mit Komma oder Punkt) in Cent - das
/// Formular-Gegenstueck zu `Anzeige.Euro`/`Anzeige.EuroOderStrich`, die den umgekehrten Weg
/// gehen (Cent -&gt; Anzeige).
///
/// Gemeinsam genutzt von `TerminartDialog` und `AusruestungsgegenstandDialog`.
public static class Geldbetrag
{
    private static readonly CultureInfo De = new("de-DE");

    /// Euro als Text hinein, Cent als ganze Zahl hinaus. Komma und Punkt werden beide
    /// angenommen (AllowDecimalPoint plus die aktuelle Kultur) - wer "12.50" tippt, meint
    /// nicht zwoelfeinhalbtausend. `null` heisst "kein Betrag".
    public static bool VersucheCent(string eingabe, out int? cent)
    {
        cent = null;
        if (string.IsNullOrWhiteSpace(eingabe)) return true;
        var text = eingabe.Trim().Replace('.', ',');
        if (!decimal.TryParse(text, NumberStyles.AllowDecimalPoint | NumberStyles.AllowThousands,
                De, out var euro) || euro < 0)
            return false;
        cent = (int)Math.Round(euro * 100m, MidpointRounding.AwayFromZero);
        return true;
    }

    /// Der Rueckweg: Cent als Text fuers Eingabefeld, fest mit de-DE wie `Anzeige.Euro` -
    /// sonst laeuft die Formatierung nach Umgebungskultur auseinander vom Parsen oben, das
    /// immer de-DE erwartet. `null` heisst "kein Betrag", wird als leerer Text angezeigt.
    /// Zwei Nutzer (TerminartDialog, AusruestungDialog) - derselbe Vorrats-Vorbehalt wie
    /// bei VersucheCent.
    public static string AlsEingabe(int? cent) => cent is { } c ? (c / 100m).ToString("0.00", De) : "";
}
