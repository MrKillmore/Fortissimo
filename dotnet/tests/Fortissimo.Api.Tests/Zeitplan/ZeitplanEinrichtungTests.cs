using Fortissimo.Api.Erinnerungen;
using Fortissimo.Api.Nachrichten;
using Fortissimo.Api.Protokoll;
using Fortissimo.Api.Zeitplan;
using Fortissimo.Shared.Zeitplaene;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Api.Tests.Zeitplan;

/// <summary>
/// Prüft die Registrierung zeitgesteuerter Läufe.
/// </summary>
/// <remarks>
/// Review-Fund (Plan 2/Gesamtreview): <c>ZeitplanDienst</c> parste jeden Cron-Ausdruck erst beim
/// ersten Lauf, außerhalb des try/catch für den jeweiligen Job - eine kaputte Angabe entkam aus
/// <c>Task.WhenAll</c> in <c>ExecuteAsync</c> und stoppte unter dem Standardverhalten von
/// <c>BackgroundService</c> den gesamten Host statt nur den betroffenen Job.
/// <c>AddZeitplanAufgabe</c> prüft deshalb bei der Registrierung, bevor irgendein Job läuft.
/// </remarks>
public class ZeitplanEinrichtungTests
{
    private sealed class AufgabeMitKaputtemTakt : IZeitplanAufgabe
    {
        public static string Schluessel => "kaputt";
        public static string Bezeichnung => "Kaputt";
        public static string Beschreibung => "Hat einen ungültigen Standardtakt.";
        public static bool StandardAktiv => true;
        public static Takt StandardTakt => Takt.Monatlich(31, new TimeOnly(7, 0));
        public Task<LaufErgebnis> Ausfuehren(CancellationToken ct) => Task.FromResult(LaufErgebnis.Ok(""));
    }

    private sealed class AufgabeMitGueltigemTakt : IZeitplanAufgabe
    {
        public static string Schluessel => "gueltig";
        public static string Bezeichnung => "Gültig";
        public static string Beschreibung => "Läuft täglich um sieben.";
        public static bool StandardAktiv => false;
        public static Takt StandardTakt => Takt.Taeglich(new TimeOnly(7, 0));
        public Task<LaufErgebnis> Ausfuehren(CancellationToken ct) => Task.FromResult(LaufErgebnis.Ok(""));
    }

    private sealed class AufgabeMitDoppelterOption : IZeitplanAufgabe
    {
        public static string Schluessel => "doppelt-option";
        public static string Bezeichnung => "Doppelte Option";
        public static string Beschreibung => "Zwei Optionen mit gleicher Kennung.";
        public static bool StandardAktiv => true;
        public static Takt StandardTakt => Takt.Taeglich(new TimeOnly(7, 0));
        public static IReadOnlyList<LaufOption> Optionen { get; } =
        [
            new("a", "A", "Erste.", LaufOptionArt.ZAHL, null, 1, 1, 5),
            new("a", "A noch einmal", "Zweite.", LaufOptionArt.ZAHL, null, 1, 1, 5),
        ];
        public Task<LaufErgebnis> Ausfuehren(CancellationToken ct) => Task.FromResult(LaufErgebnis.Ok(""));
    }

    private sealed class AufgabeMitVergleichAufUnbekannte : IZeitplanAufgabe
    {
        public static string Schluessel => "vergleich-unbekannt";
        public static string Bezeichnung => "Vergleich";
        public static string Beschreibung => "Verweist auf eine Option, die es nicht gibt.";
        public static bool StandardAktiv => true;
        public static Takt StandardTakt => Takt.Taeglich(new TimeOnly(7, 0));
        public static IReadOnlyList<LaufOption> Optionen { get; } =
        [new("a", "A", "Erste.", LaufOptionArt.ZAHL, null, 2, 1, 5, MussGroesserSeinAls: "gibtEsNicht")];
        public Task<LaufErgebnis> Ausfuehren(CancellationToken ct) => Task.FromResult(LaufErgebnis.Ok(""));
    }

    private sealed class ZweiteMitGleichemSchluessel : IZeitplanAufgabe
    {
        public static string Schluessel => "gueltig";
        public static string Bezeichnung => "Doppelt";
        public static string Beschreibung => "Teilt sich den Schlüssel.";
        public static bool StandardAktiv => true;
        public static Takt StandardTakt => Takt.Taeglich(new TimeOnly(8, 0));
        public Task<LaufErgebnis> Ausfuehren(CancellationToken ct) => Task.FromResult(LaufErgebnis.Ok(""));
    }

