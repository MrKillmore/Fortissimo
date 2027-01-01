using System.Text.RegularExpressions;

namespace Fortissimo.Web.Tests.Common;

/// Eingabefelder tragen im ganzen Frontend **dieselbe** Variante: `Variant.Outlined`.
///
/// Warum ein Test, der Quelltext liest, statt einer Einstellung im Code? Weil MudBlazor
/// 9.9.0 keine hat. Das Codereview vom 2026-09-18 (Befund O-1) veranschlagte fuer diese
/// Vereinheitlichung "eine Zeile" - `MudGlobal.InputDefaults.Variant`. Diese Eigenschaft
/// gibt es in der eingesetzten Fassung nicht (`MudGlobal` kennt nur `MenuDefaults`,
/// `TooltipDefaults` und `UnhandledExceptionHandler`); der Build bricht mit CS0117 ab.
/// Also steht die Variante an jedem Feld einzeln - und damit ist die Einheitlichkeit
/// eine Absprache, die beim 97. Feld lautlos bricht. Dieser Test ist der Halt dafuer.
///
/// Er prueft **Daten, keine Darstellung**: ob ein Attribut im Markup steht, nicht wie das
/// Feld aussieht. Das Aussehen prueft der Nutzer selbst.
///
/// Faellt der Test aus: Entweder das neue Feld bekommt `Variant="Variant.Outlined"`, oder -
/// wenn MudBlazor irgendwann eine zentrale Vorbelegung mitbringt - werden alle Attribute
/// entfernt UND dieser Test durch die Pruefung jener Einstellung ersetzt.
public class FeldvarianteTests
{
    /// Die Eingabefelder, die MudBlazor mit einer Variante zeichnet. `MudCheckBox`,
    /// `MudSwitch` und `MudRadio` fehlen absichtlich: Sie haben keine.
    private static readonly Regex Feld = new(
        @"<Mud(TextField|Select|NumericField|DatePicker|TimePicker|Autocomplete)\b[^>]*>",
        RegexOptions.Singleline | RegexOptions.Compiled);

    [Test]
    public void Jedes_Eingabefeld_traegt_die_Variante_Outlined()
    {
        var web = Path.Combine(Wurzel(), "dotnet", "src", "Fortissimo.Web");
        var abweichungen = new List<string>();

        foreach (var datei in Directory.EnumerateFiles(web, "*.razor", SearchOption.AllDirectories))
        {
            var text = File.ReadAllText(datei);
            foreach (Match treffer in Feld.Matches(text))
            {
                if (treffer.Value.Contains("Variant=\"Variant.Outlined\"")) continue;
                var zeile = text[..treffer.Index].Count(c => c == '\n') + 1;
                abweichungen.Add($"{Path.GetRelativePath(web, datei)}:{zeile} <Mud{treffer.Groups[1].Value}>");
            }
        }

        Assert.That(abweichungen, Is.Empty,
            "Diese Felder weichen von der einheitlichen Variante ab. Ergaenze "
            + "Variant=\"Variant.Outlined\":\n  " + string.Join("\n  ", abweichungen));
    }

    /// Anker ist `dotnet/src/Fortissimo.Web/Program.cs` - die Datei, ohne die es das
    /// Frontend nicht gaebe. Gesucht wird ab dem Testausgabeverzeichnis aufwaerts.
    private static string Wurzel()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "dotnet", "src", "Fortissimo.Web", "Program.cs")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Projektwurzel nicht gefunden");
    }
}
