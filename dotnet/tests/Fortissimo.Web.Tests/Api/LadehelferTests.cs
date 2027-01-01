using Fortissimo.Web.Api;

namespace Fortissimo.Web.Tests.Api;

/// Direkter Test des gemeinsamen Bausteins hinter den vier "Mein"-Ladefunktionen (Termine,
/// Proben, Postfach, NachrichtNeu) - siehe Bericht zu Aufgabe 6, Korrekturrunde 2.
public class LadehelferTests
{
    [Test]
    public async Task Liefert_null_wenn_die_Aktion_gelingt()
    {
        var ergebnis = await Ladehelfer.Fehlermeldung(() => Task.CompletedTask);

        Assert.That(ergebnis, Is.Null);
    }

    /// `ApiFehler` traegt die Servermeldung - die soll unveraendert ankommen, nicht durch
    /// die allgemeine Meldung ersetzt werden.
    [Test]
    public async Task Liefert_die_Servermeldung_bei_ApiFehler()
    {
        var ergebnis = await Ladehelfer.Fehlermeldung(() => throw new ApiFehler(404, "Das gibt es nicht (mehr)."));

        Assert.That(ergebnis, Is.EqualTo("Das gibt es nicht (mehr)."));
    }

    /// Ein Netzwerkfehler (keine abgeschlossene Antwort, also kein `ApiFehler`) darf nicht
    /// unbehandelt durchschlagen - das war der eigentliche Befund in Korrekturrunde 1/2.
    [Test]
    public async Task Liefert_eine_allgemeine_Meldung_bei_jedem_anderen_Fehler()
    {
        var ergebnis = await Ladehelfer.Fehlermeldung(() => throw new HttpRequestException("Verbindung fehlgeschlagen"));

        Assert.That(ergebnis, Is.EqualTo("Die Daten konnten nicht geladen werden."));
    }
}
