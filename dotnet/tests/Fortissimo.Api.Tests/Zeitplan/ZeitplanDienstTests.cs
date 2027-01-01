using Fortissimo.Api.Zeitplan;

namespace Fortissimo.Api.Tests.Zeitplan;

/// <summary>
/// Prüft die Wartezeit des Zeitplan-Dienstes und das Aufwecken bei einer Änderung.
/// </summary>
public class ZeitplanDienstTests
{
    private static readonly DateTime Jetzt = new(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc);

    /// <summary>Ein Termin in der Nähe wird ganz abgewartet und danach gelaufen.</summary>
    [Test]
    public void Naher_Termin_wird_abgewartet_und_laeuft()
    {
        var (dauer, faellig) = ZeitplanDienst.Wartezeit(Jetzt.AddHours(3), Jetzt);

        Assert.That(dauer, Is.EqualTo(TimeSpan.FromHours(3)));
        Assert.That(faellig, Is.True);
    }

    /// <summary>Review Focus 5: 31 Tage Wartezeit überschreiten die Grenze von Task.Delay; es wird gekappt und nicht gelaufen.</summary>
    [Test]
    public void Ferner_Termin_wird_gekappt_und_laeuft_noch_nicht()
    {
        var (dauer, faellig) = ZeitplanDienst.Wartezeit(Jetzt.AddDays(31), Jetzt);

        Assert.That(dauer, Is.EqualTo(ZeitplanDienst.MaximaleWartezeit));
        Assert.That(dauer, Is.LessThan(TimeSpan.FromMilliseconds(int.MaxValue)));
        Assert.That(faellig, Is.False);
    }

    /// <summary>Ein Termin, der schon vorbei ist, wird nicht negativ gewartet.</summary>
    [Test]
    public void Vergangener_Termin_wartet_nicht()
    {
        var (dauer, faellig) = ZeitplanDienst.Wartezeit(Jetzt.AddMinutes(-5), Jetzt);

        Assert.That(dauer, Is.EqualTo(TimeSpan.Zero));
        Assert.That(faellig, Is.True);
    }

    /// <summary>Eine gemeldete Änderung weckt einen Wartenden sofort auf.</summary>
    [Test]
    public async Task Eine_Aenderung_weckt_den_Wartenden()
    {
        var signal = new ZeitplanSignal();
        var aenderung = signal.Aenderung;
        var warten = ZeitplanSignal.Warten(aenderung, TimeSpan.FromMinutes(5), CancellationToken.None);

        signal.Melden();

        Assert.That(await warten.WaitAsync(TimeSpan.FromSeconds(5)), Is.True);
    }

    /// <summary>Eine Änderung, die vor dem Warten gemeldet wurde, geht nicht verloren.</summary>
    [Test]
    public async Task Eine_Aenderung_vor_dem_Warten_geht_nicht_verloren()
    {
        var signal = new ZeitplanSignal();
        var aenderung = signal.Aenderung;
        signal.Melden();

        Assert.That(await ZeitplanSignal.Warten(aenderung, TimeSpan.FromMinutes(5), CancellationToken.None), Is.True);
    }

    /// <summary>Läuft die Zeit ab, ohne dass etwas gemeldet wird, endet das Warten mit „nicht geweckt“.</summary>
    [Test]
    public async Task Ohne_Aenderung_endet_das_Warten_mit_der_Zeit()
    {
        var signal = new ZeitplanSignal();

        Assert.That(await ZeitplanSignal.Warten(signal.Aenderung, TimeSpan.FromMilliseconds(20), CancellationToken.None), Is.False);
    }

    /// <summary>Ein Abbruch beendet das Warten mit einer Ausnahme.</summary>
    [Test]
    public void Ein_Abbruch_beendet_das_Warten()
    {
        var signal = new ZeitplanSignal();
        using var abbruch = new CancellationTokenSource();
        var warten = ZeitplanSignal.Warten(signal.Aenderung, Timeout.InfiniteTimeSpan, abbruch.Token);

        abbruch.Cancel();

        Assert.ThrowsAsync<OperationCanceledException>(async () => await warten);
    }
}
