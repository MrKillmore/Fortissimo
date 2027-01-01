using Fortissimo.Shared.Json;

namespace Fortissimo.Web.Common;

/// Uebersetzt ein Text-Eingabefeld eines Formulars in das, was ein PATCH daraus macht - das
/// Gegenstueck zu `Anzeige`, die den umgekehrten Weg (Datenbankwert -&gt; Anzeige) geht.
public static class FeldEingabe
{
    /// Leeres Eingabefeld heisst "loeschen", nicht "unveraendert" - deshalb wird zwischen
    /// leerer Zeichenkette und null nicht unterschieden, sondern beides zu null.
    public static string? Leer(string eingabe) => string.IsNullOrWhiteSpace(eingabe) ? null : eingabe.Trim();

    /// `vorher` wird ebenfalls getrimmt, bevor verglichen wird. Ein Altdatensatz mit
    /// Randleerzeichen (nach der Altdaten-Uebernahme real moeglich) wiche sonst vom
    /// getrimmten `neu` ab, obwohl der Benutzer das Feld nie angefasst hatte - ein Speichern
    /// ohne jede Aenderung haette dann trotzdem ein `Feld.Mit(...)` verschickt.
    public static Feld<string> Geaendert(string eingabe, string? vorher)
    {
        var neu = Leer(eingabe);
        return neu == vorher?.Trim() ? Feld<string>.Leer : Feld<string>.Mit(neu);
    }

    /// Ein Minutenfeld eines Formulars: leeres Feld heisst "keine Angabe", eine
    /// unbrauchbare Eingabe ist ein FEHLER - nicht stillschweigend null, sonst loeschte ein
    /// Tippfehler die Vorbelegung.
    public static bool VersucheMinuten(string eingabe, out int? minuten)
    {
        minuten = null;
        if (string.IsNullOrWhiteSpace(eingabe)) return true;
        if (!int.TryParse(eingabe.Trim(), out var wert) || wert < 0) return false;
        minuten = wert;
        return true;
    }
}
