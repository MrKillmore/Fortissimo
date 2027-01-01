using Fortissimo.Api.Pdf;

namespace Fortissimo.Api.Tests.Pdf;

/// Portiert den Zusammen/Absenderzeile-Teil von backend/src/pdf/briefkopf.spec.ts. Die
/// dritte Funktion dort, fehlendePflichtangaben(), ist bereits ueber
/// VereinsdatenServiceTests/VereinsdatenControllerTests abgedeckt (Stapel 3) - siehe
/// VereinsdatenService.PflichtangabenPruefen.
public class BriefkopfTests
{
    private static VereinsdatenFuerDruck Verein(
        string? strasse = "Hauptstraße 1", string? plz = "12345", string? ort = "Musterstadt",
        string? fusszeile = null) =>
        new("Spielmannszug Musterstadt", strasse, plz, ort, null, null, null, "75/123/45678", null, false,
            null, "DE02120300000000202051", null, null, fusszeile, null);

    [Test]
    public void Zusammen_laesst_leere_Teile_weg_statt_doppelte_Trenner_zu_erzeugen()
    {
        Assert.That(Briefkopf.Zusammen(["a", null, "", "  ", "b"]), Is.EqualTo("a · b"));
    }

    [Test]
    public void Zusammen_liefert_bei_lauter_leeren_Teilen_eine_leere_Zeichenkette()
    {
        Assert.That(Briefkopf.Zusammen([null, null, ""]), Is.EqualTo(""));
    }

    [Test]
    public void Absenderzeile_setzt_Name_Strasse_und_Ort_in_eine_Zeile()
    {
        Assert.That(Briefkopf.Absenderzeile(Verein()), Is.EqualTo("Spielmannszug Musterstadt · Hauptstraße 1 · 12345 Musterstadt"));
    }

    [Test]
    public void Absenderzeile_kommt_ohne_Anschrift_aus()
    {
        Assert.That(Briefkopf.Absenderzeile(Verein(strasse: null, plz: null, ort: null)), Is.EqualTo("Spielmannszug Musterstadt"));
    }
}
