using Fortissimo.Api.Benachrichtigungen;

namespace Fortissimo.Api.Tests.Benachrichtigungen;

// Portiert aus empfaenger-aufloesung.spec.ts.
public class EmpfaengerAufloesungTests
{
    private static AufzuloesenderEmpfaenger E(int mitgliedId, string? email, IReadOnlyList<string?>? elternEmails = null, bool eigeneAdresseUnterdruecken = false) =>
        new(mitgliedId, email, elternEmails ?? [], eigeneAdresseUnterdruecken);

    [Test]
    public void Liefert_fuer_ein_Mitglied_mit_eigener_Adresse_genau_ein_Ziel()
    {
        var ziele = EmpfaengerAufloesung.LoeseEmailZieleAuf([E(1, "anna@example.de")]);
        Assert.That(ziele, Is.EqualTo(new[] { new ZustellZiel(1, "anna@example.de") }));
    }

    [Test]
    public void Schreibt_zusaetzlich_an_beide_hinterlegten_Erziehungsberechtigten()
    {
        var ziele = EmpfaengerAufloesung.LoeseEmailZieleAuf([
            E(1, "kind@example.de", ["mutter@example.de", "vater@example.de"]),
        ]);
        Assert.That(ziele, Is.EqualTo(new[]
        {
            new ZustellZiel(1, "kind@example.de"),
            new ZustellZiel(1, "mutter@example.de"),
            new ZustellZiel(1, "vater@example.de"),
        }));
    }

    [Test]
    public void Nutzt_die_Elternadresse_wenn_das_Mitglied_selbst_keine_hat()
    {
        var ziele = EmpfaengerAufloesung.LoeseEmailZieleAuf([E(1, null, ["mutter@example.de"])]);
        Assert.That(ziele, Is.EqualTo(new[] { new ZustellZiel(1, "mutter@example.de") }));
    }

    [Test]
    public void Meldet_ein_Mitglied_ohne_jede_Adresse_als_unerreichbar()
    {
        var ziele = EmpfaengerAufloesung.LoeseEmailZieleAuf([E(1, null)]);
        Assert.That(ziele, Is.EqualTo(new[] { new ZustellZiel(1, null) }));
    }

    [Test]
    public void Ordnet_eine_Adresse_dem_Mitglied_zu_dem_sie_gehoert_auch_wenn_das_Kind_vorher_steht()
    {
        // Die Mutter ist selbst Empfaengerin und steht hinter ihrem Kind. Ihre Adresse
        // muss bei ihr protokolliert werden, nicht beim Kind.
        var ziele = EmpfaengerAufloesung.LoeseEmailZieleAuf([
            E(1, null, ["mutter@example.de"]),
            E(2, "mutter@example.de"),
        ]);
        Assert.That(ziele, Is.EqualTo(new[] { new ZustellZiel(2, "mutter@example.de") }));
    }

    [Test]
    public void Verschickt_dieselbe_Adresse_nur_einmal_unabhaengig_von_Schreibweise_und_Leerzeichen()
    {
        var ziele = EmpfaengerAufloesung.LoeseEmailZieleAuf([
            E(1, "Anna@Example.de"),
            E(2, " anna@example.de "),
        ]);
        Assert.That(ziele, Is.EqualTo(new[] { new ZustellZiel(1, "Anna@Example.de") }));
    }

    [Test]
    public void Laesst_die_eigene_Adresse_weg_wenn_das_Mitglied_EMail_abgewaehlt_hat()
    {
        var ziele = EmpfaengerAufloesung.LoeseEmailZieleAuf([
            E(1, "anna@example.de", eigeneAdresseUnterdruecken: true),
        ]);
        // Kein KEINE_ADRESSE-Eintrag: Das ist kein Fehler, sondern eine Entscheidung.
        Assert.That(ziele, Is.Empty);
    }

    [Test]
    public void Schreibt_trotzdem_an_die_Erziehungsberechtigten_die_haben_kein_Push()
    {
        var ziele = EmpfaengerAufloesung.LoeseEmailZieleAuf([
            E(1, "kind@example.de", ["mutter@example.de"], eigeneAdresseUnterdruecken: true),
        ]);
        Assert.That(ziele, Is.EqualTo(new[] { new ZustellZiel(1, "mutter@example.de") }));
    }

    [Test]
    public void Behandelt_eine_leere_Adresse_wie_eine_fehlende()
    {
        var ziele = EmpfaengerAufloesung.LoeseEmailZieleAuf([E(1, "   ", [null, ""])]);
        Assert.That(ziele, Is.EqualTo(new[] { new ZustellZiel(1, null) }));
    }
}
