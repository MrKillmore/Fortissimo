using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Bausteine;

/// Macht Adressen im Text klickbar, ohne MarkupString - Nachrichtentexte kommen von
/// anderen Mitgliedern und duerfen nie als Auszeichnung interpretiert werden. Eine
/// Unterscheidung zwischen eigener und fremder Adresse (Ziel im selben bzw. in einem
/// neuen Tab) gibt es bewusst nicht.
public partial class TextMitLinks
{
    [Parameter, EditorRequired] public string Text { get; set; } = "";

    private static readonly Regex UrlMuster = new(@"https?://[^\s<>""]+", RegexOptions.Compiled);

    /// Satzzeichen, die unmittelbar hinter einer Adresse nicht mehr zu ihr gehoeren.
    private static readonly char[] AbschliessendeSatzzeichen = ['.', ',', '!', '?', ';', ':', ')'];

    private IReadOnlyList<(string Text, bool IstLink)> Teile => Zerlegen(Text);

    private static List<(string Text, bool IstLink)> Zerlegen(string text)
    {
        List<(string, bool)> teile = [];
        var position = 0;

        foreach (Match treffer in UrlMuster.Matches(text))
        {
            var laenge = treffer.Length;
            while (laenge > 0 && AbschliessendeSatzzeichen.Contains(treffer.Value[laenge - 1])) laenge--;
            if (laenge == 0) continue; // theoretisch nie: "https://" allein ist kein Satzzeichen

            if (treffer.Index > position) teile.Add((text[position..treffer.Index], false));
            teile.Add((treffer.Value[..laenge], true));
            // Das abgeschnittene Satzzeichen bleibt im Text stehen: Der naechste Abschnitt
            // beginnt bewusst hinter dem Link, nicht hinter dem ganzen Treffer.
            position = treffer.Index + laenge;
        }

        if (position < text.Length) teile.Add((text[position..], false));
        return teile;
    }
}
