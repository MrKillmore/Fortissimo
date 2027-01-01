using System.Text.RegularExpressions;
using Fortissimo.Shared.Version;

namespace Fortissimo.Api.Version;

/// Liest CHANGELOG.md (Format von tools/release.sh). Alles, was nicht passt, wird
/// ueberlesen statt beanstandet - eine von Hand nachgebesserte Datei darf den Start
/// nicht verhindern.
public static partial class Changelog
{
    [GeneratedRegex(@"^##\s+v?(\S+)(?:\s+[–-]+\s+(\d{4}-\d{2}-\d{2}))?\s*$")] private static partial Regex Abschnitt();
    [GeneratedRegex(@"^[-*]\s+(.+?)\s*$")] private static partial Regex Eintrag();

    public static List<ChangelogAbschnitt> Parse(string inhalt)
    {
        var abschnitte = new List<(string v, string? d, List<string> e)>();
        foreach (var zeile in inhalt.Split(["\r\n", "\n"], StringSplitOptions.None))
        {
            var kopf = Abschnitt().Match(zeile);
            if (kopf.Success) { abschnitte.Add((kopf.Groups[1].Value, kopf.Groups[2].Success ? kopf.Groups[2].Value : null, [])); continue; }
            var e = Eintrag().Match(zeile);
            if (e.Success && abschnitte.Count > 0) abschnitte[^1].e.Add(e.Groups[1].Value);
        }
        return abschnitte.Select(a => new ChangelogAbschnitt(a.v, a.d, a.e.ToArray())).ToList();
    }
}
