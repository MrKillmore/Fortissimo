using Fortissimo.Api.Statistik;
using Fortissimo.Shared;
using Fortissimo.Shared.Statistik;

namespace Fortissimo.Api.Tests.Statistik;

/// <summary>Represents the tests of <see cref="StatistikJahre"/>.</summary>
public class StatistikJahreTests
{
    private static readonly DateTime Heute = new(2026, 6, 15);

    private static List<JahresUeberblickDto> Berechne(
        IReadOnlyList<JahrTerminEingabe>? termine = null, IReadOnlyList<JahrZusageEingabe>? zusagen = null,
        IReadOnlyList<(DateTime? Eintritt, DateTime? Austritt)>? mitglieder = null) =>
        StatistikJahre.Berechnen(termine ?? [], zusagen ?? [], new HashSet<(int, int)>(), mitglieder ?? [], Heute);

    /// <summary>Checks that the current year is listed even without any data.</summary>
    [Test]
    public void Laufendes_Jahr_ist_immer_dabei()
    {
        var jahr = Berechne().Single();

        Assert.That(jahr.Jahr, Is.EqualTo(2026));
        Assert.That(jahr.Termine, Is.EqualTo(0));
        Assert.That(jahr.Zusagequote.Quote, Is.Null);
    }

    /// <summary>Checks where the years come from and their order.</summary>
    [Test]
    public void Jahre_kommen_aus_Terminen_Eintritten_und_Austritten_absteigend()
    {
        var jahre = Berechne(
            [new(new DateTime(2023, 5, 1), TerminStatus.DURCHGEFUEHRT, null, null),
             new(new DateTime(2019, 5, 1), TerminStatus.STORNIERT, null, null)],
            mitglieder: [(new DateTime(2020, 1, 1), new DateTime(2024, 1, 1))]);

        Assert.That(jahre.Select(j => j.Jahr), Is.EqualTo(new[] { 2026, 2024, 2023, 2020 }));
    }

    /// <summary>Checks that appointments and income of a year are counted.</summary>
    [Test]
    public void Termine_und_Einnahmen_folgen_den_Zaehlregeln()
    {
        var jahr = Berechne(
            [new(new DateTime(2026, 1, 1), TerminStatus.ABGESCHLOSSEN, 100, null),
             new(new DateTime(2026, 2, 1), TerminStatus.DURCHGEFUEHRT, 200, null),
             new(new DateTime(2026, 9, 1), TerminStatus.BESTAETIGT, 400, RechnungStatus.OFFEN)]).Single();

        Assert.That(jahr.Termine, Is.EqualTo(2));
        Assert.That(jahr.EinnahmenCent, Is.EqualTo(100));
    }

    /// <summary>Checks the quotas of a year across all members.</summary>
    [Test]
    public void Quoten_rechnen_ueber_alle_Saetze_durchgefuehrter_Termine()
    {
        var jahr = Berechne(zusagen:
        [
            new(2026, 1, 1, ZusageStatus.ZUGESAGT, TerminStatus.DURCHGEFUEHRT),
            new(2026, 1, 2, ZusageStatus.ABGESAGT, TerminStatus.ABGESCHLOSSEN),
            new(2026, 2, 1, ZusageStatus.OFFEN, TerminStatus.BESTAETIGT),
        ]).Single();

        Assert.That(jahr.Zusagequote, Is.EqualTo(new QuoteEintrag(1, 2, 0.5)));
        Assert.That(jahr.NichtErschienen, Is.EqualTo(new QuoteEintrag(1, 1, 1)));
    }

    /// <summary>Checks that entries and exits after today do not count yet.</summary>
    [Test]
    public void Austritt_in_der_Zukunft_zaehlt_noch_nicht()
    {
        var jahr = Berechne(mitglieder:
            [(new DateTime(2026, 1, 1), new DateTime(2026, 12, 31)), (new DateTime(2026, 9, 1), null)]).Single();

        Assert.That(jahr.Eintritte, Is.EqualTo(1));
        Assert.That(jahr.Austritte, Is.EqualTo(0));
    }
}
