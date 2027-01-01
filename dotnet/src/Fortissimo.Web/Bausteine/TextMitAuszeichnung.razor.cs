using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Bausteine;

public enum Auszeichnungsart { Keine, Fett, Kursiv }

/// Zerlegt Text an `**fett**` und `*kursiv*` und gibt die Stuecke als `<strong>`, `<em>`
/// oder reinen Text aus - **nie ueber `MarkupString`**.
///
/// Dieselbe Regel wie in `TextMitLinks`: Ein Baustein, der HTML durchlaesst, wird
/// irgendwann an einer Stelle verwendet, an der der Text von einem Benutzer stammt. Hier
/// kommt er aus unserer eigenen `CHANGELOG.md`, aber darauf soll sich niemand verlassen
/// muessen.
public partial class TextMitAuszeichnung
{
    [Parameter, EditorRequired] public string Text { get; set; } = "";

    /// Fett ZUERST im Muster, sonst lesen zwei kursive Treffer ein `**fett**` auseinander.
    /// `[^*]+` statt `.+?`: Eine Auszeichnung endet am naechsten Sternchen, und ein
    /// einzelnes Sternchen ohne Gegenstueck (im Projekt das Pflichtfeldzeichen) faellt
    /// damit gar nicht erst in einen Treffer.
    private static readonly Regex Muster = new(@"\*\*([^*]+)\*\*|\*([^*]+)\*", RegexOptions.Compiled);

    private IReadOnlyList<(string Text, Auszeichnungsart Art)> Teile => Zerlegen(Text);

    private static List<(string Text, Auszeichnungsart Art)> Zerlegen(string text)
    {
        List<(string, Auszeichnungsart)> teile = [];
        var position = 0;

        foreach (Match treffer in Muster.Matches(text))
        {
            if (treffer.Index > position) teile.Add((text[position..treffer.Index], Auszeichnungsart.Keine));

            var (inhalt, art) = treffer.Groups[1].Success
                ? (treffer.Groups[1].Value, Auszeichnungsart.Fett)
                : (treffer.Groups[2].Value, Auszeichnungsart.Kursiv);
            teile.Add((inhalt, art));
            position = treffer.Index + treffer.Length;
        }

        if (position < text.Length) teile.Add((text[position..], Auszeichnungsart.Keine));
        return teile;
    }
}
