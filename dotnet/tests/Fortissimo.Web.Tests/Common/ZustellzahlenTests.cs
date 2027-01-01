using Fortissimo.Shared;
using Fortissimo.Shared.Nachrichten;
using Fortissimo.Web.Common;

namespace Fortissimo.Web.Tests.Common;

/// Die Zaehlregeln des Zustellprotokolls - eigene Tests, weil "KEINE_ADRESSE zaehlt nicht
/// als offen" genau die Sorte Fachwissen ist, die man an zwei Orten verschieden hinschreibt.
public class ZustellzahlenTests
{
    private static NachrichtZustellungDto Z(int id, ZustellStatus status) =>
        new(id, 77, 40 + id, NachrichtKanal.EMAIL, $"m{id}@example.org", status,
            status == ZustellStatus.FEHLGESCHLAGEN ? "550 unbekannt" : null,
            new DateTime(2026, 4, 1, 10, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 4, 1, 9, 59, 0, DateTimeKind.Utc));

    [Test]
    public void Die_fuenf_Zahlen_werden_je_Status_gezaehlt()
    {
        var zahlen = Zustellzahlen.Aus([
            Z(1, ZustellStatus.GESENDET), Z(2, ZustellStatus.GESENDET),
            Z(3, ZustellStatus.FEHLGESCHLAGEN), Z(4, ZustellStatus.OFFEN),
            Z(5, ZustellStatus.KEINE_ADRESSE)]);

        Assert.That(zahlen, Is.EqualTo(new Zustellzahlen(5, 2, 1, 1, 1)));
    }

    [Test]
    public void Keine_Adresse_zaehlt_als_abgeschlossen_nicht_als_offen()
    {
        // Sonst bliebe der Balken bei einem Empfaenger ohne Adresse fuer immer stehen.
        var zahlen = Zustellzahlen.Aus([Z(1, ZustellStatus.GESENDET), Z(2, ZustellStatus.KEINE_ADRESSE)]);

        Assert.That(zahlen.AbgeschlossenProzent, Is.EqualTo(100));
    }

    [Test]
    public void Ohne_Zustellungen_gibt_es_keine_Division_durch_null()
    {
        Assert.That(Zustellzahlen.Aus([]).AbgeschlossenProzent, Is.Zero);
    }

    [Test]
    public void Ohne_Zustellungen_heisst_es_nur_Postfach()
    {
        Assert.That(Zustellzahlen.Aus([]).Kurztext, Is.EqualTo("nur Postfach"));
    }

    [Test]
    public void Der_Kurztext_nennt_alles_Auffaellige()
    {
        var zahlen = Zustellzahlen.Aus([
            Z(1, ZustellStatus.GESENDET), Z(2, ZustellStatus.OFFEN),
            Z(3, ZustellStatus.FEHLGESCHLAGEN), Z(4, ZustellStatus.KEINE_ADRESSE)]);

        Assert.That(zahlen.Kurztext, Is.EqualTo("1/4 · läuft… · 1 fehlgeschlagen · 1 ohne Adresse"));
    }

    [Test]
    public void Der_Kurztext_schweigt_ueber_das_Unauffaellige()
    {
        var zahlen = Zustellzahlen.Aus([Z(1, ZustellStatus.GESENDET), Z(2, ZustellStatus.GESENDET)]);

        Assert.That(zahlen.Kurztext, Is.EqualTo("2/2"));
    }
}
