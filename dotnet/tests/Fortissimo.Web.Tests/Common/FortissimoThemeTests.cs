using Fortissimo.Web.Common;

namespace Fortissimo.Web.Tests.Common;

/// Die Farbfestlegung aus `docs/konzept/11-design.md`, als Zusicherung.
///
/// **Warum es diese Tests gibt:** Bei der Portierung nach Blazor ist genau diese
/// Festlegung verlorengegangen, ohne dass es jemandem auffiel - Brass, Slate, Signal und
/// Moss fehlten, und die Oberflaeche lief monatelang auf MudBlazors Standardthema, bis der
/// Nutzer es bemerkte. Ein Test, der die sechs Werte gegen das Konzept haelt, macht aus
/// einem stillen Verschwinden einen roten Testlauf.
///
/// Geprueft werden **Werte**, nicht Aussehen: Ob ein Knopf tatsaechlich messingfarben
/// erscheint, steht in der Handpruefung am laufenden Stack; dass die Palette die Farbe des
/// Konzepts traegt, steht hier.
public class FortissimoThemeTests
{
    private static readonly MudBlazor.Palette Hell = FortissimoTheme.Standard.PaletteLight;

    private const string Ink = "#1C2A3A";
    private const string Paper = "#F7F4EC";
    private const string Brass = "#C89A46";
    private const string Signal = "#C1443C";
    private const string Moss = "#5C8368";

    /// MudBlazor gibt Farben als `MudColor` zurueck; verglichen wird der Hex-Wert ohne
    /// Alphakanal und ohne Ruecksicht auf Gross-/Kleinschreibung.
    private static string Hex(MudBlazor.Utilities.MudColor farbe) => farbe.Value[..7].ToUpperInvariant();

    /// **Brass ist der eine Akzent.** Das Konzept sagt ausdruecklich „ein einziger Akzent
    /// statt vieler Farben" - wer hier Ink einsetzt (wie es die Portierung tat), macht die
    /// Oberflaeche einfarbig.
    [Test]
    public void Der_Akzent_ist_Brass()
    {
        Assert.That(Hex(Hell.Primary), Is.EqualTo(Brass));
    }

    /// Weisse Schrift auf Brass kommt auf ein Kontrastverhaeltnis von 2,57 und verfehlt
    /// die 4,5 der WCAG-Stufe AA um mehr als die Haelfte - betroffen waere JEDER gefuellte
    /// Knopf der Anwendung. Ink darauf erreicht 5,66.
    [Test]
    public void Auf_Brass_steht_Ink_und_nicht_Weiss()
    {
        Assert.That(Hex(Hell.PrimaryContrastText), Is.EqualTo(Ink));
        Assert.That(Kontrast(Brass, Hex(Hell.PrimaryContrastText)), Is.GreaterThanOrEqualTo(4.5));
    }

    [Test]
    public void Grund_und_Text_sind_Paper_und_Ink()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Hex(Hell.Background), Is.EqualTo(Paper));
            Assert.That(Hex(Hell.TextPrimary), Is.EqualTo(Ink));
            Assert.That(Hex(Hell.AppbarBackground), Is.EqualTo(Ink));
        });
    }

    /// Signal **nur** fuer Fehler, Moss **nur** fuer Erfolg - so steht es im Konzept.
    /// Warnung teilt sich Signal, weil eine zweite Goldnuance neben Brass nicht zu
    /// unterscheiden waere.
    [Test]
    public void Fehler_und_Erfolg_tragen_Signal_und_Moss()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Hex(Hell.Error), Is.EqualTo(Signal));
            Assert.That(Hex(Hell.Success), Is.EqualTo(Moss));
            Assert.That(Hex(Hell.Warning), Is.EqualTo(Signal));
        });
    }

    /// Sekundaertext muss lesbar sein. Slate selbst (#8A93A0) kommt auf Paper nur auf
    /// 2,83 - deshalb steht dort eine abgedunkelte Fassung, und dieser Test haelt fest,
    /// dass sie es bleibt.
    [Test]
    public void Sekundaertext_erreicht_die_Lesbarkeitsschwelle()
    {
        Assert.That(Kontrast(Hex(Hell.TextSecondary), Paper), Is.GreaterThanOrEqualTo(4.5));
    }

    /// Inter fuer die Oberflaeche. Die Schriftdateien liegen unter `wwwroot/schriften/`;
    /// dass sie geladen werden, prueft die Handpruefung - dass das Theme sie ueberhaupt
    /// verlangt, dieser Test.
    [Test]
    public void Die_Oberflaechenschrift_ist_Inter()
    {
        Assert.That(FortissimoTheme.Standard.Typography.Default.FontFamily, Does.Contain("Inter"));
    }

    /// MudBlazor setzt Knopfaufschriften vorgabeweise in Versalien. Das hat in dieser
    /// Oberflaeche schon einmal Dateinamen geschrien.
    [Test]
    public void Knopfaufschriften_stehen_nicht_in_Versalien()
    {
        Assert.That(FortissimoTheme.Standard.Typography.Button.TextTransform, Is.EqualTo("none"));
    }

    /// WCAG 2.1, Verfahren 1.4.3. Relative Leuchtdichte je Kanal, dann
    /// (heller + 0,05) / (dunkler + 0,05).
    private static double Kontrast(string a, string b)
    {
        static double Leuchtdichte(string hex)
        {
            hex = hex.TrimStart('#');
            var teile = new[] { 0, 2, 4 }.Select(i => Convert.ToInt32(hex.Substring(i, 2), 16) / 255.0);
            var linear = teile.Select(c => c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4)).ToArray();
            return 0.2126 * linear[0] + 0.7152 * linear[1] + 0.0722 * linear[2];
        }

        double la = Leuchtdichte(a), lb = Leuchtdichte(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }
}