    /// <summary>Ein ungültiger Standardtakt fällt bei der Registrierung auf, nicht erst beim ersten Lauf.</summary>
    [Test]
    public void Wirft_bei_der_Registrierung_statt_erst_beim_ersten_Lauf()
    {
        var services = new ServiceCollection();
        Assert.Throws<ArgumentException>(() => services.AddZeitplanAufgabe<AufgabeMitKaputtemTakt>());

        // Die Aufgabe darf bei einem ungueltigen Standard erst gar nicht registriert werden.
        Assert.That(services.Any(d => d.ServiceType == typeof(AufgabeMitKaputtemTakt)), Is.False);
    }

    /// <summary>Die Registrierung übernimmt alle Angaben, die der Lauf über sich selbst macht.</summary>
    [Test]
    public void Registriert_die_Aufgabe_mit_ihrer_Selbstbeschreibung()
    {
        var services = new ServiceCollection();
        services.AddZeitplanAufgabe<AufgabeMitGueltigemTakt>();

        using var provider = services.BuildServiceProvider();
        var registrierung = provider.GetRequiredService<ZeitplanRegistrierung>();

        Assert.That(registrierung.Aufgabe, Is.EqualTo(typeof(AufgabeMitGueltigemTakt)));
        Assert.That(registrierung.Schluessel, Is.EqualTo("gueltig"));
        Assert.That(registrierung.Bezeichnung, Is.EqualTo("Gültig"));
        Assert.That(registrierung.Beschreibung, Is.EqualTo("Läuft täglich um sieben."));
        Assert.That(registrierung.StandardAktiv, Is.False);
        Assert.That(registrierung.StandardTakt, Is.EqualTo(Takt.Taeglich(new TimeOnly(7, 0))));
        Assert.That(provider.GetRequiredService<AufgabeMitGueltigemTakt>(), Is.Not.Null);
    }

    /// <summary>Eine doppelte Optionskennung fällt bei der Registrierung auf.</summary>
    [Test]
    public void Eine_doppelte_Optionskennung_wird_abgelehnt()
    {
        Assert.Throws<ArgumentException>(() => new ServiceCollection().AddZeitplanAufgabe<AufgabeMitDoppelterOption>());
    }

    /// <summary>Ein Vergleich mit einer unbekannten Option fällt bei der Registrierung auf.</summary>
    [Test]
    public void Ein_Vergleich_mit_einer_unbekannten_Option_wird_abgelehnt()
    {
        Assert.Throws<ArgumentException>(() => new ServiceCollection().AddZeitplanAufgabe<AufgabeMitVergleichAufUnbekannte>());
    }

    /// <summary>Zwei Läufe mit demselben Schlüssel würden sich in der Datenbank überschreiben.</summary>
    [Test]
    public void Ein_doppelter_Schluessel_wird_abgelehnt()
    {
        var services = new ServiceCollection();
        services.AddZeitplanAufgabe<AufgabeMitGueltigemTakt>();

        Assert.Throws<ArgumentException>(() => services.AddZeitplanAufgabe<ZweiteMitGleichemSchluessel>());
    }

    /// <summary>Die vier bestehenden Läufe behalten Schlüssel und Zeiten von vor der Umstellung.</summary>
    [Test]
    public void Die_vier_bestehenden_Laeufe_behalten_ihre_Schluessel_und_Zeiten()
    {
        Assert.That(ErinnerungenLauf.Schluessel, Is.EqualTo("erinnerungen"));
        Assert.That(ErinnerungenLauf.StandardTakt.ZuCron(), Is.EqualTo("0 7 * * *"));
        Assert.That(GeburtstagsLauf.Schluessel, Is.EqualTo("geburtstage"));
        Assert.That(GeburtstagsLauf.StandardTakt.ZuCron(), Is.EqualTo("0 7 * * *"));
        Assert.That(NachrichtenBereinigung.Schluessel, Is.EqualTo("nachrichten-bereinigung"));
        Assert.That(NachrichtenBereinigung.StandardTakt.ZuCron(), Is.EqualTo("30 3 * * *"));
        Assert.That(ProtokollBereinigung.Schluessel, Is.EqualTo("protokoll-bereinigung"));
        Assert.That(ProtokollBereinigung.StandardTakt.ZuCron(), Is.EqualTo("40 3 * * *"));
    }

    /// <summary>Jeder bestehende Lauf bringt Bezeichnung und Beschreibung mit, damit die Jobliste nichts Leeres zeigt.</summary>
    [Test]
    public void Die_vier_bestehenden_Laeufe_haben_Bezeichnung_und_Beschreibung()
    {
        string[] texte =
        [
            ErinnerungenLauf.Bezeichnung, ErinnerungenLauf.Beschreibung, GeburtstagsLauf.Bezeichnung, GeburtstagsLauf.Beschreibung,
            NachrichtenBereinigung.Bezeichnung, NachrichtenBereinigung.Beschreibung, ProtokollBereinigung.Bezeichnung, ProtokollBereinigung.Beschreibung,
        ];
        Assert.That(texte, Has.All.Not.Null.And.Not.Empty);
    }
}
